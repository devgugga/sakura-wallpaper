using System;

namespace Sakura.Domain
{
    public struct Insect
    {
        public int Site;
        public double X, Y, StartX, StartY, Progress, Duration;
        public bool Perched { get { return Progress >= 1; } }
    }

    public struct Koi
    {
        public double X, Y, Vx, Vy, Beat, Heading;
    }

    public sealed partial class Ecosystem
    {
        public readonly Insect[] Butterflies = new Insect[9], Dragonflies = new Insect[5];
        public readonly Koi[] School = new Koi[7];
        int wake;

        void Populate()
        {
            for (int i = 0; i < Butterflies.Length; i++)
            {
                double x, y;
                Site(i * 11, out x, out y);
                Butterflies[i] = new Insect { X = x, Y = y, StartX = x, StartY = y,
                    Progress = 1 + i * .075, Duration = 3, Site = i * 11 };
            }
            for (int i = 0; i < Dragonflies.Length; i++)
                Dragonflies[i] = new Insect { X = 232 + 481 * i, Y = 910 + 60 * (i % 3), Progress = 2 };
            for (int i = 0; i < School.Length; i++)
                School[i] = new Koi { X = 530 + 94 * i, Y = 1170 + i * 77 % 172, Vx = 42, Beat = i };
        }

        void Pollinate()
        {
            for (int i = 0; i < Butterflies.Length; i++)
            {
                Insect b = Butterflies[i];
                b.Progress += Dt / b.Duration;
                if (b.Progress > 1.65 || (b.Progress > .4 && Influence(b.X, b.Y, 112) > .16))
                {
                    b.StartX = b.X;
                    b.StartY = b.Y;
                    b.Progress = 0;
                    b.Site = rng.Next(Buds.Length);
                    b.Duration = 2.6 + 3.4 * rng.NextDouble();
                }
                double x, y;
                Site(b.Site, out x, out y);
                double u = Math.Min(1, b.Progress), arc = 4 * u * (1 - u);
                double f = u * u * (3 - 2 * u);
                b.X = b.StartX + (x - b.StartX) * f + arc * (114 * Math.Sin(i * 2 + u * 6) + (i % 4 == 0 ? 233 : -307)) / stretch;
                b.Y = b.StartY + (y - b.StartY) * f + arc * (24 * Math.Cos(i + u * 19) - Math.Min(b.StartY + (y - b.StartY) * f - 53, 188));
                if (b.Perched && Buds[b.Site] < .51)
                    Buds[b.Site] = Math.Min(.51, Buds[b.Site] + Dt * .28);
                Butterflies[i] = b;
            }
        }

        void Dart(int i)
        {
            Insect d = Dragonflies[i];
            if (d.Progress > 1.7 || (d.Progress > .35 && Influence(d.X, d.Y, 122) > .15))
            {
                d.StartX = d.X;
                d.StartY = d.Y;
                d.Progress = 0;
                d.Duration = .54 + .8 * rng.NextDouble();
                d.Site = rng.Next(1000);
            }
            d.Progress += Dt / d.Duration;
            double u = 1 - Math.Pow(Math.Max(0, 1 - d.Progress), 3);
            d.X = d.StartX + (250 + 480 * i + d.Site % 398 - 199 - d.StartX) * u;
            d.Y = d.StartY + (840 + d.Site % 239 - d.StartY) * u + 7 * Math.Sin(world.Time * 6 + i) * u;
            Dragonflies[i] = d;
        }

        void Swim()
        {
            if (world.Weather.Shelter < 1)
                for (int i = 0; i < Dragonflies.Length; i++) Dart(i);
            // Steering combines a moving destination, cohesion and short-range
            // separation. Only one small wake is injected per fixed tick.
            double goalX = 1250 + 838 * Math.Sin(world.Time * .094);
            double goalY = 1240 + 94 * Math.Cos(world.Time * .32) + 50 * world.Weather.Rain;
            for (int i = 0; i < School.Length; i++)
            {
                Koi fish = School[i];
                double ax = (goalX - fish.X) * .14, ay = (goalY - fish.Y) * .45;
                for (int j = 0; j < School.Length; j++)
                {
                    if (j == i) continue;
                    Koi other = School[j];
                    double dx = other.X - fish.X, dy = other.Y - fish.Y;
                    double near = Math.Max(0, 1 - (Square(dx * stretch) + Square(dy * 1.8)) / 24600);
                    ax += .016 * dx + .09 * (other.Vx - fish.Vx) - dx * near * 2.4;
                    ay += .023 * dy - dy * near * 3.9;
                }
                for (int j = 0; j < Water.Length; j++)
                {
                    if (Water[j].Life <= 0) continue;
                    double dx = Water[j].X - fish.X, dy = Water[j].Y - fish.Y;
                    double near = 1 - (Square(dx * stretch) + Square(dy * 2)) / 7400;
                    if (near <= 0) continue;
                    Water[j].Vx += near * (dx + fish.Vx) * .032;
                    Water[j].Vy += near * dy * .086;
                    ax += dx * .09;
                    ay += dy * .14;
                }
                double flee = Influence(fish.X, fish.Y, 240);
                ax += flee * (fish.X - PointerX) * 5;
                ay += flee * (fish.Y - PointerY) * 4;
                fish.Vx += Dt * (ax + 18 * Math.Sin(world.Time + i) - .72 * fish.Vx);
                fish.Vy += Dt * (ay + 19 * Math.Cos(world.Time * .83 + i) - 1.22 * fish.Vy);
                fish.Vx = Math.Max(-172, Math.Min(172, fish.Vx));
                fish.Vy = Math.Max(-89, Math.Min(89, fish.Vy));
                fish.X += Dt * fish.Vx;
                fish.Y += Dt * fish.Vy;
                if (fish.X < 94 || fish.X > 2466) fish.Vx = fish.X < 94 ? 52 : -52;
                if (fish.Y < 1120 || fish.Y > 1380) fish.Vy = fish.Y < 1120 ? 32 : -32;
                double turn = Math.Atan2(fish.Vy * 2, fish.Vx * stretch) - fish.Heading;
                if (turn > Math.PI) turn -= 2 * Math.PI;
                if (turn < -Math.PI) turn += 2 * Math.PI;
                fish.Heading += Math.Max(-.095, Math.Min(.095, turn * .19));
                fish.Beat += Dt * (3.7 + .045 * Math.Abs(fish.Vx));
                School[i] = fish;
                if (wake == i * 3 && world.Weather.Rain < .58)
                    world.Lake.Disturb((int)fish.X, (int)fish.Y, (float)(summer * (.21 + flee)), true);
            }
            wake = (wake + 1) % (3 * School.Length);
        }
    }
}
