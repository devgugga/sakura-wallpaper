using System;

namespace Sakura.Application
{
    // Studio and the standalone setup dialogs share the same five-petal mark.
    public static class BlossomMark
    {
        public static void Draw(Action<string, double, double, int, uint> draw)
        {
            const string alphabet = ".,:i+o*x#@";
            var rng = new Random(88);
            for (int j = -23; j <= 23; j++)
            for (int i = -34; i <= 34; i++)
            {
                double u = i / 33.0, v = j / 23.0;
                double a = Math.Atan2(u, -v) - .13;
                double theta = a - Math.Round(a * 5 / (2 * Math.PI)) * 2 * Math.PI / 5;
                double r = Math.Sqrt(u*u + v*v);
                double h = Math.Cos(theta) * r, w = Math.Sin(theta) * r;
                if (h < .105 || h > 1) continue;
                double half = .355 * Math.Pow(Math.Sin(Math.PI * (h - .1) / .9), .46) * (.38 + .84 * h);
                if (Math.Abs(w) > half || h > 1 - Math.Max(0, .145 - Math.Abs(w) * 1.24)) continue;
                double intensity = .12 + .65 * h + .28 * rng.NextDouble() - .42 * Math.Exp(-600*w*w);
                int ch = (int)(Math.Max(0, Math.Min(1, intensity)) * 9);
                draw(alphabet[ch].ToString(), u * 200, v * 200, 15,
                    h > .82 ? 0xffe0e5u : (h > .48 ? 0xffabc8u : 0xff538cu));
            }
            for (int n = 0; n < 17; n++)
            {
                double a = n * 2.4, r = 8 + n * 2.3;
                draw(n % 2 == 0 ? "*" : "+", Math.Cos(a)*r, Math.Sin(a)*r, 18, 0xffe4ad);
            }
        }
    }
}
