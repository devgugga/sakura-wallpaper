using System;
using System.IO;
using Sakura.Domain;

namespace Sakura.Application
{
    // Shared by the desktop and the optional studio. No UI assembly is loaded
    // by the renderer. Coordinates are native desktop pixels.
    public sealed class Preferences
    {
        public bool Eco, Night, Reduced;
        public bool Touch = true, Petals = true, Fireflies = true, Stars = true;
        public int X, Y, Fps = 15;
        public string Language = Ui.Default;
        public const string StudioWindow = "Sakura.Studio.Settings.v1";
        public const string Changed = @"Local\Sakura.Preferences.v1";
        public const string Stop = @"Local\Sakura.MoonlitBloom.Exit.v1";

        public static Preferences Load(string directory)
        {
            var p = new Preferences();
            string path = Path.Combine(directory, "Sakura.ini");
            if (!File.Exists(path)) return p;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] kv = line.Split('=');
                if (kv.Length == 2 && kv[0]=="language")
                {
                    p.Language = Ui.Normalize(kv[1]);
                    continue;
                }
                int v;
                if (kv.Length != 2 || !int.TryParse(kv[1], out v)) continue;
                switch (kv[0])
                {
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
            File.WriteAllLines(tmp, new[] {
                "language=" + Ui.Normalize(Language),
                "eco=" + (Eco ? 1 : 0), "night=" + (Night ? 1 : 0), "touch=" + (Touch ? 1 : 0),
                "petals=" + (Petals ? 1 : 0), "stars=" + (Stars ? 1 : 0), "fireflies=" + (Fireflies ? 1 : 0),
                "reduced=" + (Reduced ? 1 : 0), "x=" + X, "y=" + Y, "fps=" + Fps });
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        public DateTime SkyTime(DateTime utc)
        {
            return Night ? utc.AddHours(-3).Date.AddHours(25) : utc;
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
