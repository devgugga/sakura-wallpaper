using System;
using Sakura.Application;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract class SceneRenderer : ISceneRenderer
    {
        internal const int Shore = World.Shore, Ground = World.Ground, stride = Surface.Stride;
        internal readonly int scale, width, heightPixels;
        internal readonly int[] sky;
        internal readonly SkyPainter painter;
        internal bool skyChanged;
        long lastSky = long.MinValue;
        public void SetTime(DateTime utc, bool exact = false)
        {
            long bucket = utc.Ticks / (TimeSpan.TicksPerSecond * 15);
            if (!exact && bucket == lastSky)
                return;
            painter.Paint(sky, Ephemeris.SaoPaulo(utc));
            lastSky = bucket;
            skyChanged = true;
        }

        internal readonly Landscape.Stamp[] flowers;
        internal readonly int[] slope = new int[1440 - Shore], blend = new int[320];
        internal readonly double[] rowPhase = new double[1440 - Shore];
        internal readonly Random random;
        double meteor = -10, mx, my, nextMeteor;
        internal static double Clamp(double v)
        {
            return Math.Min(1, Math.Max(0, v));
        }

        internal static double Sq(double v)
        {
            return v * v;
        }

        internal SceneRenderer(Landscape landscape, int seed)
        {
            width = landscape.Width;
            heightPixels = landscape.Height;
            scale = landscape.Scale;
            sky = new int[landscape.Background.Length];
            painter = new SkyPainter(landscape);
            SetTime(DateTime.UtcNow);
            flowers = landscape.Flowers;
            random = new Random(seed);
            for (int j = 0; j < rowPhase.Length; j++)
            {
                rowPhase[j] = random.NextDouble() * 6.283;
                slope[j] = (int)((random.NextDouble() - .5) * (5 + j * .048));
            }

            for (int i = 0; i < blend.Length; i++)
                blend[i] = (int)(256 * Clamp((717 - Math.Abs(8 * i - 1788)) / 265.0));
            nextMeteor = 11 + random.NextDouble() * 9;
        }

        public bool IsWater(int x, int y)
        {
            return y >= Ground || (y >= Shore && sky[y / scale * width + x / scale] == 0);
        }

        public abstract void Draw(World state);
        internal abstract void DrawSpark(int x, int y, int color, int radius);
        internal abstract void DrawPetal(int x, int y, int r, double cs, double sn,
            double length, double thick, double alpha, bool pale);

        void Spark(int x, int y, int color, double lum, int radius)
        {
            x /= scale;
            y /= scale;
            radius = Math.Max(1, radius / scale);
            if (x < radius || x >= width - radius || y < radius || y >= heightPixels - radius || lum < .01)
                return;
            DrawSpark(x, y, Rgb.Color(color, lum), radius);
        }

        internal void Stars(double t)
        {
            if (t >= nextMeteor)
            {
                meteor = t;
                mx = 730 + random.NextDouble() * 1020;
                my = 30 + 180 * random.NextDouble();
                nextMeteor = t + 21 + 54 * random.NextDouble();
            }

            for (int i = 1; i <= 247; i++)
            {
                int x = 128 + (i * 129703) % 2389, y = 19 + ((i * 2371 + i * i * 91) % 434);
                if (SkyPainter.OnMoon(x, y)) continue;
                double glimmer = .46 + .4 * Math.Sin(t * (.6 + i % 12 * .094) + i * 1.47);
                Spark(x, y, 0xadf4ff, glimmer * glimmer * painter.Night, 3 + i % 4);
            }

            double age = t - meteor;
            if (age >= 0 && age < 1.6)
            {
                for (int i = 0; i < 105; i++)
                {
                    double a = age - i * .0025;
                    if (a < 0)
                        break;
                    double b = Clamp(a * 4) * Clamp((1.3 - a) * 2.2) * Sq(1 - i / 105.0);
                    int x = (int)(mx - 490 * a), y = (int)(my + 218 * a);
                    if (!SkyPainter.OnMoon(x, y)) Spark(x, y, 0xa0eaff, b * .62 * painter.Night, i < 5 ? 7 : 2);
                }
            }
        }

        // Keep the seeded wave phase and perspective identical across backends.
        internal void ReflectionRow(int j, double t, out int dx, out int ySky, out int yTree, out int level, out int shine)
        {
            double depth = j / (double)(1440 - Shore);
            double phase = rowPhase[j];
            double chop = Math.Sin(phase + t * .95) + .61 * Math.Sin(.37 * j + t * 1.62) + .52 * Math.Sin(.11 * j - t * 1.4);
            dx = (int)(chop * (3 + depth * 11)) + slope[j];
            ySky = Math.Max(0, Math.Min(Shore - 1, (int)(Shore - 1 - j * 1.71 + chop * (4 + 14 * depth))));
            yTree = Math.Min(Ground - 1, (int)(Ground - 1 - (j + Shore - Ground) * 2.47 + chop * (5 + 17 * depth)));
            level = (int)(135 - depth * 76 + 17 * chop);
            shine = (int)((72 + 46 * chop) * painter.Strength);
        }

        internal void Petals(Petal[] petals, double t)
        {
            for (int i = 0; i < petals.Length; i++)
            {
                Petal p = petals[i];
                if (p.Life <= 0)
                    continue;
                double alpha = Clamp(p.Rest > 0 ? p.Rest : 1);
                int x = (int)p.X / scale, y = (int)p.Y / scale;
                int r = (int)p.Size / scale + 2;
                if (x < r || y < r || x >= width - r || y >= heightPixels - r)
                    continue;
                Spark(x * scale, y * scale, 0xff2d65, .42 * alpha, r * scale + 5);
                double cs = Math.Cos(p.Spin), sn = Math.Sin(p.Spin), thick = 1.05 + .53 * p.Size * Math.Abs(Math.Cos(p.Roll));
                double length = (p.Size + .6) / scale;
                thick /= scale;
                DrawPetal(x, y, r, cs, sn, length, thick, alpha, p.Pale);
            }

            if (painter.Night < .01)
                return;
            for (int i = 0; i < 92; i++)
            {
                double a = .48 * t + .37 * i;
                int x = (int)(380 + (i * 1327) % 2120 + 63 * Math.Sin(a) + 15 * Math.Cos(1.4 * a + i));
                int y = (int)(801 + 187 * Math.Sin(.7 * a + 1.24 * i) + 24 * Math.Sin(a + .8 * i));
                double glow = Math.Max(0, Math.Sin(1.27 * t + i * 3.94 + Math.Sin(a)));
                Spark(x, y, i % 3 == 0 ? 0xffb075 : 0x8dfad7, glow * glow * .88 * painter.Night, 9);
            }
        }
    }
}
