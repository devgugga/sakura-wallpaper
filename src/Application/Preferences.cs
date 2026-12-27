using System;
using System.IO;
using System.Threading;
using Sakura.Domain;

namespace Sakura.Application
{
    public enum Season { Auto, Spring, Summer, Autumn, Winter }

    // Shared by the desktop and the optional studio. No UI assembly is loaded
    // by the renderer. Coordinates are native desktop pixels.
    public sealed class Preferences
    {
        public bool Eco, Night, Reduced;
        public bool Touch = true, Petals = true, Fireflies = true, Stars = true;
        public int X, Y, Fps = 15;
        public string Language = Ui.Default;
        public DisplayMode Mode;
        public Season Season;
        public WeatherMode Weather;
        public WeatherRegion Region;
        public Report Current;
        public double Latitude { get { return Region == null ? -23.5505 : Region.North / 10.0; } }
        public double Longitude { get { return Region == null ? -46.6333 : Region.East / 10.0; } }
        public Conditions Forecast
        {
            get { return Weather == WeatherMode.Live && Current != null ? Current.Conditions : WeatherFeed.Manual(Weather); }
        }
        public DateTime Calendar(DateTime utc)
        {
            if (Region == null) return utc.AddHours(-3);
            return TimeZoneInfo.ConvertTimeFromUtc(utc, Region.Zone ?? TimeZoneInfo.Local);
        }
        public const string StudioWindow = "Sakura.Studio.Settings.v1";
        public const string Changed = @"Local\Sakura.Preferences.v1";
        public const string Stop = @"Local\Sakura.MoonlitBloom.Exit.v1";

        public Preferences Copy() { return (Preferences)MemberwiseClone(); }

        public static Preferences Load(string directory)
        {
            var p = new Preferences();
            string path = Path.Combine(directory, "Sakura.ini");
            if (!File.Exists(path)) return p;
            // Read one complete generation and let Studio rename the next one
            // over it while the desktop still has this handle open.
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var reader = new StreamReader(input))
            while (!reader.EndOfStream)
            {
                string[] kv = reader.ReadLine().Split('=');
                if (kv.Length == 2 && kv[0]=="language")
                {
                    p.Language = Ui.Normalize(kv[1]);
                    continue;
                }
                if (kv.Length == 2 && kv[0] == "region")
                {
                    string[] fields = kv[1].Split('\t');
                    string[] parts = fields[0].Split(',');
                    int north, east;
                    if (parts.Length == 2 && int.TryParse(parts[0], out north) && int.TryParse(parts[1], out east)
                        && north >= -900 && north <= 900 && east >= -1800 && east <= 1800)
                        p.Region = fields.Length == 5
                            ? new WeatherRegion(north / 10.0, east / 10.0, fields[1], fields[2], fields[3], fields[4]=="manual")
                            : new WeatherRegion(north / 10.0, east / 10.0);
                    continue;
                }
                int v;
                if (kv.Length != 2 || !int.TryParse(kv[1], out v)) continue;
                switch (kv[0])
                {
                    case "weather": if (v>=0 && v<=(int)WeatherMode.Storm) p.Weather=(WeatherMode)v; break;
                    case "season": if (v>=0 && v<=(int)Season.Winter) p.Season=(Season)v; break;
                    case "mode": if (v >= 0 && v <= (int)DisplayMode.Span) p.Mode = (DisplayMode)v; break;
                    case "eco": p.Eco = v == 1; break;
                    case "night": p.Night = v == 1; break;
                    case "touch": p.Touch = v == 1; break;
                    case "petals": p.Petals = v == 1; break;
                    case "fireflies": p.Fireflies = v == 1; break;
                    case "stars": p.Stars = v == 1; break;
                    case "reduced": p.Reduced = v == 1; break;
                    case "x": p.X = v; break;
                    case "y": p.Y = v; break;
                    case "fps": if (v == 15 || v == 24 || v == 30) p.Fps = v; break;
                }
            }
            return p;
        }

