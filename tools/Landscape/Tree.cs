using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Text.RegularExpressions;

namespace Sakura.Landscape
{
    sealed partial class LandscapeBuilder
    {
        // The embedded source doubles as our palette. Keep the tree section stable
        // when changing unrelated features so existing branches retain their text.
        LandscapeBuilder()
        {
            using (var data = typeof(LandscapeBuilder).Assembly.GetManifestResourceStream("Tree.cs"))
            using (var reader = new StreamReader(data))
            {
                string text = reader.ReadToEnd();
                int start = text.IndexOf("struct " + "Branch", StringComparison.Ordinal);
                int end = text.IndexOf("struct " + "Dot", StringComparison.Ordinal);
                source = Regex.Replace(text.Substring(start, end - start), @"\s+", "");
            }

            BuildFont();
            Grow();
        }

        readonly string source;
        int bounds = Scene;
        void GrowTrunk()
        {
            ClearCanvas();
            foreach (Branch b in branches)
                Bark(b);
            RevealTrunk();
        }

        void Bloom()
        {
            petalLayer = true;
            for (int i = 0; i < flowers.Count; i++)
                OpenBud(flowers[i], i + 1);
            petalLayer = false;
        }

        void ClearCanvas()
        {
            Array.Clear(shape, 0, shape.Length);
        }

        void RevealTrunk()
        {
            for (int y = 0; y < Scene; y += 8)
            {
                double height = Sat((shore - y) / 815);
                double arrival = height * 2.79 - .12;
                if (t >= arrival - .5)
                    DrawBark(y, height, arrival);
            }
        }

        void Twig(Vec p, double a, double length, double radius, int level)
        {
            Vec q = p + new Vec(C(a) * length, S(a) * length, R(-.55, .55) * length);
            if (q.x < 110 || q.x > 967)
                q.x = L(p.x, q.x, .55);
            if (q.y < (q.x > 572 ? 411 : 555))
                q.y = L(p.y, q.y, .55);
            Split(p, q, radius, radius * .62, 3, 3);
            if (level <= 1)
            {
                Cluster(q, R(28, 54), level == 0 ? 19 : 12);
                if (level == 0)
                    return;
            }

            Fork(q, a, length, radius, level, p);
        }

        void OpenBud(Flower flower, int id)
        {
            double seed = Hash(121 + id);
            double age = t - flower.birth;
            if (age < -1.46 || seed < .21)
                return;
            Vec p = Wind(flower.p);
            OpenFlower(flower, id, age, seed, p);
        }

        const double Pi = Math.PI, Tau = Math.PI * 2;
        static double S(double x)
        {
            return Math.Sin(x);
        }

        static double C(double x)
        {
            return Math.Cos(x);
        }

        static double L(double a, double b, double f)
        {
            return a + f * (b - a);
        }

        static double Sat(double f)
        {
            return f < 0 ? 0 : f > 1 ? 1 : f;
        }

