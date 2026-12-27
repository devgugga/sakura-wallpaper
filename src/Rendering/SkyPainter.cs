using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    // The distant light field is cached. Only particles, petals and water need a
    // new frame at display cadence. Celestial paths are staged for this valley.
    internal sealed class SkyPainter
    {
        const int Step = 8, Columns = World.Width / Step + 1, Rows = World.Shore / Step + 2;
        readonly Landscape art;
        readonly int[] field = new int[Columns * Rows];
        readonly double[] vapor = new double[Rows * Columns];
        readonly int[] blendRow = new int[Columns];
        readonly int scale, width;
        public int LightX, WaterColor, Glint;
        public double Night, Strength;
        // Compensate the sky disks for the final horizontal expansion.
        readonly double Stretch;
        int top, middle, bottom, light, haze;
        double sunY, sunX, warm, day, morning, moon;
        const int MoonX = 771, MoonY = 335;
        const string Alphabet = ".:-~+i=x*%#@8Aa/{}01&";
        public bool OnMoon(int x,int y){
            double dx = (x - MoonX) * Stretch;
            return dx * dx + (y-MoonY)*(y-MoonY)<144*144;
        }

        public SkyPainter(Landscape art)
        {
            this.art = art;
            Stretch = art.Stretch;
            scale = art.Scale;
            width = art.Width;
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < Columns; i++)
                {
                    double u = i / 33.0, v = (j + i * .092) / 5.0;
                    double n = Noise(u, v) + .48 * Noise(2.1 * u, 2.9 * v) + .24 * Noise(5.7 * u, 5.1 * v);
                    vapor[j * Columns + i] = Smooth(.03, .62, n) * Smooth(2, 26, j);
                }
        }

        static double Smooth(double start, double end, double value)
        {
            double f = Math.Max(0, Math.Min(1, (value - start) / (end - start)));
            return f * f * (3 - 2 * f);
        }

        static double Hash(int i)
        {
            uint n = unchecked((uint)i * 747796405u + 2891336453u);
            n = unchecked(((n >> ((int)(n >> 28) + 4)) ^ n) * 277803737u);
            return ((n >> 22) ^ n) / 4294967296.0;
        }

        static double Noise(double x, double y)
        {
            int i = (int)x + 619 * (int)y;
            double u = Smooth(0, 1, x - (int)x), v = Smooth(0, 1, y - (int)y);
            return (1 - v) * (Hash(i) * (1 - u) + Hash(i + 1) * u) + v * (Hash(i + 619) * (1 - u) + Hash(i + 620) * u) - .5;
        }

        static int Mix(int a, int b, double f)
        {
            return Lerp(a, b, Math.Min(256, Math.Max(0, (int)(256 * f))));
        }

        static int Lerp(int a, int b, int f)
        {
            int rb = unchecked((a & 0xff00ff) * (256 - f) + (b & 0xff00ff) * f);
            return (rb >> 8 & 0xff00ff) | (((a & 0xff00) * (256 - f) + (b & 0xff00) * f) >> 8 & 0xff00);
        }

        void Palette(Ephemeris sky)
        {
            double h = sky.Altitude + .833;
            Night = 1 - Smooth(-11, -1, h);
            day = Smooth(3, 27, h);
            warm = Smooth(-10, 1, h) * (1 - Smooth(3, 23, h));
            morning = 1 - Smooth(-22, 22, sky.HourAngle);
            moon = sky.Illuminated;
            // Keep both crossings framed by the two ridges.
            sunX = 832 + Math.Sin(sky.HourAngle * Math.PI / 180) * 111;
            sunY = 178 + 695 * Math.Exp(-Math.Max(-5, h) * .061);
            top = Mix(0x020617, Mix(Mix(0x301d55, 0x193267, morning), 0x104474, day), 1 - Night);
            middle = Mix(0x10223e, Mix(Mix(0xc44170, 0xb87597, morning), 0x348da9, day), 1 - Night);
            bottom = Mix(0x16374d, Mix(Mix(0xff7233, 0xffc573, morning), 0xa8e4ce, day), Smooth(-12, -1, h));
            light = Mix(Mix(0xff6821, 0xffaf50, morning), 0xfff6c7, day);
            haze = Mix(Mix(0xf36753, 0xffaf8b, morning), 0x99e8ef, day);
            LightX = (int)(sunX * (1 - Night) + MoonX * Night);
            WaterColor = Mix(0x020813, Mix(0x190d25, 0x08263a, day), 1 - Night);
            Glint = Mix(Mix(0xff8540, 0xffcd7c, morning), 0x81c7e6, Math.Max(Night, day));
            Strength = Night * (.15 + .85 * moon) + (1 - Night) * (1 + .42 * warm);
        }

        void Atmosphere()
        {
            for (int j = 0; j < Rows; j++)
            {
                int y = j * Step;
                int baseColor = Mix(top, middle, Smooth(-70, 502, y));
                baseColor = Mix(baseColor, bottom, Smooth(310, 748, y));
                for (int i = 0; i < Columns; i++)
                {
                    int x = i * Step, k = j * Columns + i;
                    double dx = (x - sunX) * Stretch, dy = y - sunY;
                    double distance = dx * dx + dy * dy;
                    double mx = (x - MoonX) * Stretch, my = y - MoonY;
                    double lunar = mx * mx + my * my;
                    double glow = Night * (.12 + .88 * moon) * (.53 * Math.Exp(-lunar / 236000) + .7 * Math.Exp(-lunar / 45300));
                    int col = Rgb.Add(baseColor, Rgb.Color(0x4087ad, glow));
                    double a = Math.Atan2(dx, dy);
                    double shaft = .82 + .052 * Math.Sin(a * 21 + .18) + .031 * Math.Cos(a * 46 + 2.4) + .048 * Math.Sin(a * 13);
                    double halo = (1 - Night) * (.43 * Math.Exp(-distance / 220000) + .57 * Math.Exp(-distance / 29000));
                    col = Rgb.Add(col, Rgb.Color(light, halo * shaft * (1.03 - .34 * day)));
                    col = Rgb.Add(col, Rgb.Color(0xffad50, warm * .40 * Math.Exp(-distance / 150000)));
                    double clouds = vapor[k];
                    col = Mix(col, Mix(0x433765, 0xffdbad, Math.Max(day, Smooth(0, 613, y))), clouds * (1 - Night) * .46);
                    double vignette = (.42 + .58 * Smooth(-60, 650, x)) * (1 - .60 * Smooth(1000, 2530, x));
                    field[k] = Rgb.Color(col, vignette * (.91 + .09 * Smooth(0, 310, y)));
                }
            }
        }

        // Blend a coarse continuous sky at native resolution. The terrain is a
        // second pass so a rising disk slips behind the actual jagged ridgeline.
        int firstRow, endRow;
        public void Begin(Ephemeris sky)
        {
            Palette(sky);
            Atmosphere();
        }

        // All coordinates stay in world space until indexing the current band.
        // On Direct3D the static layer is added by the background shader.
        public void Paint(int[] target, Ephemeris sky, int first, int count, int[] original)
        {
            firstRow = first;
            endRow = first + count;
            int horizon = (World.Shore + scale - 1) / scale;
            if (endRow > horizon)
            {
                int start = Math.Max(first, horizon);
                int length = (endRow - start) * width;
                if (original == null)
                    Array.Clear(target, (start - first) * width, length);
                else
                    Array.Copy(original, start * width, target, (start - first) * width, length);
            }
            if (first >= horizon) return;
            int span = Step / scale;
            for (int y = first * scale; y < Math.Min(endRow, horizon) * scale; y += scale)
            {
                int line = (y / scale - first) * width, k = y / Step * Columns;
                int f = (y % Step) * 256 / Step;
                for (int c = 0; c < Columns; c++)
                    blendRow[c] = Lerp(field[k + c], field[k + c + Columns], f);
                for (int c = 0; c < Columns - 1; c++)
                {
                    int left = blendRow[c], right = blendRow[c + 1];
                    for (int a = 0; a < span; a++)
                        target[line++] = Lerp(left, right, a * (256 / span));
                }
            }

            Dust(target);
            if (Night > .001)
                Disk(target, sky, true);
            if (Night < .999)
                Disk(target, sky, false);
            Terrain(target, original);
        }

        void Mark(int[] data, int x, int y, int ch, int ink, double amount)
        {
            if (x < 24 || x >= World.Width - 24 || y < 24 || y > World.Shore - 24 || amount < .02)
                return;
            int row = y / scale;
            if (row + 12 < firstRow || row - 12 >= endRow) return;
            int center = (row - firstRow) * width + x / scale;
            int color = Rgb.Color(ink, amount);
            foreach (var dot in art.Character(ch))
            {
                int k = center + dot.Offset;
                if ((uint)k >= (uint)data.Length) continue;
                data[k] = Rgb.Add(data[k], Rgb.Mul(color, dot.Alpha));
            }
        }

        void Dust(int[] target)
        {
            if (Night > 0)
            {
                for (int n = 1; n < 3500; n++)
                {
                    int x = (int)(World.Width * Hash(n * 21)), y = (int)(850 * Hash(n * 13 + 1));
                    if (y / scale + 12 < firstRow || y / scale - 12 >= endRow) continue;
                    double s = Hash(n * 15 + 3), b = Night * (.13 + .73 * s * s) * Smooth(0, 530, x);
                    int k = (y / scale - firstRow) * width + x / scale;
                    int ink = n % 8 == 0 ? 0xffcebe : 0xc0eaff;
                    if ((uint)k < (uint)target.Length)
                        target[k] = Rgb.Add(target[k], Rgb.Color(ink, b));
                    if (s > .87)
                        Mark(target, x, y, '+', ink, b * .67);
                }
            }

            if (Night < 1)
            {
                int start = Math.Max(3, (firstRow - 12) * scale / Step);
                int end = Math.Min(Rows - 2, (endRow + 12) * scale / Step + 1);
                for (int j = start; j < end; j++)
                    for (int i = 3; i < Columns - 3; i++)
                    {
                        int k = j * Columns + i;
                        double a = (1 - Night) * vapor[k] * (.1 + .47 * Hash(k));
                        Mark(target, i * Step, j * Step, Alphabet[(k * 47 + i) % Alphabet.Length], 0xffeaba, a);
                    }
            }
        }

        void Disk(int[] target, Ephemeris sky, bool lunar)
        {
            double r = lunar ? 141 : 131 - 34 * day;
            double cx = lunar ? MoonX : sunX, cy = lunar ? MoonY : sunY;
            if (cy + 160 < firstRow * scale || cy - 160 > endRow * scale) return;
            double visible = lunar ? Night : 1 - Night;
            int edge = (int)Math.Ceiling(r + 2);
            int side = sky.Waxing != sky.Southern ? 1 : -1;
            double tilt = side * 2 * Math.Sqrt(moon * (1 - moon)), front = 2 * moon - 1;
            for (int j = -edge; j <= edge; j += scale)
            {
                int y = (int)cy + j;
                if (y < firstRow * scale || y >= endRow * scale || y >= World.Shore)
                    continue;
                for (int i = -edge; i <= edge; i += scale)
                {
                    double dx = i * Stretch;
                    double distance = Math.Sqrt(dx * dx + j * j);
                    if (distance > r + 1)
                        continue;
                    double x = dx / r, v = j / r, z = Math.Sqrt(Math.Max(0, 1 - x * x - v * v));
                    double lit = lunar ? Smooth(-.026, .026, tilt * (.966 * x - .259 * v) + front * z) : 1;
                    int color;
                    if (lunar)
                    {
                        double maria = .44 + .33 * Noise(7 + 4 * x, 6 + 4 * v) + .26 * Noise(12 + 11 * x, 14 + 11 * v) + .23 * Smooth(.7, 1, distance / r);
                        color = Mix(0x101f36, Mix(0x28577c, 0xace6ff, maria), lit);
                    }
                    else
                        color = Mix(Mix(0xff7c22, 0xffe082, Smooth(1, -1, v)), 0xfff1ae, day);
                    color = Mix(color, lunar ? 0xd5ffff : 0xfffee5, lit * Smooth(r - 3, r, distance));
                    int k = (y / scale - firstRow) * width + ((int)cx + i) / scale;
                    target[k] = Mix(target[k], color, visible * Smooth(r + 1, r - 1, distance));
                }
            }

            for (int j = -136; j <= 136; j += 8)
                for (int i = -138; i <= 138; i += 6)
                {
                    double x = i * Stretch / r, v = j / r;
                    if (x * x + v * v > .955)
                        continue;
                    double z = Math.Sqrt(1 - x * x - v * v);
                    double lit = lunar ? Smooth(-.025, .025, tilt * (.966 * x - .259 * v) + front * z) : 1;
                    int id = (j + 140) * 317 + i + 152;
                    Mark(target, (int)cx + i, (int)cy + j, Alphabet[(int)(Hash(id * 1753) * Alphabet.Length)], lunar ? 0xcbfaff : 0xfff6e8, visible * (lit * .74 + .04) * (.5 + .62 * Hash(id)));
                }
        }

        void Terrain(int[] target, int[] original)
        {
            int stop = Math.Min(World.Shore, endRow * scale);
            for (int x = 0; x < World.Width; x += scale)
            {
                int crest = World.Shore;
                for (int layer = 0; layer < 4; layer++)
                    crest = Math.Min(crest, art.Ridges[layer * World.Width + x]);
                int start = Math.Max(firstRow, (crest + scale - 1) / scale);
                if (original != null)
                {
                    for (int row = firstRow; row < Math.Min(start, endRow); row++)
                    {
                        int c = original[row * width + x / scale];
                        int dest = (row - firstRow) * width + x / scale;
                        if (c != 0) target[dest] = Rgb.Add(target[dest], c);
                    }
                }
                if (start * scale >= stop) continue;
                int k = (start - firstRow) * width + x / scale;
                if (Night == 1)
                {
                    for (int y = start * scale; y < stop; y += scale, k += width)
                        target[k] = original == null ? 0 : original[k + firstRow * width];
                    continue;
                }
                double valley = Math.Exp(-Math.Pow((x - sunX) / 643, 2));
                for (int y = start * scale; y < stop; y += scale, k += width)
                {
                    int layer = 3;
                    while (layer > 0 && y < art.Ridges[layer * World.Width + x])
                        layer--;
                    double depth = 1 - layer * .28;
                    double hazeGain = (1 - Night) * depth * (.19 + .56 * valley) * (.75 + .25 * Smooth(360, 850, y));
                    int tint = Rgb.Color(haze, hazeGain);
                    target[k] = original == null ? tint : Rgb.Add(original[k + firstRow * width], tint);
                }
            }
        }
    }
}
