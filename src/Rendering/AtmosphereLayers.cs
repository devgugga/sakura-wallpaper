using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract partial class SceneRenderer
    {
        // Two small, lazy fields, sampled in world space in both renderers.
        // The fourth channel of the sunlight field holds a separate shaft mask.
        internal const int Pitch = World.Width / 4 + 1, SunRows = 241, LakeRows = 65;
        int[] sunlight, vapor;
        byte[] shade;
        int lastX, lastY, lastLeaves, fogOffset;
        double fogGain;
        internal abstract void DrawAir(int[] field, bool upload, int top, int offset, int gain, int tint);

        static double Profile(double d)
        {
            double a = 1 / (1 + d * d);
            return a * a;
        }

        static double Beam(double slope, double angle, double width)
        {
            double u = (slope - angle) / width;
            return Profile(u) + .36 * Profile((u - 1.5) * 5) + .24 * Profile((u + .8) * 6);
        }

        bool Sunlight()
        {
            int sx = (int)(painter.sunX / 4), sy = (int)(painter.sunY / 4);
            int leaves = (int)(12 + 36 * (1 - seasons.Winter));
            if (sunlight != null && sx == lastX && sy == lastY && leaves == lastLeaves) return false;
            if (sunlight == null)
            {
                sunlight = new int[SunRows * Pitch];
                shade = new byte[sunlight.Length];
            }
            lastX = sx;
            lastY = sy;
            lastLeaves = leaves;
            Array.Clear(shade, 0, shade.Length);
            Array.Clear(sunlight, 0, sunlight.Length);
            painter.art.Occlusion(shade, Pitch, 4, leaves);

            // March one column at a time. Bilinear transport from the previous
            // column softens the penumbra without tracing rays at display resolution.
            for (int x = sx + 1; x < Pitch; x++)
            {
                double inv = 1.0 / (x - sx);
                double edge = Clamp((x - sx - 15) / 63.0);
                for (int y = sy; y < SunRows; y++)
                {
                    int k = y * Pitch + x;
                    double slope = (y - sy) * inv;
                    double previous = y - slope;
                    int row = (int)previous;
                    int at = row * Pitch + x - 1;
                    double incoming = x == sx + 1 ? 255 :
                        shade[at] + (shade[at + Pitch] - shade[at]) * (previous - row);
                    shade[k] = (byte)(incoming * (1 - shade[k] / 256.0) + .5);
                    double bands = .86 * Beam(slope,.235,.046) + Beam(slope,.365,.021)
                        + .72 * Beam(slope,.51,.083) + .84 * Beam(slope,.735,.04)
                        + .48 * Beam(slope,1.12,.14);
                    double light = edge * Clamp((SunRows - 1 - y) / 41.0) * Clamp(bands);
                    sunlight[k] = (int)(shade[k] * light) << 24;
                }
            }
            // Only the part of the arc above the mountains and behind the
            // crown can be seen. Keep its radius round in physical space.
            double center = 2020 - (sx * 4 - 832) * .52;
            for (int x = 0; x < Pitch; x++)
            {
                double dx = (4 * x - center) * stretch;
                if (Math.Abs(dx) > 809) continue;
                int limit = Math.Min(SunRows - 1, RidgeHeight(Math.Min(World.Width - 1,x * 4)) / 4);
                for (int y = 1; y < limit; y++)
                {
                    double d = Math.Sqrt(dx * dx + Sq(4 * y - 820 - (sy - 70) * 2)) - 688;
                    if (Math.Abs(d) > 100) continue;
                    int k = y * Pitch + x;
                    double visible = Clamp((limit - y) / 26.0) * Clamp(y / 18.0);
                    if (x > sx && y >= sy) visible *= shade[k] / 255.0;
                    else visible *= 1 - shade[k] / 255.0;
                    int red = (int)(visible * (205 * Profile((d - 25) / 25) + 86 * Profile((d + 34) / 21)));
                    int green = (int)(visible * 173 * Profile((d - 3) / 27));
                    int blue = (int)(visible * 217 * Profile((d + 23) / 31));
                    sunlight[k] |= red << 16 | green << 8 | blue;
                }
            }
            return true;
        }

        static int[] LakeMist()
        {
            var fog = new int[Pitch * LakeRows];
            for (int x = 0; x < Pitch; x++)
            {
                // Periodic noise with a smooth join at the panorama seam.
                double t = x / (Pitch - 1.0);
                double blend = t * t * (3 - 2 * t);
                for (int y = 1; y < LakeRows - 1; y++)
                {
                    double v = y / 9.0;
                    double n = Wisp(t * 16 + 64, v) * (1 - blend) + Wisp(t * 16 + 48, v) * blend;
                    double lift = 36 + 4 * Math.Sin(6 * Math.PI * t) + n * 12;
                    double a = (.55 + n) * Profile((y - lift) / 15) + .38 * Profile((y - 43 - n * 4) / 4);
                    fog[y * Pitch + x] = (int)(255 * Clamp(a) * Clamp((64 - y) / 10.0) * Clamp(y / 18.0)) << 24;
                }
            }
            return fog;
        }

        static double Wisp(double x, double y)
        {
            return SkyPainter.Noise(x, y) + .45 * SkyPainter.Noise(x * 2.7, y * 3.1)
                + .19 * SkyPainter.Noise(x * 7, y * 5);
        }

        internal void AtmosphereLayers(World world)
        {
            var a = world.Air;
            double sun = a.Shafts * Clamp((painter.Altitude - 4) / 7);
            if (sun > .012)
            {
                bool changed = Sunlight();
                int tint = Rgb.Color(0xffd993, sun * (.28 + .035 * Math.Sin(a.Motion * .53)));
                DrawAir(sunlight, changed, 0, 0, (int)(a.Bow * 68), tint);
            }
            if (a.Mist > .02)
            {
                bool changed = vapor == null;
                if (changed) vapor = LakeMist();
                fogOffset = (int)(((a.Drift * 23 + a.Motion * 3) / stretch * density / scale) % width);
                if (fogOffset < 0) fogOffset += width;
                fogGain = a.Mist * (.49 - .3 * painter.Night);
                DrawAir(vapor, changed, 792 / scale, fogOffset, 0, Rgb.Color(0xb9efff, fogGain));
            }
        }

        void SkyLife(World world)
        {
            var a = world.Air;
            if (a.Mist > .02)
            {
                for (int i = 0; i < 242; i++)
                {
                    int x = (i * 1277) % 2560, y = 26 + i * 43 % 24;
                    double b = (uint)vapor[y * Pitch + x / 4] >> 24;
                    Glyph((x + fogOffset * scale / (double)density) % World.Width, 792 + y * 4,
                        "~.-=:"[i % 5], 0xe1faff, b * fogGain / 337);
                }
            }
            CloudBanks(world);
            for (int i = 0; i < a.Count; i++)
                Swift(a.Flock[i], a.Visibility);
        }

        internal readonly Landscape.Stamp[] feathers = new Landscape.Stamp[16];

        // Overlapping rotated dashes trace a bent wing. The wrist leads
        // the tips on the upstroke and a short fork trails the body.
        void Swift(Atmosphere.Bird bird, double fade)
        {
            double x = bird.X, size = bird.Size;
            // When the sky closes, bank up and out of view before the flock despawns.
            double y = bird.Y - 470 * Sq(1 - fade);
            if (x < -30 || x > World.Width + 30 || y < -30) return;
            double facing = bird.Vx > 0 ? 1 : -1;
            double tilt = bird.Bank * facing;
            double reach = size * (22 - 5 * bird.Stroke * bird.Stroke);
            double rise = -size * (2 + 12 * bird.Stroke);
            double bend = size * (4 + 1.8 * bird.Stroke);
            int ink = Rgb.Color(0x081320, .64 * size);
            for (int side = -1; side <= 1; side += 2)
            {
                double length = reach * (side == facing ? .78 : 1);
                for (int j = 0; j < 9; j++)
                {
                    double t = (j + .5) / 9;
                    double dx = side * length * t;
                    double dy = rise * t - 4 * bend * t * (1 - t) + tilt * dx;
                    double slope = side * (rise - 4 * bend * (1 - 2 * t)) / length + tilt;
                    int k = Math.Max(0, Math.Min(15, (int)(8 + 6 * slope)));
                    int px = (int)((x + dx / stretch) * density / scale + .5);
                    int py = (int)((y + dy) / scale + .5);
                    if (px < 12 || px >= width - 12 || py < 12 || py >= heightPixels - 12) continue;
                    DrawGlyph(px, py, feathers[k], ink);
                    if (j < 6) DrawGlyph(px, py + 1, feathers[k], ink);
                    if (j == 7 && side < 0)
                        DrawGlyph(px, py - 1, feathers[k], Rgb.Color(0xffebcb, .15 * fade));
                }
                Glyph(x - 4 * facing * size / stretch, y + size * (1 + side * 1.1),
                    side * facing > 0 ? '/' : '\\', 0x081320, .65);
            }
            Glyph(x, y, 'o', 0x081320, .7);
            Glyph(x + facing * 2 / stretch, y, '-', 0x081320, .65);
            Glyph(x + facing * 2 / stretch, y - 1.7, '-', 0xffdfaa, fade * .21);
        }

        static readonly double[] cloudPhases = CloudPhases();

        static double[] CloudPhases()
        {
            var values = new double[164];
            for (int i = 0; i < 82; i++)
            {
                values[i * 2] = Math.Sin(i);
                values[i * 2 + 1] = Math.Cos(i);
            }
            return values;
        }

        void CloudBanks(World world)
        {
            var a = world.Air;
            double amount = Math.Min(1, world.Weather.Cloud + a.Moisture * .57);
            if (amount < .03) return;
            for (int i = 0; i < 9; i++)
            {
                double drift = a.Drift * (19 + 6 * (i % 3)) / stretch;
                double center = (i * 971 + 400 + drift % 3400 + 3400) % 3400 - 420;
                double h = 49 + i * 151 % 340 + 11 * Math.Sin(a.Motion * .13 + i);
                double billow = Math.Sin(a.Motion * .26 + i * 11);
                if (center < -360 || center > 2920) continue;
                double cs = Math.Cos(billow), sn = Math.Sin(billow);
                for (int j = 0; j < 82; j++)
                {
                    double u = (j * 47 % 83 - 41) / 41.0;
                    double brightness = amount * (.36 - painter.Night * .21) * (1 - u * u);
                    if (brightness < .035) continue;
                    double x = center + u * (313 + 46 * billow) / stretch;
                    double y = h + 16 * u + (j * 23 % 37 - 24) * (1 - u * u) * (1.5 + billow * .55);
                    if (x < 12 || x >= 2548 || y > RidgeHeight((int)x)) continue;
                    Glyph(x,y,"~.=+:%-@"[j % 8],0xedf4ff,brightness * (.78 + .22 * (cs * cloudPhases[j*2] + sn * cloudPhases[j*2+1])));
                }
            }
        }
    }
}
