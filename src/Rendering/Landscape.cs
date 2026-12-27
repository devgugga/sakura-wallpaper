using System;
using System.IO;
using System.Collections.Generic;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class Landscape
    {
        public readonly int Width, Height, Scale;
        internal readonly int[] Background;
        internal readonly short[] Ridges = new short[World.Width * 4];
        internal Pixel[] Character(int ch)
        {
            return atlas[ch * 16 + 8];
        }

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
        public Landscape(string file, bool eco)
        {
            Scale = eco ? 2 : 1;
            Width = World.Width / Scale;
            Height = World.Height / Scale;
            Background = new int[Width * (World.Ground / Scale)];
            using (var reader = new BinaryReader(File.OpenRead(file)))
            {
                if (reader.ReadInt32() != 0x534B5202)
                    throw new InvalidDataException("Unsupported landscape version.");
                for (int i = 0; i < Ridges.Length; i++)
                    Ridges[i] = reader.ReadInt16();
                LoadSky(reader);
                for (int c = 33; c <= 126; c++)
                    BuildType(reader, c);
                int count = reader.ReadInt32();
                if (count < 1 || count > 100000)
                    throw new InvalidDataException("Invalid tree size.");
                var anchors = new List<Blossom>();
                var flowers = new List<Stamp>();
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
                    int slot = ch * 16 + Math.Max(0, Math.Min(15, (int)Math.Round(angle * 8 + 7.5)));
                    var stamp = new Stamp
                    {
                        Ink = Rgb.Color(ink, gain * (flower ? 1.23f * size : 1.29f)),
                        Slot = slot,
                        Dots = atlas[slot]
                    };
                    if (flower)
                    {
                        flowers.Add(stamp);
                        anchors.Add(new Blossom(x, y));
                    }
                    else
                    {
                        // The trunk and branches are rigid. Composite once, never per frame.
                        int origin = (int)(x / Scale + .5) + (int)(y / Scale + .5) * Width;
                        foreach (Pixel p in stamp.Dots)
                        {
                            int dest = origin + p.Offset;
                            if ((uint)dest < (uint)Background.Length)
                                Background[dest] = Rgb.Add(Background[dest], Rgb.Mul(stamp.Ink, p.Alpha));
                        }
                    }
                }

                Anchors = anchors.ToArray();
                Flowers = flowers.ToArray();
            }
        }

        void LoadSky(BinaryReader reader)
        {
            if (Scale == 2)
            {
                int[] pair = new int[5120];
                byte[] buffer = new byte[20480];
                for (int y = 0; y < World.Ground / Scale; y++)
                {
                    int used = 0;
                    while (used < buffer.Length)
                    {
                        int n = reader.Read(buffer, used, buffer.Length - used);
                        if (n == 0)
                            throw new EndOfStreamException();
                        used += n;
                    }

                    Buffer.BlockCopy(buffer, 0, pair, 0, buffer.Length);
                    for (int x = 0; x < 2560; x += 2)
                        Background[y * Width + x / 2] = Half(Half(pair[x], pair[x + 1]), Half(pair[2560 + x], pair[2561 + x]));
                }
            }
            else
            {
                byte[] chunk = new byte[32768];
                for (int pos = 0; pos < Background.Length * 4;)
                {
                    int n = reader.Read(chunk, 0, Math.Min(chunk.Length, Background.Length * 4 - pos));
                    if (n <= 0)
                        throw new EndOfStreamException();
                    Buffer.BlockCopy(chunk, 0, Background, pos, n);
                    pos += n;
                }
            }
        }

        static int Half(int a, int b)
        {
            return (a & b) + (((a ^ b) & 0xfefefe) >> 1);
        }

        // Precompute rotated glyph shapes. Each point contains only an offset and coverage.
        void BuildType(BinaryReader input, int c)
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

            var tile = new double[25 * 25];
            for (int k = 0; k < 16; k++)
            {
                double cs = 1.07 / Scale * Math.Cos((k - 7.5) / 8), sn = 1.07 / Scale * Math.Sin((k - 7.5) / 8);
                Array.Clear(tile, 0, tile.Length);
                for (int j = 0; j < n; j++)
                {
                    double u = 12 + cs * x[j] - sn * y[j], v = 12 + sn * x[j] + cs * y[j];
                    int i = (int)v * 25 + (int)u;
                    double dx = u - (int)u, dy = v - (int)v;
                    tile[i] += a[j] * (1 - dx) * (1 - dy);
                    tile[i + 1] += a[j] * dx * (1 - dy);
                    tile[i + 25] += a[j] * (1 - dx) * dy;
                    tile[i + 26] += a[j] * dx * dy;
                }

                if (Scale == 2)
                {
                    for (int j = 0; j < tile.Length; j++)
                        tile[j] *= .36;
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
