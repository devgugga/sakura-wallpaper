using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract partial class SceneRenderer
    {
        // Quantize once for identical lighting in software and Scene.hlsl. Keep
        // the existing single, soft pulse and attenuate it in daylight.
        internal int flash, strike;

        internal void PrepareFlash(World world)
        {
            var weather = world.Weather;
            flash = Options.Reduced || weather.Reduced || !weather.Target.Thunder ? 0 :
                (int)(weather.Flash * (185 + 212 * painter.Night));
            strike = weather.StrikeX;
        }

        internal int FlashAt(int x)
        {
            int distance = Math.Max(0, 2048 - Math.Abs(x - strike));
            return flash * (44 + ((distance * distance * 212) >> 22)) >> 8;
        }

        internal int BlossomInk(int ink, double x, double y)
        {
            // The outer, upper branches see more open sky than the inner crown.
            int exposure = 206 - (int)y / 8 - (int)((x - 1788) * stretch) / 7;
            int gain = flash * Math.Max(12, exposure) >> 8;
            return Rgb.Add(ink, Rgb.Mul(0x9dcaff, Math.Min(230, gain)));
        }

        int RidgeHeight(int x)
        {
            if ((uint)x >= World.Width) return 0;
            int crest = Shore;
            for (int i = 0; i < 4; i++) crest = Math.Min(crest, ridges[(i * World.Width + x) * density]);
            return crest;
        }

        // Terminate the bolt and each fork behind the actual mountain silhouette.
        internal void StormLight(World world)
        {
            double light = world.Weather.Flash;
            if (flash == 0) return;
            int x = world.Weather.StrikeX;
            uint seed = (uint)(x + 1);
            int drift = 0;
            for (int j = 0; j * 4 < Shore; j++)
            {
                int y = 22 + j * 4;
                seed = unchecked(seed * 1664525u + 1013904223u);
                if (j % 9 == 0) drift = (int)(seed >> 29) - 3;
                int step = drift + (int)((seed >> 20) & 7) - 3;
                x += step;
                int gap = RidgeHeight(x) - y;
                if (gap <= 0) break;
                double gain = light * Clamp(gap / 28.0);
                Spark(x, y, 0x88aeff, gain, 47);
                Spark(x, y, 0xe3efff, gain * 1.6, 9);
                if (j % 2 == 0) Glyph(x, y, step > 0 ? '\\' : '/', 0xbedcff, gain);
                if ((seed & 31) == 7)
                {
                    int fork = x, sign = drift > 0 ? -1 : 1;
                    uint twig = seed;
                    for (int b = 1; b < 38; b++)
                    {
                        twig = unchecked(twig * 1103515245u + 12345u);
                        fork += sign * ((int)(twig >> 28) - 4);
                        if (y + b * 3 >= RidgeHeight(fork)) break;
                        double fade = gain * (1 - b / 38.0);
                        Spark(fork, y + b * 3, 0xb3e0ff, fade, 15);
                        if (b % 3 == 1) Glyph(fork,y+b*3,sign<0 ? '/' : '\\',0xbedcff,fade);
                    }
                }
            }
        }

        // A single stroke per drop in the instanced sprite batch. The simulation
        // projects its actual landing point onto the shared wave field.
        internal abstract void DrawRain(int x, int y, int length, int tilt, int ink);

        readonly int[] tiltByLength = new int[16];

        void Rainfall(World world)
        {
            Weather weather = world.Weather;
            if (weather.Count == 0) return;
            // Project the wind once per streak length, preserving rounding.
            for (int len = 1; len < tiltByLength.Length; len++)
                tiltByLength[len] = (int)Math.Round(len * world.Wind * .17);
            double rainLight = .8 + weather.Rain * .2;
            double flashLight = 1 + (flash == 0 ? 0 : weather.Flash * .75);
            for (int i = 0; i < weather.Count; i++)
            {
                Drop d = weather.Drops[i];
                int length = (int)((5 + d.Depth * 10) / scale);
                int tilt = tiltByLength[length];
                int x = (int)(d.X * density / scale) - tilt, y = (int)(d.Y / scale) - length;
                if (x < length || x >= width - length || y < length || y >= heightPixels - length) continue;
                double gain = (.12 + .43 * d.Depth) * rainLight * flashLight;
                DrawRain(x, y, length, tilt, Rgb.Color(0xa8dfff, gain));
                if (i % 7 == 0)
                    Glyph(d.X, d.Y, tilt > 1 ? '\\' : tilt < -1 ? '/' : '|', 0xb3e1ff, gain);
            }
            foreach (var splash in weather.Splashes)
            {
                if (splash.Speed == 0 || splash.Age >= .69) continue;
                double age = splash.Age / .69;
                double r = 3 + 32 * Math.Sqrt(age) * (.45 + .55 * splash.Depth);
                double gain = (.5 + .48 * splash.Depth) * Sq(1 - age);
                int x = (int)splash.X, y = (int)splash.Y;
                Spark(x, y - (int)(8 * Math.Sin(age * 5)), 0xb9eeff, gain, 7);
                // All seven points on each side share a color and falloff.
                SparkStyle lower = Glow(0x80cbff, gain * .65, 4);
                SparkStyle upper = Glow(0xc4deff, gain * .37, 3);
                for (int j = -3; j <= 3; j++)
                {
                    double u = j * .32;
                    int dx = (int)(r * u / stretch);
                    int dy = (int)(r * .24 * Math.Sqrt(1 - u * u));
                    int px = (x + dx) * density / scale;
                    PlaceSpark(px, (y + dy) / scale, lower);
                    PlaceSpark(px, (y - dy) / scale, upper);
                }
            }
        }

        // Nycticorax nycticorax. The back is dark, the wing silver and the
        // crown ends in fine white plumes. All offsets pivot about the feet.
        void Heron(World world)
        {
            var life = world.Life;
            double f = life.Fishing;
            double light = seasons.Autumn * Clamp(f * 3);
            if (light < .01) return;
            double flight = Math.Sin(f * Math.PI);
            double x = life.RoostX + (1 - f) * 205 / stretch;
            double y = 1053 - (1 - f) * 397 - flight * 86;
            double dip = life.Dip;
            double neck = 4 * Math.Sin(world.Time * 1.5) * (1 - dip);
            double headX = x - (18 + dip * 24) / stretch;
            double headY = y - 63 + 55 * dip + neck;
            for (int j = 0; j < 9; j++)
            {
                double u = j / 8.0;
                double px = x - (12 + 18 * dip) / stretch;
                Glyph(px * (1-u) + headX * u, (y-31) * (1-u) + headY * u, "o@%+"[j%4], 0xd9eaff, .86 * light);
                for (int side = -1; side <= 1; side += 2)
                    Spark((int)(x + (side * 6 - u * 4) / stretch), (int)(y - j * 3), 0xf5bd6b, .68 * light, 4);
                Glyph(headX + (5 + 4*j) / stretch, headY - 4 + j*j*.19, '~', 0xffffff, light * .75);
                Spark((int)(headX - (6 + j*3.3) / stretch), (int)(headY + j*(.31 + 3*dip)), 0xffbd68, light, 5);
            }
            for (int j = -4; j <= 4; j++)
                for (int k = -3; k <= 3; k++)
                {
                    if (j*j + k*k*1.8 > 17) continue;
                    double px = x + (j*6 + 5) / stretch, py = y - 34 + k*5 + 6*dip;
                    int ink = k < -1 ? 0x426499 : k >= 2 || j < -2 ? 0xdbe8ff : 0x8da8ce;
                    Glyph(px, py, "@o%#"[Math.Abs(j+k)%4], ink, light);
                    Spark((int)px, (int)py, ink, .57 * light, 7);
                    if (f > .96)
                    {
                        int row = (int)(World.Ground + (World.Ground - py) * .56);
                        int cell = 1 + (int)px / 8 + (1 + (row - Shore) / 3) * stride;
                        double offset = 5 * Math.Sin(row * 2.1 + world.Time * 3) + 10 * world.Lake.Heights[cell];
                        Spark((int)(px + offset),row,ink,.24 * light,7);
                    }
                }
            for (int j = -2; j <= 2; j++)
                for (int k = -1; k <= 1; k++)
                    Glyph(headX + j*4/stretch, headY + k*5, k < 0 ? '#' : 'o',
                        k < 0 ? 0x355482 : 0xe4f2ff, light);
            Spark((int)(headX - 4/stretch), (int)headY, 0xff4c1c, light, 7);
            if (flight < .01) return;
            for (int j = 0; j < 13; j++)
            {
                double flap = flight * Math.Sin(world.Time * 13) * j * 4;
                Glyph(x + j*4/stretch, y - 36 - flap, '/', 0xb3e0ff, light * flight);
                Glyph(x - j*4/stretch, y - 36 - flap, '\\', 0xd3e3ff, light * flight);
            }
        }
    }
}