        public void Save(string directory)
        {
            string path = Path.Combine(directory, "Sakura.ini");
            string tmp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(tmp, new[] {
                    "weather=" + (int)Weather, "region=" + (Region == null ? "" : string.Join("\t",
                        Region.North + "," + Region.East, Region.City, Region.Area, Region.ZoneId,
                        Region.Manual ? "manual" : "windows")),
                    "language=" + Ui.Normalize(Language), "mode=" + (int)Mode, "season=" + (int)Season,
                    "eco=" + (Eco ? 1 : 0), "night=" + (Night ? 1 : 0), "touch=" + (Touch ? 1 : 0),
                    "petals=" + (Petals ? 1 : 0), "stars=" + (Stars ? 1 : 0), "fireflies=" + (Fireflies ? 1 : 0),
                    "reduced=" + (Reduced ? 1 : 0), "x=" + X, "y=" + Y, "fps=" + Fps });
                // Keep the old generation under a temporary name until the
                // new one is in place. Replacing without a backup can fail
                // with ERROR_UNABLE_TO_REMOVE_REPLACED on a busy desktop.
                for (int attempt=0; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(path)) File.Replace(tmp,path,tmp+".previous");
                        else File.Move(tmp,path);
                        break;
                    }
                    catch (IOException ex)
                    {
                        int code=ex.HResult & 0xffff;
                        if (attempt>=4 || (code!=32 && code!=33 && code!=80 && code!=183 && code!=1175)) throw;
                        Thread.Sleep(5 << attempt);
                    }
                }
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
                if (File.Exists(tmp+".previous") && File.Exists(path)) File.Delete(tmp+".previous");
            }
        }

        public DateTime SkyTime(DateTime utc)
        {
            if (!Night) return utc;
            if (Region == null) return utc.AddHours(-3).Date.AddHours(25);
            var zone = Region.Zone ?? TimeZoneInfo.Local;
            DateTime night = DateTime.SpecifyKind(Calendar(utc).Date.AddHours(22), DateTimeKind.Unspecified);
            return zone.IsInvalidTime(night) ? utc : TimeZoneInfo.ConvertTimeToUtc(night, zone);
        }
    }

    // The renderer owns the event for exactly one session. A frozen frame
    // survives closing Studio, but a fresh desktop always starts in motion.
    public static class Playback
    {
        public const int FullScreenMessage = 0x8000 + 72;
        public const string TrayClass = "SakuraTrayHost";
        public static string TrayTitle(int pid) { return "Sakura " + pid; }

        public static string Name(int pid) { return @"Local\Sakura.Paused." + pid; }

        public static bool Paused(int pid, bool toggle)
        {
            EventWaitHandle state;
            if (pid==0 || !EventWaitHandle.TryOpenExisting(Name(pid),out state))
            {
                if (toggle) throw new InvalidOperationException(Ui.Delayed);
                return false;
            }
            using (state)
            {
                bool paused=state.WaitOne(0);
                if (!toggle) return paused;
                if (paused) state.Reset(); else state.Set();
                return !paused;
            }
        }
    }

    // Reconstruct the same simulation at the reveal handoff, including the
    // impact wave. Both processes step on the same 30 Hz timeline.
    public sealed class Arrival
    {
        public const int Seed = 7519, X = 771, Y = 1184;
        public readonly World World;
        int steps;
        bool landed;
        public Arrival(Blossom[] anchors)
        {
            World = new World(anchors, Seed);
            for (int i = 0; i < 180; i++) World.Step();
        }

        public void Advance(double sinceImpact)
        {
            int target = Math.Max(0, Math.Min(450, (int)((sinceImpact + 3) * 30)));
            while (steps < target)
            {
                if (!landed && steps == 90)
                {
                    World.Lake.Disturb(X, Y, 5.4f, true);
                    landed = true;
                }
                World.Step();
                steps++;
            }
        }
    }
}
