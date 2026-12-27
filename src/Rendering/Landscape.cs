using System;
using System.IO;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class Landscape
    {
        public readonly int Width, Height, Scale, Density;
        internal readonly int Columns;
        public readonly double Stretch;
        const int TreeX = 1788;
        readonly string file;
        readonly long terrainOffset;
        readonly Wood[] wood;
        struct Wood
        {
            public int Origin, Ink, Slot;
        }
        internal readonly short[] Ridges;
        internal Pixel[] Character(int ch, int angle = 8)
        {
            return atlas[ch * 16 + angle];
        }

        internal const string Credit = "@devgugga";
        internal struct Dot
        {
            public float X, Y, Alpha;
        }
        internal readonly Dot[][] Letters = new Dot[128][];
        internal readonly Stamp[] Flowers;
        public readonly Blossom[] Anchors;
        internal struct Pixel
        {
            public int Offset;
            public short Alpha, Keep;
        }

        internal struct Stamp
        {
            public int Ink, Slot;
            public Pixel[] Dots;
        }

        readonly Pixel[][] atlas = new Pixel[128 * 16][];
        public Landscape(string file, bool eco, double stretch = 1)
        {
            if (!(stretch >= 1 && stretch <= World.Width)) throw new ArgumentOutOfRangeException("stretch");
            Stretch = stretch;
            this.file = Path.GetFullPath(file);
            Scale = eco ? 2 : 1;
            // World coordinates are shared. Only the render grid gains columns.
            Density = stretch >= 1.65 ? 2 : 1;
            Columns = World.Width * Density;
            Width = Columns / Scale;
            Ridges = new short[Columns * 4];
            Height = World.Height / Scale;
            using (var reader = new BinaryReader(File.OpenRead(file)))
            {
                if (reader.ReadInt32() != 0x534B5203)
                    throw new InvalidDataException("Unsupported landscape version.");
                const long singleBytes = World.Width * (4 * sizeof(short) + World.Ground * sizeof(int));
                if (Density == 2) reader.BaseStream.Seek(singleBytes, SeekOrigin.Current);
                for (int i = 0; i < Ridges.Length; i++)
                    Ridges[i] = reader.ReadInt16();
                terrainOffset = reader.BaseStream.Position;
                reader.BaseStream.Seek(sizeof(int) + 3 * singleBytes, SeekOrigin.Begin);
                var tile = new double[25 * 25];
                for (int c = 33; c <= 126; c++)
                    BuildType(reader, c, tile);
                int count = reader.ReadInt32();
                if (count < 1 || count > 100000)
                    throw new InvalidDataException("Invalid tree size.");
                int flowerCount = CountFlowers(reader.BaseStream, count);
                Anchors = new Blossom[flowerCount];
                Flowers = new Stamp[flowerCount];
                wood = new Wood[count - flowerCount];
                int next = 0, branch = 0;
                for (int index = 0; index < count; index++)
                {
                    float x = reader.ReadSingle(), y = reader.ReadSingle();
                    int ch = reader.ReadByte();
                    double angle = reader.ReadSingle();
                    float size = reader.ReadSingle();
                    int ink = reader.ReadInt32();
                    float gain = reader.ReadSingle();
                    bool flower = reader.ReadBoolean();
                    if (ch < 33 || ch > 126 || !(x > 32 && x < World.Width - 32 && y > 24 && y < World.Ground))
                        throw new InvalidDataException("Invalid glyph.");
                    // Keep the tree in proportion when the entire valley fills a
                    // wider row. Wood and interactive blossoms share this space.
                    x = (float)(TreeX + (x - TreeX) / Stretch);
                    int slot = ch * 16 + Math.Max(0, Math.Min(15, (int)Math.Round(angle * 8 + 7.5)));
                    var stamp = new Stamp
                    {
                        Ink = Rgb.Color(ink, gain * (flower ? 1.23f * size : 1.29f)),
                        Slot = slot,
                        Dots = atlas[slot]
                    };
                    if (flower)
                    {
                        Flowers[next] = stamp;
                        Anchors[next++] = new Blossom(x, y);
                    }
                    else
                    {
                        int origin = (int)(x * Density / Scale + .5) + (int)(y / Scale + .5) * Width;
                        wood[branch++] = new Wood { Origin = origin, Slot = slot, Ink = stamp.Ink };
                    }
                }
            }
        }

        // Optical depth on the coarse light grid. Use the projected branches
        // so that the openings follow the crown on a wide display as well.
        internal void Occlusion(byte[] map, int pitch, int step, int leaves)
        {
            foreach (var b in wood)
            {
                int x = b.Origin % Width * Scale / Density / step;
                int y = b.Origin / Width * Scale / step;
                if (y < map.Length / pitch) map[y * pitch + x] = 195;
            }
            foreach (var a in Anchors)
            {
                int k = (int)(a.Y / step) * pitch + (int)(a.X / step);
                if (k < map.Length) map[k] = (byte)Math.Min(224, map[k] + leaves);
            }
        }

        static void ReadFully(Stream stream, byte[] bytes, int size)
        {
            for (int used = 0; used < size;)
            {
                int n = stream.Read(bytes, used, size - used);
                if (n == 0) throw new EndOfStreamException();
                used += n;
            }
        }

        // Version 2 ends each record with the flower flag. A small sequential
        // scan lets us allocate each array once, without large temporary lists.
        static int CountFlowers(Stream stream, int count)
        {
            const int stride = 26, batch = 256;
            long start = stream.Position;
            byte[] bytes = new byte[stride * batch];
            int flowers = 0;
            for (int i = 0; i < count; i += batch)
            {
                int size = Math.Min(batch, count - i) * stride;
                ReadFully(stream, bytes, size);
                for (int k = stride - 1; k < size; k += stride)
                    if (bytes[k] != 0) flowers++;
            }
            stream.Position = start;
            return flowers;
        }

        // Stream the static terrain once per renderer. A band owns the pixels
        // inside its rows, including any glyphs crossing from a neighboring band.
        internal void ReadTerrain(int[] band, Action<int, int> consume)
        {
            int rows = band.Length / Width;
            int height = World.Ground / Scale;
            byte[] bytes = new byte[Columns * Scale * 4];
            int[] pair = Scale == 2 ? new int[Columns * 2] : null;
            var shore = Stretch == Density ? null : new int[Width];
            using (var stream = File.OpenRead(file))
            {
                stream.Position = terrainOffset;
                for (int first = 0; first < height; first += rows)
                {
                    int count = Math.Min(rows, height - first);
                    for (int y = 0; y < count; y++)
                    {
                        ReadFully(stream, bytes, bytes.Length);
                        if (Scale == 1)
                            Buffer.BlockCopy(bytes, 0, band, y * Width * 4, bytes.Length);
                        else
                        {
                            Buffer.BlockCopy(bytes, 0, pair, 0, bytes.Length);
                            for (int x = 0; x < Columns; x += 2)
                                band[y * Width + x / 2] = Half(Half(pair[x], pair[x + 1]),
                                    Half(pair[Columns + x], pair[Columns + x + 1]));
                        }
                        // The island is the only baked land below the shoreline.
                        // Resample it before adding branches so the reflection
                        // and the CPU and GPU water masks agree with the roots.
                        if (shore != null && (first+y)*Scale > World.Shore)
                        {
                            Array.Copy(band, y*Width, shore, 0, Width);
                            int center = TreeX * Density / Scale;
                            for (int x=0; x<Width; x++)
                            {
                                double source = center + (x-center)*Stretch/Density;
                                int ix = (int)Math.Floor(source);
                                int sample = 0;
                                if (ix >= 0 && ix+1 < Width)
                                    sample = Half(shore[ix], shore[ix+1]);
                                band[y*Width+x] = sample;
                            }
                        }
                    }

                    // The terrain's spare byte stores the response to distant lightning.
                    // Keep open water at zero so the shoreline mask stays untouched.
                    Exposure(band, first, count);
                    int limit = count * Width;
                    foreach (var glyph in wood)
                    {
                        int origin = glyph.Origin - first * Width;
                        if (origin < -13 * Width || origin >= limit + 13 * Width) continue;
                        foreach (var p in atlas[glyph.Slot])
                        {
                            int dest = origin + p.Offset;
                            if ((uint)dest < (uint)limit)
                            {
                                int color = Rgb.Add(band[dest], Rgb.Mul(glyph.Ink, p.Alpha));
                                int reflectance = (int)((uint)band[dest] >> 24);
                                // The bolt is left of the tree. Catch the leading edge of each stroke.
                                int localX = p.Offset - (int)Math.Round((double)p.Offset / Width) * Width;
                                int bark = localX < 0 ? 228 : 118;
                                reflectance += ((bark - reflectance) * p.Alpha) >> 8;
                                band[dest] = color | (reflectance << 24);
                            }
                        }
                    }
                    if (consume != null) consume(first, count);
                }
            }
        }

        void Exposure(int[] band, int first, int rows)
        {
            for (int y = 0; y < rows; y++)
            {
                int height = (first + y) * Scale;
                int cloud = 116 - Math.Abs(height - 270) / 9;
                for (int x = 0, i = y * Width; x < Width; x++, i++)
                {
                    int green = (band[i] >> 8) & 255;
                    int response = 0;
                    if (height >= World.Shore)
                    {
                        if (band[i] != 0) response = Math.Min(160, green * 2);
                    }
                    else
                    {
                        // Start at the nearest range so hidden ridges cast no light.
                        int col = x * Scale, layer = 3;
                        while (layer >= 0 && height < Ridges[layer * Columns + col]) layer--;
                        if (layer < 0) response = cloud;
                        else
                        {
                            int depth = height - Ridges[layer * Columns + col];
                            int rim = Math.Max(0, 50 - depth * 2) + Math.Max(0, 38 - depth / 2);
                            response = Math.Min(210, (3 - layer) * 7 + rim + green);
                        }
                    }
                    band[i] |= response << 24;
                }
            }
        }

        static int Half(int a, int b)
        {
            return (a & b) + (((a ^ b) & 0xfefefe) >> 1);
        }

        // Precompute rotated glyph shapes. Each point contains only an offset and coverage.
        void BuildType(BinaryReader input, int c, double[] tile)
        {
            int n = input.ReadInt32();
            if (n < 0 || n > 320)
                throw new InvalidDataException();
            float[] x = new float[n], y = new float[n], a = new float[n];
            for (int j = 0; j < n; j++)
            {
                x[j] = input.ReadSingle();
                y[j] = input.ReadSingle();
                a[j] = input.ReadSingle();
            }

            if (Credit.IndexOf((char)c) >= 0)
            {
                Letters[c] = new Dot[n];
                for (int j=0; j<n; j++)
                    Letters[c][j] = new Dot { X=x[j], Y=y[j], Alpha=a[j] };
            }

            for (int k = 0; k < 16; k++)
            {
                double cs = 1.07 / Scale * Math.Cos((k - 7.5) / 8), sn = 1.07 / Scale * Math.Sin((k - 7.5) / 8);
                Array.Clear(tile, 0, tile.Length);
                for (int j = 0; j < n; j++)
                {
                    double u = 12 + (cs * x[j] - sn * y[j]) * Density / Stretch, v = 12 + sn * x[j] + cs * y[j];
                    int i = (int)v * 25 + (int)u;
                    double dx = u - (int)u, dy = v - (int)v;
                    tile[i] += a[j] * (1 - dx) * (1 - dy);
                    tile[i + 1] += a[j] * dx * (1 - dy);
                    tile[i + 25] += a[j] * (1 - dx) * dy;
                    tile[i + 26] += a[j] * dx * dy;
                }

                if (Scale == 2 || Stretch != Density)
                {
                    double gain = (Scale == 2 ? .36 : 1) * Density / Stretch;
                    for (int j = 0; j < tile.Length; j++)
                        tile[j] *= gain;
                }

                int count = 0;
                foreach (double alpha in tile)
                    if (alpha > .055)
                        count++;
                Pixel[] p = atlas[c * 16 + k] = new Pixel[count];
                int f = 0;
                for (int j = 0; j < tile.Length; j++)
                    if (tile[j] > .055)
                    {
                        p[f].Alpha = (short)(Math.Min(1, tile[j]) * 256);
                        p[f].Keep = (short)(256 - p[f].Alpha * 2 / 5);
                        p[f++].Offset = (j / 25 - 12) * Width + j % 25 - 12;
                    }
            }
        }
    }
}
