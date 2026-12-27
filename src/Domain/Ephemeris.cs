using System;

namespace Sakura.Domain
{
    // Geocentric low-order solar coordinates (USNO) and lunar elongation
    // (Meeus, chapter 48). Positive longitude is east of Greenwich.
    public struct Ephemeris
    {
        public readonly double Altitude, HourAngle, Elongation;
        public readonly bool Southern;
        const double Rad = Math.PI / 180;
        static readonly DateTime Epoch = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        public double Illuminated
        {
            get
            {
                return .5 * (1 - Math.Cos(Elongation * Rad));
            }
        }

        public bool Waxing
        {
            get
            {
                return Elongation < 180;
            }
        }

        public Ephemeris(DateTime utc, double latitude, double longitude)
        {
            if (utc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Expected UTC.");
            if (!(Math.Abs(latitude) <= 90 && Math.Abs(longitude) <= 180))
                throw new ArgumentOutOfRangeException("latitude");
            double days = (utc - Epoch).TotalDays;
            double mean = 280.459 + .98564736 * days;
            double anomaly = (357.529 + .98560028 * days) * Rad;
            double lambda = (mean + 1.915 * Math.Sin(anomaly) + .020 * Math.Sin(2 * anomaly)) * Rad;
            double tilt = (23.439 - .00000036 * days) * Rad;
            double ra = Math.Atan2(Math.Cos(tilt) * Math.Sin(lambda), Math.Cos(lambda)) / Rad;
            double dec = Math.Asin(Math.Sin(tilt) * Math.Sin(lambda));
            HourAngle = Math.IEEERemainder(utc.TimeOfDay.TotalHours * 15 - 180 + longitude + mean - ra, 360);
            double sine = Math.Sin(latitude * Rad) * Math.Sin(dec) + Math.Cos(latitude * Rad) * Math.Cos(dec) * Math.Cos(HourAngle * Rad);
            Altitude = Math.Asin(Math.Min(1, Math.Max(-1, sine))) / Rad;
            Southern = latitude < 0;
            double t = days / 36525;
            double d = 297.8501921 + t * (445267.1114034 - .0018819 * t);
            double m = (357.5291092 + t * (35999.0502909 - .0001536 * t)) * Rad;
            double p = (134.9633964 + t * (477198.8675055 + .0087414 * t)) * Rad;
            double phase = d + 6.289 * Math.Sin(p) - 2.1 * Math.Sin(m) + 1.274 * Math.Sin(2 * d * Rad - p) + .658 * Math.Sin(2 * d * Rad) + .214 * Math.Sin(2 * p) + .11 * Math.Sin(d * Rad);
            Elongation = phase - 360 * Math.Floor(phase / 360);
        }

        public static Ephemeris SaoPaulo(DateTime utc)
        {
            return new Ephemeris(utc, -23.5505, -46.6333);
        }
    }
}
