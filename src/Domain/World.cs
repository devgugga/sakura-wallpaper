using System;

namespace Sakura.Domain
{
    public struct Petal
    {
        public double X, Y, Vx, Vy, Spin, Roll, Size, Life, Landing, Rest;
        public bool Pale;
    }

    public sealed class World
    {
        public const int Width = 2560, Height = 1440, Shore = 963, Ground = 1068;
        public const double StepSeconds = 1.0 / 30;
        public readonly Ecosystem Life;
        public readonly Weather Weather;
        public readonly Atmosphere Air;
        double breeze = -.48;
        public readonly Surface Lake = new Surface();
        public Canopy Tree { get; private set; }

        // Re-anchor only the tree when the panorama width changes. The lake,
        // active petals, wind and random streams continue on the same clock.
        public void Replant(Blossom[] anchors)
        {
            Tree = new Canopy(anchors);
        }
        public readonly Petal[] Petals = new Petal[220];
        public double Time { get; private set; }
        public double Wind { get; private set; }
        public int Hits { get; private set; }
        public int Released { get; private set; }

        public double GlintTime { get; private set; }
        public int GlintX { get; private set; }
        public int GlintY { get; private set; }
        double nextGlint;

        readonly Random weather, fall, brush;
        int next;
        double goal = -.4, change = 4, windVelocity, shower, nextTouch;
        public World(Blossom[] flowers, int seed)
        {
            Tree = new Canopy(flowers);
            Weather = new Weather(seed);
            Air = new Atmosphere(seed);
            Life = new Ecosystem(this, seed);
            weather = new Random(seed);
            fall = new Random(seed ^ 0x1349);
            brush = new Random(seed ^ 0x6582);
            Wind = -.48;
            GlintTime = -10;
            nextGlint = 38 + (seed & 31);
        }

        public void TouchFlowers(int x, int y, int dx, int dy)
        {
            double impulse = Math.Max(-82, Math.Min(82, dx * .95 + dy * .47));
            Life.Touch(x, y, Math.Abs(impulse));
            int id = Tree.Brush(x, y, impulse);
            if (id >= 0 && Math.Abs(impulse) > 18 && Time >= nextTouch)
            {
                Spawn(id, impulse * 1.6, brush);
                nextTouch = Time + .13;
            }
        }

        public void Step()
        {
            Time += StepSeconds;
            change -= StepSeconds;
            if (change < 0)
            {
                change = 2 + weather.NextDouble() * 8;
                goal = (weather.NextDouble() < .78 ? -1 : 1) * (.11 + 1.14 * weather.NextDouble());
                if (weather.NextDouble() < .16)
                    goal *= 1.6;
            }

            windVelocity += ((goal - breeze) * 1.9 - windVelocity * 2.1) * StepSeconds + .016 * (weather.NextDouble() - .5);
            breeze += windVelocity * StepSeconds;
            Weather.Step(this);
            Wind = Math.Max(-2.4, Math.Min(2.4, breeze * (1 - .64 * Weather.Cloud) + Weather.Wind));
            Air.Step(Weather, Wind);
            Tree.Step(Time, Wind);
            shower += StepSeconds * (1.9 + 9 * Math.Min(4, Wind * Wind) + Math.Abs(windVelocity) * 8);
            while (shower >= 1)
            {
                Spawn(fall.Next(Tree.Flowers.Length), 0, fall);
                shower--;
            }

            for (int i = 0; i < Petals.Length; i++)
                if (Petals[i].Life > 0)
                    Fly(ref Petals[i]);
            Life.Step();
            Lake.Step();
        }

        void Spawn(int id, double impulse, Random rng)
        {
            Petal p = new Petal();
            Tree.Position(id, out p.X, out p.Y);
            p.Spin = rng.NextDouble() * Math.PI * 2;
            p.Roll = rng.NextDouble() * Math.PI * 2;
            double depth = rng.NextDouble();
            p.Size = 1.9 + depth * depth * 6.2;
            p.Landing = 1090 + rng.NextDouble() * 344;
            p.Vx = Wind * 110 + impulse;
            p.Vy = 16 + rng.NextDouble() * 25;
            p.Life = 36;
            p.Pale = rng.NextDouble() < .34;
            Petals[next] = p;
            next = (next + 1) % Petals.Length;
            Released++;
        }

        void Fly(ref Petal p)
        {
            const double dt = StepSeconds;
            p.Life -= dt;
            if (p.Rest > 0)
            {
                p.Rest -= dt;
                p.X += Wind * 9 * dt;
                if (p.Rest <= 0)
                    p.Life = 0;
                return;
            }

            double air = Wind * 151 + 43 * Math.Sin(Time * 1.42 - p.Y * .008) + 21 * Math.Cos(.013 * p.X + .007 * p.Y - Time * .6);
            double liftForce = 22 * Math.Sin(p.Spin * 2) + 12 * Math.Sin(p.Roll);
            p.Vx += dt * ((air - p.Vx) * 1.13 + 58 * Math.Sin(p.Roll));
            p.Vy += dt * (100 + 62 * Weather.Rain + liftForce - (.91 + .47 * Math.Abs(Math.Cos(p.Roll))) * p.Vy);
            Life.Swirl(ref p);
            p.Spin += dt * (1.6 + p.Vx * .008);
            p.Roll += dt * (2.2 + .3 * p.Size + .67 * Math.Cos(p.Spin));
            p.X += dt * p.Vx;
            p.Y += dt * p.Vy;
            if (p.X < 0 || p.X >= Width)
                p.Life = 0;
            else if (Life.Catch(ref p))
                p.Life = 0;
            else if (p.Y >= p.Landing)
            {
                p.Y = p.Landing;
                p.Rest = 2.2 + 3 * fall.NextDouble();
                p.Roll = 1.18;
                p.Spin = 0;
                // Pick a real impact. Derive the interval from its flight so
                // this accent never consumes random values from the simulation.
                bool glint = Time >= nextGlint && p.Size >= 4 && p.X > 145 && p.X < Width-145 &&
                    Math.Abs(p.X-Width/2) > 120 && p.Y > Ground+58 && p.Y < Height-96;
                if (glint)
                {
                    GlintX = (int)p.X;
                    GlintY = (int)p.Y;
                    GlintTime = Time;
                    nextGlint = Time + 105 + (GlintX*31 + GlintY*17) % 106;
                }
                Lake.Disturb((int)p.X, (int)p.Y, glint ? 5.4f : (float)(1.05 + p.Size * .23), true);
                Hits++;
                if (Life.Float(p)) p.Life = 0;
            }
        }
    }
}
