using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using Sakura.Domain;

namespace Sakura.Application
{
    public enum WeatherMode { Clear, Live, Drizzle, Rain, Storm }

    // A null region selects the public São Paulo reference. Coordinates from
    // the device never leave this type at their original precision.
    public sealed class WeatherRegion
    {
        public readonly int North, East;
        public readonly string City, Area, ZoneId;
        public readonly bool Manual;
        public readonly TimeZoneInfo Zone;

        public WeatherRegion(double lat, double lon, string city = "", string area = "",
            string zone = "", bool manual = false)
        {
            if (!(Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180)) throw new ArgumentOutOfRangeException();
            North = (int)Math.Round(lat * 10);
            East = (int)Math.Round(lon * 10);
            City = Clean(city);
            Area = Clean(area);
            ZoneId = Clean(zone);
            if (ZoneId.Contains("\\") || ZoneId.Contains("/")) ZoneId = "";
            Manual = manual && City.Length > 0;
            if (ZoneId.Length > 0)
            {
                try { Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
        }

        static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 255 ||
                value.IndexOfAny(new[] { '=', '\r', '\n', '\t', '\0' }) >= 0) return "";
            return value;
        }
    }

    public sealed class Report
    {
        public readonly DateTime Utc;
        public readonly Conditions Conditions;
        public readonly double Speed, Millimeters;
        internal Report(DateTime utc, Conditions conditions, double speed, double mm)
        {
            Utc = utc;
            Conditions = conditions;
            Speed = speed;
            Millimeters = mm;
        }

        public bool Fresh(DateTime now)
        {
            return Utc <= now.AddMinutes(20) && Utc > now.AddHours(-1);
        }
    }

    public sealed class WeatherFeed
    {
        [DataContract]
        sealed class Response
        {
            [DataMember(Name="current", IsRequired=true)] public Current Current { get; set; }
        }

        [DataContract]
        sealed class Current
        {
            [DataMember(Name="time", IsRequired=true)] public long Time { get; set; }
            [DataMember(Name="interval", IsRequired=true)] public int Interval { get; set; }
            [DataMember(Name="weather_code", IsRequired=true)] public int Code { get; set; }
            [DataMember(Name="precipitation", IsRequired=true)] public double Amount { get; set; }
            [DataMember(Name="cloud_cover", IsRequired=true)] public double Clouds { get; set; }
            [DataMember(Name="wind_speed_10m", IsRequired=true)] public double Speed { get; set; }
            [DataMember(Name="wind_direction_10m", IsRequired=true)] public double Direction { get; set; }
            [DataMember(Name="wind_gusts_10m", IsRequired=true)] public double Peak { get; set; }
        }

        public static Report Parse(Stream stream)
        {
            var data = ((Response)new DataContractJsonSerializer(typeof(Response)).ReadObject(stream)).Current;
            if (data == null || !(data.Interval > 0 && data.Interval <= 3600 && data.Code >= 0 && data.Code <= 99 &&
                data.Amount >= 0 && data.Amount <= 500 && data.Clouds >= 0 && data.Clouds <= 100 &&
                data.Speed >= 0 && data.Speed <= 500 && data.Peak >= 0 && data.Peak <= 500 &&
                data.Direction >= 0 && data.Direction <= 360)) throw new InvalidDataException();
            DateTime time = DateTimeOffset.FromUnixTimeSeconds(data.Time).UtcDateTime;
            double mm = data.Amount * 3600 / data.Interval;
            bool thunder = data.Code == 95 || data.Code == 96 || data.Code == 99;
            bool snow = data.Code >= 71 && data.Code <= 77 || data.Code == 85 || data.Code == 86;
            double rain = snow ? 0 : Math.Min(1, Math.Sqrt(mm / 10));
            if (thunder) rain = Math.Max(rain, .76);
            else if (data.Code >= 51 && data.Code <= 67 || data.Code >= 80 && data.Code <= 82)
                rain = Math.Max(.09, rain);
            double clouds = Math.Max(data.Clouds * .01, rain);
            double east = -Math.Sin(data.Direction * Math.PI / 180);
            var sample = new Conditions(rain, clouds, Math.Max(-1.25, Math.Min(1.25, east * data.Speed / 29)),
                Math.Min(.65, Math.Max(0, data.Peak - data.Speed) / 45), thunder);
            return new Report(time, sample, data.Speed, mm);
        }

        public static Conditions Manual(WeatherMode mode)
        {
            switch (mode)
            {
                case WeatherMode.Drizzle: return new Conditions(.16, .58, -.18, .12, false);
                case WeatherMode.Rain: return new Conditions(.51, .84, -.57, .32, false);
                case WeatherMode.Storm: return new Conditions(1, 1, -1.1, .67, true);
                default: return new Conditions();
            }
        }

        static Report Fetch(double lat, double lon)
        {
            try
            {
                string url = string.Format(CultureInfo.InvariantCulture,
                    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=precipitation,weather_code,cloud_cover,wind_speed_10m,wind_direction_10m,wind_gusts_10m&timeformat=unixtime", lat, lon);
                // Direct csc builds can inherit the legacy .NET TLS default.
                System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
                using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }))
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    client.MaxResponseContentBufferSize = 32768;
                    using (var stream = new MemoryStream(client.GetByteArrayAsync(url).GetAwaiter().GetResult()))
                        return Parse(stream);
                }
            }
            catch (Exception) { return null; }
        }

        // Called only from the owning UI or render thread. A request returns
        // data to that thread, never mutating the world or touching the window.
        Task<Report> pending;
        Report last;
        DateTime next;
        double latitude, longitude;
        public bool Loading { get { return pending != null; } }
        public Report Poll(Preferences options, DateTime now)
        {
            if (options.Weather != WeatherMode.Live || latitude != options.Latitude || longitude != options.Longitude)
            {
                pending = null;
                last = null;
                next = DateTime.MinValue;
                latitude = options.Latitude;
                longitude = options.Longitude;
            }
            if (options.Weather != WeatherMode.Live) return null;
            if (pending != null && pending.IsCompleted)
            {
                Report result = pending.Result;
                pending = null;
                bool fresh = result != null && result.Fresh(now);
                if (fresh) last = result;
                next = now.AddMinutes(fresh ? 15 : 3);
            }
            if (last != null && !last.Fresh(now)) last = null;
            if (pending == null && now >= next)
            {
                double lat = latitude, lon = longitude;
                pending = Task.Run(() => Fetch(lat, lon));
            }
            return last;
        }
    }
}
