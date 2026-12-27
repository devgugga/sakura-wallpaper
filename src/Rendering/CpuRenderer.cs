using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class CpuRenderer : SceneRenderer
    {
        public readonly int[] Pixels;
        readonly int[] sky, terrain;

        public CpuRenderer(Landscape landscape, int seed) : base(landscape, seed)
        {
            Pixels = new int[width * heightPixels];
            sky = new int[width * (Ground / scale)];
            terrain = new int[sky.Length];
            landscape.ReadTerrain(terrain, null);
            SetTime(DateTime.UtcNow);
        }

        public override bool IsWater(int x, int y)
        {
            return y >= Ground || (y >= Shore && sky[y / scale * width + x * density / scale] == 0);
        }

        internal override void PaintSky(Ephemeris time, bool gradual)
        {
            painter.Begin(time);
            painter.Paint(sky, time, 0, Ground / scale, terrain);
        }

        readonly int[] exposure = new int[World.Width * 2];
        static readonly int[] highlights = Highlights();

        static int[] Highlights()
        {
            var colors = new int[256];
            for (int i = 0; i < colors.Length; i++) colors[i] = Rgb.Mul(0x91baff, i);
            return colors;
        }

        void Illuminate()
        {
            for (int x = 0; x < width; x++) exposure[x] = FlashAt(x * scale / density);
            for (int i = 0; i < sky.Length;)
                for (int x = 0; x < width; x++, i++)
                {
                    int strength = (int)((uint)terrain[i] >> 24) * exposure[x] >> 8;
                    Pixels[i] = Rgb.Add(sky[i], highlights[strength]);
                }
        }

        int[] oldSky;
        internal override void RememberSky()
        {
            if (oldSky == null) oldSky = new int[sky.Length];
            Array.Copy(sky, oldSky, sky.Length);
        }

        public override void Draw(World state)
        {
            PrepareFlash(state);
            int clouds = CloudBlend(state);
            if (clouds == 0) oldSky = null;
            if (clouds > 0)
            {
                for (int i = 0; i < sky.Length; i++)
                    Pixels[i] = SkyPainter.Lerp(sky[i], oldSky[i], clouds);
            }
            else if (flash == 0) Buffer.BlockCopy(sky, 0, Pixels, 0, sky.Length * 4);
            else Illuminate();
            if (Options.Stars && painter.Night > .01)
                Stars(state.Time);
            StormLight(state);
            DrawFlowers(state.Tree);
            Branches(state);
            Lake(state.Lake.Heights, state.Time);
            AtmosphereLayers(state);
            Petals(state);
        }

        internal override void DrawAir(int[] field, bool upload, int top, int offset, int gain, int tint)
        {
            int dx = 4 * density / scale, dy = 4 / scale;
            int rows = (field.Length / Pitch - 1) * dy;
            for (int y = 0; y < rows; y++)
            {
                int row = y / dy * Pitch, v = y % dy;
                int dest = (top + y) * width;
                for (int x = 0; x < width; x += dx)
                {
                    int k = row + x / dx;
                    uint a = (uint)field[k], b = (uint)field[k+1];
                    uint c = (uint)field[k+Pitch], d = (uint)field[k+Pitch+1];
                    if ((a | b | c | d) == 0) continue;
                    int left = (int)(a >> 24) * (dy-v) + (int)(c >> 24) * v;
                    int right = (int)(b >> 24) * (dy-v) + (int)(d >> 24) * v;
                    for (int u = 0; u < dx; u++)
                    {
                        int light = (left * (dx-u) + right * u) / (dx * dy);
                        int color = Rgb.Mul(tint, light);
                        if (gain != 0)
                            for (int shift = 0; shift < 24; shift += 8)
                            {
                                int l = (int)(a >> shift & 255) * (dy-v) + (int)(c >> shift & 255) * v;
                                int r = (int)(b >> shift & 255) * (dy-v) + (int)(d >> shift & 255) * v;
                                color += (((l * (dx-u) + r * u) / (dx * dy) * gain) >> 8) << shift;
                            }
                        int pos = x + u + offset;
                        if (pos >= width) pos -= width;
                        Pixels[dest + pos] = Rgb.Add(Pixels[dest + pos], color);
                    }
                }
            }
        }

        void DrawFlowers(Canopy tree)
        {
            int[] image = Pixels;
            for (int n = 0; n < flowers.Length; n++)
            {
                double x, y;
                int ink = seasons.Ink[n];
                if (ink==0) continue;
                tree.Position(n, out x, out y);
                if (flash != 0) ink = BlossomInk(ink, x, y);
                int origin = (int)(x * density / scale + .5) + (int)(y / scale + .5) * width;
                Landscape.Pixel[] dots = flowers[n].Dots;
                for (int j = 0; j < dots.Length; j++)
                {
                    int i = origin + dots[j].Offset;
                    image[i] = Rgb.Add(Rgb.Mul(image[i], dots[j].Keep), Rgb.Mul(ink, dots[j].Alpha));
                }
            }
        }

        internal override void DrawGlyph(int x, int y, Landscape.Stamp stamp, int color)
        {
            foreach (var dot in stamp.Dots)
            {
                int i = x + y * width + dot.Offset;
                Pixels[i] = Rgb.Add(Rgb.Mul(Pixels[i], dot.Keep), Rgb.Mul(color, dot.Alpha));
            }
        }

        internal override void DrawSpark(int x, int y, int c, int radius, int extent)
        {
            for (int j = -extent; j <= extent; j++)
                for (int i = -extent; i <= extent; i++)
                {
                    int k = (y + j) * width + x + i;
                    int brightness = 255 * radius / (radius + (i * i + j * j) * 12);
                    Pixels[k] = Rgb.Add(Pixels[k], Rgb.Mul(c, brightness));
                }
        }

        void Lake(float[] height, double t)
        {
            // Project the current frame onto the lake. The local slope controls the
            // reflected sample. Far ripples are compressed into a few scanlines.
            // One water cell maps to 8 output pixels in detail or 4 in Eco.
            // Calculate its reflected coordinates and tint just once.
            int shift = scale == 1 ? 0 : 1;
            int span = 8 * density >> shift;
            int[] pixels = Pixels;
            SetLakeClock(t);
            for (int j = 0; j < World.Height - Shore; j += (j < Ground - Shore ? scale : 2))
            {
                int row = ((Shore + j) / scale) * width;
                int dx, ySky, yTree, level, shine;
                ReflectionRow(j, out dx, out ySky, out yTree, out level, out shine);
                int k = (1 + j / 3) * stride + 1;
                for (int x = 0, dest = row; x < World.Width; x += 8, k++, dest += span)
                {
                    double grad = height[k + 1] - height[k - 1], dy = height[k + stride] - height[k - stride];
                    int sourceX = Math.Max(0, Math.Min(2560 - 8, x + dx + (int)(28 * grad)));
                    int mix = j >= Ground - Shore ? blend[x / 8] : 0;
                    int sourceY = Math.Max(0, Math.Min(Shore - 1 + (mix * (Ground - Shore) >> 8), ySky + ((yTree - ySky) * mix >> 8) + (int)(dy * 32)));
                    int src = (sourceY >> shift) * width + (sourceX * density >> shift);
                    int light = Math.Min(105, (int)(Math.Max(0, dy * .85 + grad * .35) * 98));
                    int band = Math.Abs(x - painter.LightX + dx * 3), spread = 54 + j / 4;
                    if (band < spread)
                        light += Math.Max(0, shine * (spread - band) / spread) / 2;
                    int tint = painter.WaterColor + Rgb.Mul(painter.Glint, Math.Min(68, light));
                    if (flash != 0)
                    {
                        // Steeper wave faces catch a narrow broken path of light.
                        int reach = 118 + (j >> 2);
                        int path = Math.Max(0, reach - Math.Abs(x - strike + dx * 4));
                        int glint = flash * path / reach * (18 + Math.Min(160, light * 5)) >> 8;
                        tint = Rgb.Add(tint, highlights[glint]);
                    }
                    int power = Math.Max(12, Math.Min(157, level + (int)(dy * 42)));
                    // Wave slopes are shared, but a single cell can contain both
                    // water and fine terrain strokes at the horizon or the roots.
                    if (j < Ground - Shore)
                    {
                        for (int p = 0; p < span; p++)
                            if (sky[dest + p] == 0)
                                pixels[dest + p] = Rgb.Add(tint, Rgb.Mul(pixels[src + p], power));
                        continue;
                    }
                    for (int p = 0; p < span; p += 4)
                    {
                        pixels[dest + p] = Rgb.Add(tint, Rgb.Mul(pixels[src + p], power));
                        pixels[dest + p + 1] = Rgb.Add(tint, Rgb.Mul(pixels[src + p + 1], power));
                        pixels[dest + p + 2] = Rgb.Add(tint, Rgb.Mul(pixels[src + p + 2], power));
                        pixels[dest + p + 3] = Rgb.Add(tint, Rgb.Mul(pixels[src + p + 3], power));
                    }
                }

                // Reflection detail is limited by the wave grid. Reuse one scanline
                // per pair below the island and keep the shoreline at native resolution.
                if (scale == 1 && j >= Ground - Shore && row + width * 2 <= pixels.Length)
                    Buffer.BlockCopy(pixels, row * 4, pixels, (row + width) * 4, width * 4);
            }
        }

        internal override void DrawRain(int x, int y, int length, int tilt, int ink)
        {
            for (int j = -length; j <= length; j++)
            {
                int k = (y + j) * width + x + j * tilt / length;
                Pixels[k] = Rgb.Add(Pixels[k], Rgb.Mul(ink, (length + j) * 127 / length));
            }
        }

        internal override void DrawPetal(int x, int y, int r, double cs, double sn,
            double length, double thick, double alpha, bool pale)
        {
            for (int j = -r; j <= r; j++)
                for (int h = -r; h <= r; h++)
                {
                    double u = (h * cs + j * sn) / length, v = (j * cs - h * sn) / thick - .32 * u * u;
                    double d = Sq(u) + Sq(v) * (1 + .42 * u);
                    if (d > 1.25)
                        continue;
                    int k = (y + j) * width + x + h;
                    Pixels[k] = Rgb.Add(Pixels[k], Rgb.Color(v < -.36 ? seasons.Edge : (pale ? seasons.Pale : seasons.Petal), alpha * Clamp((1.25 - d) * 2.8) * (.89 - .25 * u)));
                }
        }
    }
}
