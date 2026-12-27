using System;
using System.IO;

namespace Sakura.Landscape
{
    sealed partial class LandscapeBuilder
    {
        public static void Main()
        {
            new LandscapeBuilder().PaintLandscape();
        }

        const int Horizon = 963, Ground = 1068;
        int Width, density;
        const int MX = 771, TX = 1788;
        int[] ridges, sky;
        static double Noise(double x, int seed)
        {
            int i = (int)Math.Floor(x);
            return L(Hash(i + seed), Hash(i + 1 + seed), Ease(0, 1, x - i)) - .5;
        }

        static double Field(double x, double y)
        {
            int iy = (int)Math.Floor(y);
            return L(Noise(x, iy * 1237), Noise(x, (iy + 1) * 1237), Ease(0, 1, y - iy));
        }

        void DotAt(int x, int y, int ink, double gain)
        {
            if ((uint)x >= Width || (uint)y >= Ground)
                return;
            int k = x + y * Width;
            sky[k] = Add(sky[k], ink, gain);
        }

        void Mark(char c, int x, int y, int ink, double gain)
        {
            foreach (Dot p in font[c])
                DotAt(x + (int)p.x, y + (int)p.y, ink, p.a * gain);
        }

        static double Bell(double x)
        {
            return Math.Exp(-x * x);
        }

        void MountainsWide()
        {
            for (int layer = 0; layer < 4; layer++)
            {
                for (int x = 0; x < Width; x++)
                {
                    double a = x + layer * 700, edge = Math.Abs(x / (double)density - 865) / 1100.0;
                    double high = 188 * Bell((x - 340 - 125 * layer) / 143.0) + 241 * Bell((x - 1290 + 60 * layer) / 173.0);
                    // Two valleys flank the central pass. Use native-scale noise and
                    // glyph spacing across the entire panorama, including the seam.
                    if (density == 2)
                        high = 155 * Bell((x - 460 - 174 * layer) / 244.0)
                             + 106 * Bell((x - 1000 + 77 * layer) / 139.0)
                             + 214 * Bell((x - 2350 + 87 * layer) / 229.0)
                             + 130 * Bell((x - 2770 - 65 * layer) / 168.0)
                             + 120 * Bell((x - 4610 + 32 * layer) / 235.0);
                    double ridge = 154 * Noise(a / 233, 871) + 74 * Noise(a / 67, 43) + 29 * Noise(a / 19, 32) + 14 * Noise(a / 7, 9) + 5 * Noise(a / 2.2, 752);
                    double crest = Horizon - 227 + layer * 58 - 190 * edge - (high + ridge) * (1 - .135 * layer);
                    if (layer > 1)
                        crest -= Math.Max(0, 25 * Noise(x / 3.0, layer * 37) + 17 * Noise(x / 8.0, layer * 37));
                    ridges[layer * Width + x] = Math.Max(0, (int)crest);
                    int shade = Mix(0x153349, 0x030d19, layer / 3.0);
                    for (int y = Math.Max(0, (int)crest); y < Horizon; y++)
                    {
                        double fog = Bell((y - Horizon + 42) / 146.0) * (.8 + .33 * Field(x * .008, y * .06));
                        double light = .35 + .65 * Bell((x - MX * density) / (810.0 * density));
                        int c = Mul(shade, light * (.9 + .25 * Field(x * .024 + y * .004, y * .004)));
                        c = Add(c, 0x438293, light * (fog * (.6 - layer * .12) + .18 * Bell((y - crest) / 23.0)));
                        sky[y * Width + x] = c;
                        if (x % 8 == 0 && y % 9 == 0)
                            Mark(Code(y * Width + x), x, y, 0x56b7da, (.08 + .27 * Bell((y - crest) / 49.0)) * Hash(x + 113 * y) * light);
                    }
                }
            }

            for (int i = 0; i < 450 * density; i++)
            {
                int x = (int)(Hash(19 * i) * Width), y = Horizon - 2 - (int)(24 * Hash(15 * i));
                if (Noise(x * .014, 603) < .05)
                    continue;
                double power = Hash(32 * i) * .86;
                // Only the reflection pass should put distant lights on the lake.
                // A faint halo below the horizon would register as solid terrain.
                for (int k = -4; k <= 4; k++)
                    for (int j = -3; j <= 3 && y + j < Horizon; j++)
                        DotAt(x + k, y + j, 0xffc782, power * Bell(k / 2.1) * Bell(j / 1.6));
            }
        }