        static double Ease(double a, double b, double x)
        {
            x = Sat((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        static double Sq(double x)
        {
            return x * x;
        }

        static double Hash(int n)
        {
            uint x = unchecked((uint)n * 747796405u + 2891336453u);
            x = unchecked(((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u);
            return ((x >> 22) ^ x) / 4294967296.0;
        }

        Random rng = new Random(12532);
        double R()
        {
            return rng.NextDouble();
        }

        double R(double a, double b)
        {
            return L(a, b, R());
        }

        struct Vec
        {
            public double x, y, z;
            public Vec(double a, double b, double c)
            {
                x = a;
                y = b;
                z = c;
            }

            public static Vec operator +(Vec a, Vec b)
            {
                return new Vec(a.x + b.x, a.y + b.y, a.z + b.z);
            }

            public static Vec operator -(Vec a, Vec b)
            {
                return new Vec(a.x - b.x, a.y - b.y, a.z - b.z);
            }

            public static Vec operator *(Vec a, double s)
            {
                return new Vec(a.x * s, a.y * s, a.z * s);
            }

            public double Len()
            {
                return Math.Sqrt(x * x + y * y + z * z);
            }
        }

        static int RGB(double r, double g, double b)
        {
            return (Math.Min(255, Math.Max(0, (int)r)) << 16) | (Math.Min(255, Math.Max(0, (int)g)) << 8) | Math.Min(255, Math.Max(0, (int)b));
        }

        static int Mix(int a, int b, double f)
        {
            int m = (int)(256 * Sat(f)), n = 256 - m;
            return (int)((((uint)(a & 0xff00ff) * n + (uint)(b & 0xff00ff) * m) >> 8) & 0xff00ff) | ((((a & 0xff00) * n + (b & 0xff00) * m) >> 8) & 0xff00);
        }

        static int Mul(int p, double q)
        {
            return RGB((p >> 16) * q, ((p >> 8) & 255) * q, (p & 255) * q);
        }

        static int Add(int p, int c, double q)
        {
            return RGB((p >> 16) + (c >> 16) * q, ((p >> 8) & 255) + ((c >> 8) & 255) * q, (p & 255) + (c & 255) * q);
        }

        const int W = 1080, H = 1920;
        const int Scene = 1306;
        float[] depth = new float[W * H];
        double t, yaw, ca, sa, focus, targetX, targetY, gust, shore;
        void Camera()
        {
            double pull = Ease(0, 5, t);
            yaw = L(-.19, .09, Ease(0, 15, t));
            ca = C(yaw);
            sa = S(yaw);
            focus = L(1400, 1935, pull) - 59 * Ease(9, 16, t);
            targetX = L(558, 542, pull);
            targetY = L(942, 868, pull);
            gust = Ease(6.8, 8.7, t) * (1 - Ease(10, 13, t));
            shore = Project(new Vec(540, 1320, 0)).y;
        }

        // Return screen coordinates in x and y. Keep the perspective scale in z for sizing glyphs.
        Vec Project(Vec p)
        {
            double x = p.x - 540;
            double scale = 1800 / (focus - p.z * ca + x * sa);
            return new Vec(540 + (540 + x * ca + p.z * sa - targetX) * scale, 646 + (p.y - targetY) * scale, scale);
        }

        Vec Wind(Vec p)
        {
            // Squaring the height keeps the roots still while the tips catch the gust.
            double h = Sat((1180 - p.y) / 680);
            double a = t * 2.1 + p.x * .005 + p.z * .003 + p.y * .006;
            double bend = h * h * (2.7 * S(a) + gust * (17 + 6 * S(1.68 * a)));
            return new Vec(p.x + bend, p.y + .35 * bend + 1.84 * h * S(a * .7), p.z);
        }

        struct Branch
        {
            public Vec a, b;
            public double r, q, phase;
            public bool root;
        }

        struct Flower
        {
            public Vec p;
            public double size, birth, spin, light;
            public bool early;
            public int color;
        }

        List<Branch> branches = new List<Branch>();
        List<Flower> flowers = new List<Flower>();
        void Limb(params double[] data)
        {
            Vec from = new Vec(data[0], data[1], data[2]);
            double r = data[3], seed = R(1, 5);
            for (int k = 4; k < data.Length; k += 4)
            {
                Vec to = new Vec(data[k], data[k + 1], data[k + 2]);
                double q = data[k + 3];
                Split(from, to, r, q, seed, 4);
                from = to;
                r = q;
            }
        }

        void Split(Vec a, Vec b, double r, double q, double seed, int level)
        {
            double len = (a - b).Len();
            if (level <= 0 || len < 7)
            {
                branches.Add(new Branch { a = a, b = b, r = r, q = q, phase = seed, root = a.y > 1150 });
                return;
            }

            Vec mid = (a + b) * .5 + new Vec(R(-1, 1), R(-1, 1), R(-1, 1)) * (len * .070);
            double mr = (r + q) * R(.462, .555);
            Split(a, mid, r, mr, seed, level - 1);
            Split(mid, b, mr, q, seed, level - 1);
        }

        void Fork(Vec q, double a, double length, double radius, int level, Vec p)
        {
            double bend = R(-.52, .52);
            Twig(q, a + bend, length * R(.59, .86), radius * .68, level - 1);
            Twig(q, a + (R() > .5 ? 1 : -1) * R(.57, 1.32), length * R(.47, .83), radius * .58, level - 1);
            if (level > 1 && R() < .37)
                Twig((p + q) * .5, a - 1.2, length * .61, radius * .48, level - 1);
        }

        void Cluster(Vec p, double w, int n)
        {
            double birth = 2.93 + (1190 - p.y) * .0043 + Math.Abs(p.x - 510) * .0042 + R(-.57, .65);
            double light = R(.16, .69) + .14 * S(p.x / 86) + .1 * C(p.y / 75);
            for (int i = 0; i < n; i++)
            {
                double az = Tau * R(), r = w * Math.Sqrt(R()), y = R(-.79, .67);
                Vec v = i == 0 ? p : p + new Vec(r * C(az), w * y, r * S(az));
                double l = Sat(light - .55 * y + .10 * S(az) + R(-.24, .24));
                int col = l < .48 ? Mix(0x68112f, 0xed3966, l / .48) : Mix(0xed3966, 0xffc7c5, (l - .48) / .52);
                flowers.Add(new Flower { p = v, early = i == 0, size = R(2.6, 9.8), birth = birth + R(-.48, .47), spin = R(0, Tau), color = col, light = l });
            }
        }

        void Fans(double x, double y, double z, double a, double l, int n)
        {
            for (int i = 0; i < n; i++)
                Twig(new Vec(x, y, z), a + R(-.98, .98), l * R(.55, 1.12), R(2.2, 5.9), 3);
        }

        void Grow()
        {
            // Ramos principais desenhados pelo gesto da curva, em coordenadas de mundo.
            Limb(576, 1251, 0, 90, 563, 1193, 5, 63, 590, 1139, 0, 54, 579, 1080, 0, 53, 516, 1030, 7, 49, 457, 984, 12, 42, 435, 934, 10, 36, 466, 895, 8, 33, 559, 840, 5, 25, 624, 781, 2, 18, 656, 720, 18, 13, 632, 660, 28, 9, 661, 615, 28, 5, 703, 572, 22, 2, 736, 557, 13, .45);
            Limb(598, 1217, 23, 35, 608, 1140, 22, 22, 568, 1072, 33, 16, 495, 1039, 35, 12, 459, 983, 40, 15, 453, 923, 39, 8, 523, 874, 17, 2);
            Limb(483, 1001, 3, 33, 428, 970, 12, 28, 398, 910, 13, 26, 339, 888, 12, 20, 270, 895, 14, 16, 215, 853, 3, 10, 169, 846, 1, 5);
            Limb(336, 890, 0, 14, 342, 858, 3, 11, 304, 817, 7, 10, 238, 797, -3, 6, 194, 751, 1, 3);
            Limb(394, 920, -5, 16, 371, 862, -35, 13, 398, 798, -71, 9, 375, 735, -90, 5);
            Limb(493, 872, -8, 19, 494, 806, -9, 16, 456, 765, 6, 10, 449, 705, 17, 7, 400, 668, 9, 3);
            Limb(507, 1026, -10, 24, 570, 1010, -5, 21, 645, 937, -13, 19, 688, 925, -3, 15, 732, 886, 5, 11, 816, 868, 16, 8, 863, 821, 19, 3);
            Limb(637, 943, -14, 12, 660, 869, 0, 9, 723, 791, 25, 6, 782, 784, 35, 4);
            Limb(559, 843, 3, 19, 607, 836, 5, 15, 703, 719, -3, 13, 787, 718, 5, 8, 857, 674, -15, 3);
            Limb(637, 704, 15, 11, 704, 667, 12, 10, 758, 609, 12, 7, 831, 585, 0, 3);
            Limb(655, 724, 10, 11, 594, 678, -12, 8, 540, 672, -27, 6, 505, 637, -23, 4);
            Limb(570, 1006, -14, 15, 675, 1001, -25, 10, 763, 954, -32, 7, 832, 959, -21, 4);
            for (int i = 0; i < 22; i++)
            {
                double d = R(-1, 1);
                Limb(574, 1167 + R(0, 58), R(-26, 26), R(13, 37), 579 + d * 109, 1237 + R(-18, 10), R(-10, 39), R(9, 23), 584 + d * R(135, 244), 1258 + R(-8, 37), R(6, 28), R(2, 8), 569 + d * R(241, 299), 1299, R(-22, 30), 1);
            }

            Fans(169, 846, 3, -2.59, 56, 3);
            Fans(215, 853, 3, -1.16, 56, 2);
            Fans(270, 895, 14, 2.92, 66, 2);
            Fans(195, 753, 0, -2.75, 64, 3);
            Fans(303, 818, 6, -1.59, 74, 3);
            Fans(375, 735, -90, -1.98, 64, 3);
            Fans(455, 762, 7, -1.25, 68, 2);
            Fans(401, 668, 9, -2.39, 69, 3);
            Fans(505, 637, -23, -1.74, 70, 3);
            Fans(649, 627, 28, -1.84, 80, 3);
            Fans(758, 609, 12, -1.45, 74, 4);
            Fans(831, 585, 0, -.52, 46, 2);
            Fans(853, 678, -14, -.38, 72, 3);
            Fans(775, 722, 9, -.4, 61, 2);
            Fans(782, 784, 36, -1.12, 67, 3);
            Fans(862, 823, 19, -.35, 59, 3);
            Fans(832, 959, -21, -.21, 53, 2);
            Fans(718, 904, 5, -1.07, 41, 2);
            Limb(603, 838, 18, 9, 568, 772, 13, 6, 608, 742, 14, 4);
            Fans(608, 742, 14, -1.61, 69, 3);
            Limb(512, 1035, 12, 13, 488, 972, 14, 9, 504, 928, 9, 6, 566, 902, 21, 4);
            Fans(566, 902, 21, -.71, 46, 2);
            Fans(409, 901, 4, -2.75, 46, 1);
            Fans(506, 852, 8, -1.23, 50, 2);
            flowers.Sort((a, b) => a.p.z.CompareTo(b.p.z));
        }

        void Bark(Branch b)
        {
            Vec a = Project(Wind(b.a)), p = Project(Wind(b.b));
            double r = Math.Max(1.5, b.r * .85 * a.z), q = Math.Max(1.5, b.q * .85 * p.z);
            double w = Math.Max(r, q) + 1;
            int left = Math.Max(0, (int)(Math.Min(a.x, p.x) - w));
            int right = Math.Min(W - 1, (int)(Math.Max(a.x, p.x) + w));
            int top = Math.Max(0, (int)(Math.Min(a.y, p.y) - w));
            int bottom = Math.Min(H - 1, (int)(Math.Max(a.y, p.y) + w));
            if (left > right || top > bottom)
                return;
            double dx = p.x - a.x, dy = p.y - a.y, len2 = dx * dx + dy * dy + .001;
            double z0 = 1800 - 1800 / a.z;
            double dz = 1800 / a.z - 1800 / p.z;
            double bark = b.phase;
            for (int y = top; y <= bottom; y++)
                for (int x = left, i = y * W + x; x <= right; x++, i++)
                {
                    double u = Sat(((x - a.x) * dx + (y - a.y) * dy) / len2);
                    double radius = L(r, q, u);
                    double vx = x - a.x - u * dx, vy = y - a.y - u * dy;
                    double d2 = vx * vx + vy * vy;
                    if (d2 > Sq(radius + .6))
                        continue;
                    double normal = Math.Sqrt(Math.Max(0, radius * radius - d2));
                    double z = z0 + dz * u + normal / a.z + 1250;
                    if (z < depth[i])
                        continue;
                    double nx = vx / radius, ny = vy / radius;
                    double lit = Sat(-.87 * nx - .43 * ny + .065);
                    double grain = Hash(i) * .17;
                    double ridge = Sq(S(.19 * x + .04 * y + 5 * S(.015 * y) + 2 * nx));
                    double light = .02 + .64 * lit + .30 * ridge + grain;
                    if (b.root)
                        light *= .71;
                    if (normal < radius * .34)
                        light += .21;
                    int col = Mix(0x003c33, 0x48ffba, light);
                    if (radius < 3)
                        col = Mix(col, 0x5dffc1, .32);
                    shape[i] = col;
                    depth[i] = (float)z;
                }
        }

        void DrawBark(int y, double height, double arrival)
        {
            for (int x = 0; x < W; x += 6)
            {
                int id = y * W + x;
                double seed = Hash(id + 72);
                double span = Math.Abs(x - 544) / 540.0;
                double age = t - arrival - .31 * seed;
                age -= .76 * span * Ease(.1, .4, height);
                age += .13 * S(x * .031) * height;
                if (age < -.54)
                    continue;
                int ink = Sample(x, y, 6, 8);
                if (ink == 0)
                    continue;
                double drift = 1 - Ease(-.54, .02, age);
                double dx = x + 3 + drift * 102 * S(t * 2 + id);
                double dy = y + 4 + drift * (61 + 96 * seed);
                double a = (.79 + .57 * seed) * (1 - drift);
                a *= 1 - .71 * Ease(3.6, 7.24, t) * Ease(810, 435, y);
                double turn = .65 * C(y * .013 + 1.4) + .13 * S(x * .041);
                if (y < 715)
                    turn *= .55;
                char letter = Code(id);
                Stamp(letter, dx, dy, .985, turn, ink, a);
            }
        }

        void OpenFlower(Flower flower, int id, double age, double seed, Vec p)
        {
            double wind = S(t * 3 + flower.spin + p.x * .01);
            p.x += (.54 + 4.8 * gust) * wind;
            p.y += .65 * wind;
            Vec v = Project(p);
            int x = (int)v.x, y = (int)v.y;
            if (x < 2 || x >= W - 2 || y < 1 || y >= bounds)
                return;
            if (depth[y * W + x] > 3050 - 1800 / v.z + 6)
                return;
            double drift = 1 - Ease(-1.46, .04, age);
            double u = drift * (121 + 139 * seed);
            double dx = v.x + u * .56 * S(id * 2 + t * 2.5);
            double dy = v.y + u * (.5 + .47 * seed);
            double rot = flower.spin + .43 * wind;
            double gain = (1 - drift) * L(.53, 1.12, seed);
            double l = Sat(flower.light + .18 * S(x * .012 + y * .04) - .055);
            int ink = Mix(0x500624, 0xd52056, 2 * l);
            ink = Mix(ink, 0xff93c4, 2 * l - 1);
            if (age < 0)
            {
                Stamp(Code(id), dx, dy, 1.05, rot, ink, gain * .77);
            }
            else
            {
                double size = .74 + flower.size * .035;
                double turn = .48 * S(rot) + .21 * wind;
                Stamp(Code(id), dx, dy, size, turn, ink, gain);
            }
        }

        void Tree()
        {
            GrowTrunk();
            Bloom();
        }

        struct Dot
        {
            public float x, y, a;
        }

        readonly Dot[][] font = new Dot[128][];
        readonly int[] shape = new int[W * H];
        void BuildFont()
        {
            using (var tile = new Bitmap(16, 20))
            using (var g = Graphics.FromImage(tile))
            using (var f = new Font("Consolas", 13, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int ch = 33; ch < 127; ch++)
                {
                    List<Dot> dots = new List<Dot>();
                    g.Clear(Color.Black);
                    g.DrawString(((char)ch).ToString(), f, Brushes.White, 1, 0);
                    for (int y = 0; y < 20; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            int l = tile.GetPixel(x, y).R;
                            if (l > 17)
                                dots.Add(new Dot { x = x - 6.5f, y = y - 7.5f, a = l / 255f });
                        }

                    font[ch] = dots.ToArray();
                }
            }
        }

        char Code(int id)
        {
            char c = source[id % source.Length];
            return c > 32 && c < 127 ? c : '*';
        }

        bool petalLayer;
        int Sample(int x, int y, int w, int h)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int j = 0; j < h; j++)
            {
                int start = (y + j) * W + x;
                for (int k = start; k < start + w; k++)
                {
                    int c = shape[k];
                    if (c == 0)
                        continue;
                    r += c >> 16;
                    g += c >> 8 & 255;
                    b += c & 255;
                    n++;
                }
            }

            if (n == 0)
                return 0;
            double f = Math.Min(1, n * 3.7 / (w * h)) / n;
            return RGB(r * f, g * f, b * f);
        }

        void Stamp(char symbol, double x, double y, double size, double angle, int ink, double alpha)
        {
            if (alpha < .036 || x < -9 || x > W + 9 || y < 0 || y >= bounds)
                return;
            RecordGlyph(symbol, x, y, size, angle, ink, alpha);
        }
    }
}
