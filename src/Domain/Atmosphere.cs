using System;

namespace Sakura.Domain
{
    // One reservoir per world, independent of the weather feed, frame rate and monitor layout.
    public sealed class Atmosphere
    {
        public double Moisture { get; private set; }
        public double Mist { get; private set; }
        public double Shafts { get; private set; }
        public double Bow { get; private set; }
        public double Drift { get; private set; }
        public double Motion { get; private set; }
        public double Altitude, Dawn, Migration, Stretch = 1;
        public readonly Bird[] Flock = new Bird[9];
        public int Count { get; private set; }
        readonly Random random;
        double flight, direction, level, departure, fade;
        bool sheltered;
        public double Visibility { get { return fade; } }

        public struct Bird { public double X, Y, Vx, Vy, Lane, Size, Phase, Stroke, Bank; }

        public Atmosphere(int seed)
        {
            random = new Random(seed ^ 0x63d9);
            departure = 45 + random.NextDouble() * 88;
        }

        static double Unit(double x) { return Math.Max(0, Math.Min(1, x)); }

        internal void Step(Weather weather, double wind)
        {
            const double dt = World.StepSeconds;
            double light = Unit((Altitude - 4) / 14);
            double dry = .004 + .005 * light + .004 * Math.Abs(wind);
            Moisture = Math.Max(weather.Wetness, Moisture - dt * dry);
            double clearing = Unit(1 - weather.Rain * 2.2);
            double breaks = clearing * Unit((.88 - weather.Cloud) * 2);
            double damp = Unit(Moisture * 1.35);
            double fog = Math.Max(Dawn, damp) * clearing * Unit(1 - .38 * Math.Abs(wind));
            Mist += (fog - Mist) * .017;
            Shafts += (damp * light * breaks - Shafts) * .024;
            // A low sun, retreating rain and suspended droplets must coincide.
            Bow += (Unit((Moisture - .28) * 2.3) * light * Unit((42 - Altitude) / 11) * breaks - Bow) * .016;
            if (weather.Reduced)
            {
                Count = 0;
                return;
            }
            Motion += dt;
            Drift += dt * wind;
            if (weather.Rain > .36) sheltered = true;
            if (sheltered && weather.Rain < .08)
            {
                sheltered = false;
                departure = .8;
            }
            if (Count == 0)
            {
                if (Altitude < 3 || weather.Rain > .08 || (departure -= dt) > 0) return;
                direction = wind < 0 ? -1 : 1;
                Count = 5 + (int)(4 * Migration + .5);
                level = 157 + random.NextDouble() * 72;
                flight = 0;
                fade = 1; // The flock enters from beyond the edge of the scene.
                // Stagger two paths behind the lead bird. Each one keeps
                // its own depth and cadence while steering with its neighbors.
                for (int i = 0; i < Count; i++)
                {
                    double lane = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 21 + 13 * Math.Sin(i * 2.13);
                    Flock[i] = new Bird {
                        X = (direction > 0 ? 0 : World.Width) - direction * (40 + i * 58 + 22 * Math.Sin(i * 4)) / Stretch,
                        Y = level + lane, Lane = lane,
                        Vx = direction * 161,
                        Size = .72 + .28 * (.5 + .5 * Math.Cos(i * 2.4)),
                        Phase = i * 2.39
                    };
                }
            }
            flight += dt;
            fade = Unit(fade + (weather.Rain > .15 || Altitude < 1 ? -.015 : .03));
            double height = level + 36 * Math.Sin(flight * .53);
            for (int i = 0; i < Count; i++)
            {
                Bird b = Flock[i];
                double ax = 0, ay = 0;
                // Local alignment and cohesion. Repulsion keeps the silhouettes distinct.
                for (int j = 0; j < Count; j++)
                {
                    if (i == j) continue;
                    Bird n = Flock[j];
                    double dx = (n.X - b.X) * Stretch, dy = n.Y - b.Y;
                    double distance = dx * dx + dy * dy;
                    if (distance > 16000) continue;
                    double pull = .055 - 3.4 * Unit(1 - distance / 5100);
                    ax += pull * dx + .24 * (n.Vx - b.Vx);
                    ay += pull * dy + .24 * (n.Vy - b.Vy);
                }
                b.Vx += dt * (ax + 1.7 * (direction * 174 + wind * 26 - b.Vx));
                double target = height + b.Lane + 15 * Math.Sin(flight * .85 + 1.74 * i);
                b.Vy += dt * (ay + .74 * (target - b.Y) - b.Vy);
                // Alternate several quick strokes with a held, shallow glide.
                double beat = Unit(.68 + 1.12 * Math.Sin(flight * (1.36 + .036 * i) + i * 1.7));
                b.Phase += dt * (12.8 - b.Size * 3.3 + Math.Abs(wind));
                b.Stroke = .24 + beat * (.84 * Math.Sin(b.Phase) - .15);
                b.Bank = .17 * Math.Sin(flight * 1.47 + i) + .005 * b.Vy;
                b.X += b.Vx * dt / Stretch;
                b.Y += b.Vy * dt;
                Flock[i] = b;
            }
            if (fade == 0 || flight > 22 * Stretch + 6)
            {
                Count = 0;
                departure = (105 + random.NextDouble() * 130) * (1 - .56 * Migration);
            }
        }
    }
}