        void Island()
        {
            for (int x = TX * density - 535; x <= TX * density + 535; x++)
            {
                double u = (x - TX * density) / 530.0, k = Sat(1 - u * u);
                int top = (int)(Ground - (27 + 58 * k + 24 * Noise(x / 47.0, 349) + 14 * Noise(x / 8.0, 816)) * Math.Sqrt(k));
                for (int y = top; y < Ground; y++)
                {
                    double grass = Ease(top + 23, top, y) * Hash(x + 5 * y);
                    int c = Add(0x03111a, 0x1d9281, .13 * Field(x * .06, y * .05) + .48 * grass);
                    sky[y * Width + x] = c;
                }

                if (x % 3 == 0)
                    Mark(Code(x), x, top - 1, 0x44f0be, .51 * Hash(x));
                if (x % 7 == 0)
                    Mark('*', x, top + (int)(13 * Hash(x)), 0xff6f98, Hash(x + 751));
            }
        }

        BinaryWriter writer;
        int total;
        void RecordGlyph(char c, double x, double y, double size, double angle, int ink, double gain)
        {
            double sx = TX + (x - 540) * 1.13, sy = Ground + 2 + (y - shore) * 1.13;
            if (sy < 28 || sy > Ground - 2)
                return;
            writer.Write((float)sx);
            writer.Write((float)sy);
            writer.Write((byte)c);
            writer.Write((float)angle);
            writer.Write((float)size);
            writer.Write(ink);
            writer.Write((float)(gain * Ease(Ground, Ground - 23, sy)));
            writer.Write(petalLayer);
            total++;
        }

        void WriteTerrain(int columns)
        {
            density = columns;
            Width = 2560 * columns;
            ridges = new int[Width * 4];
            sky = new int[Width * Ground];
            MountainsWide();
            Island();
            for (int i = 0; i < sky.Length; i++)
            {
                double u = (i % Width - Width / 2) / (Width * .5), v = (i / Width - 720) / 720.0;
                sky[i] = Mul(sky[i], 1 - .39 * Sq(u) - .13 * Sq(v));
            }
            foreach (int ridge in ridges) writer.Write((short)ridge);
            byte[] data = new byte[sky.Length * 4];
            Buffer.BlockCopy(sky, 0, data, 0, data.Length);
            writer.Write(data);
        }

        public void PaintLandscape()
        {
            t = 10.23;
            bounds = Scene;
            Camera();
            // Preserve the original lighting seed. The film consumed eight random values
            // for each of 6,900 airborne particles before illuminating the canopy.
            for (int i = 0; i < 6900 * 8; i++)
                rng.NextDouble();
            // Keep the original glyph seed after moving the glow to the renderer.
            for (int i=0; i<flowers.Count*2; i++) rng.NextDouble();

            using (writer = new BinaryWriter(File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sakura.bin"))))
            {
                writer.Write(0x534B5203);
                WriteTerrain(1);
                WriteTerrain(2);
                for (int i = 33; i <= 126; i++)
                {
                    writer.Write(font[i].Length);
                    foreach (Dot dot in font[i])
                    {
                        writer.Write(dot.x);
                        writer.Write(dot.y);
                        writer.Write(dot.a);
                    }
                }

                long pos = writer.BaseStream.Position;
                writer.Write(0);
                Tree();
                writer.BaseStream.Position = pos;
                writer.Write(total);
                Console.WriteLine(total + " glyphs");
            }
        }
    }
}
