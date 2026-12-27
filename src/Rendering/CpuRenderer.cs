using System;
using Sakura.Application;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class CpuRenderer : ISceneRenderer
    {
        const int Shore = World.Shore, Ground = World.Ground, stride = Surface.Stride;
        readonly int scale, width, heightPixels;
        readonly int[] sky;
        readonly SkyPainter painter;
        long lastSky = long.MinValue;
        public void SetTime(DateTime utc, bool exact = false)
        {
            long bucket = utc.Ticks / (TimeSpan.TicksPerSecond * 15);
            if (!exact && bucket == lastSky)
                return;
            painter.Paint(sky, Ephemeris.SaoPaulo(utc));
            lastSky = bucket;
        }

        readonly Landscape.Stamp[] flowers;
        public readonly int[] Pixels;
        readonly int[] slope = new int[1440 - Shore], blend = new int[320];
        readonly double[] rowPhase = new double[1440 - Shore];
        readonly Random random;
        double meteor = -10, mx, my, nextMeteor;
        static double Clamp(double v)
        {
            return Math.Min(1, Math.Max(0, v));
        }

        static double Sq(double v)
        {
            return v * v;
        }

        public CpuRenderer(Landscape landscape, int seed)
        {
            width = landscape.Width;
            heightPixels = landscape.Height;
            scale = landscape.Scale;
            sky = new int[landscape.Background.Length];
            painter = new SkyPainter(landscape);
            SetTime(DateTime.UtcNow);
            flowers = landscape.Flowers;
            Pixels = new int[width * heightPixels];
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

        public void Draw(World state)
        {
            Buffer.BlockCopy(sky, 0, Pixels, 0, sky.Length * 4);
            if (painter.Night > .01)
                Stars(state.Time);
            DrawFlowers(state.Tree);
            Lake(state.Lake.Heights, state.Time);
            Petals(state.Petals, state.Time);
        }

        void DrawFlowers(Canopy tree)
        {
            int[] image = Pixels;
            for (int n = 0; n < flowers.Length; n++)
            {
                double x, y;
                tree.Position(n, out x, out y);
                int origin = (int)(x / scale + .5) + (int)(y / scale + .5) * width;
                Landscape.Pixel[] dots = flowers[n].Dots;
                int ink = flowers[n].Ink;
                for (int j = 0; j < dots.Length; j++)
                {
                    int i = origin + dots[j].Offset;
                    image[i] = Rgb.Add(Rgb.Mul(image[i], dots[j].Keep), Rgb.Mul(ink, dots[j].Alpha));
                }
            }
        }

        void Spark(int x, int y, int color, double lum, int radius)
        {
            x /= scale;
            y /= scale;
            radius = Math.Max(1, radius / scale);
            if (x < radius || x >= width - radius || y < radius || y >= heightPixels - radius || lum < .01)
                return;
            int c = Rgb.Color(color, lum);
            for (int j = -radius; j <= radius; j++)
                for (int i = -radius; i <= radius; i++)
                {
                    int k = (y + j) * width + x + i;
                    int brightness = 255 * radius / (radius + (i * i + j * j) * 12);
                    Pixels[k] = Rgb.Add(Pixels[k], Rgb.Mul(c, brightness));
                }
        }

        void Stars(double t)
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
                if (SkyPainter.OnMoon(x,y))continue;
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
                    int x=(int)(mx-490*a), y=(int)(my+218*a);
                    if(!SkyPainter.OnMoon(x,y))Spark(x, y, 0xa0eaff, b * .62 * painter.Night, i < 5 ? 7 : 2);
                }
            }
        }

        void Lake(float[] height, double t)
        {
            // Project the current frame onto the lake. The local slope controls the
            // reflected sample. Far ripples are compressed into a few scanlines.
            // One water cell maps to 8 output pixels in detail or 4 in Eco.
            // Calculate its reflected coordinates and tint just once.
            int shift = scale == 1 ? 0 : 1;
            int span = 8 >> shift;
            int[] pixels = Pixels;
            for (int j = 0; j < World.Height - Shore; j += (j < Ground - Shore ? scale : 2))
            {
                int row = ((Shore + j) / scale) * width;
                double depth = j / (double)(1440 - Shore);
                double phase = rowPhase[j];
                double chop = Math.Sin(phase + t * .95) + .61 * Math.Sin(.37 * j + t * 1.62) + .52 * Math.Sin(.11 * j - t * 1.4);
                int dx = (int)(chop * (3 + depth * 11)) + slope[j];
                int ySky = Math.Max(0, Math.Min(Shore - 1, (int)(Shore - 1 - j * 1.71 + chop * (4 + 14 * depth))));
                int yTree = Math.Min(Ground - 1, (int)(Ground - 1 - (j + Shore - Ground) * 2.47 + chop * (5 + 17 * depth)));
                int level = (int)(135 - depth * 76 + 17 * chop);
                int shine = (int)((72 + 46 * chop) * painter.Strength);
                int k = (1 + j / 3) * stride + 1;
                for (int x = 0, dest = row; x < World.Width; x += 8, k++, dest += span)
                {
                    if (j < Ground - Shore && sky[dest] != 0)
                        continue;
                    double grad = height[k + 1] - height[k - 1], dy = height[k + stride] - height[k - stride];
                    int sourceX = Math.Max(0, Math.Min(2560 - 8, x + dx + (int)(28 * grad)));
                    int mix = j >= Ground - Shore ? blend[x / 8] : 0;
                    int sourceY = Math.Max(0, Math.Min(Shore - 1 + (mix * (Ground - Shore) >> 8), ySky + ((yTree - ySky) * mix >> 8) + (int)(dy * 32)));
                    int src = (sourceY >> shift) * width + (sourceX >> shift);
                    int light = Math.Min(105, (int)(Math.Max(0, dy * .85 + grad * .35) * 98));
                    int band = Math.Abs(x - painter.LightX + dx * 3), spread = 54 + j / 4;
                    if (band < spread)
                        light += Math.Max(0, shine * (spread - band) / spread) / 2;
                    int tint = painter.WaterColor + Rgb.Mul(painter.Glint, Math.Min(68, light));
                    int power = Math.Max(12, Math.Min(157, level + (int)(dy * 42)));
                    for (int p = 0; p < span; p += 4)
                    {
                        pixels[dest + p] = tint + Rgb.Mul(pixels[src + p], power);
                        pixels[dest + p + 1] = tint + Rgb.Mul(pixels[src + p + 1], power);
                        pixels[dest + p + 2] = tint + Rgb.Mul(pixels[src + p + 2], power);
                        pixels[dest + p + 3] = tint + Rgb.Mul(pixels[src + p + 3], power);
                    }
                }

                // Reflection detail is limited by the wave grid. Reuse one scanline
                // per pair below the island and keep the shoreline at native resolution.
                if (scale == 1 && j >= Ground - Shore && row + width * 2 <= pixels.Length)
                    Buffer.BlockCopy(pixels, row * 4, pixels, (row + width) * 4, width * 4);
            }
        }

        void Petals(Petal[] petals, double t)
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
                for (int j = -r; j <= r; j++)
                    for (int h = -r; h <= r; h++)
                    {
                        double u = (h * cs + j * sn) / length, v = (j * cs - h * sn) / thick - .32 * u * u;
                        double d = Sq(u) + Sq(v) * (1 + .42 * u);
                        if (d > 1.25)
                            continue;
                        int k = (y + j) * width + x + h;
                        Pixels[k] = Rgb.Add(Pixels[k], Rgb.Color(v < -.36 ? 0xffc5d4 : (p.Pale ? 0xff9fb9 : 0xff427e), alpha * Clamp((1.25 - d) * 2.8) * (.89 - .25 * u)));
                    }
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
