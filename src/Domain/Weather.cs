using System;

namespace Sakura.Domain
{
    // Normalized forcing, independent of the weather service and wall clock.
    public struct Conditions
    {
        public readonly double Rain, Cloud, Wind, Gust;
        public readonly bool Thunder;

        public Conditions(double rain, double cloud, double wind, double gust, bool thunder)
        {
            Rain = rain;
            Cloud = cloud;
            Wind = wind;
            Gust = gust;
            Thunder = thunder;
        }
    }

    public struct Drop
    {
        public double X, Y, Speed, Depth, Landing, Age;
    }

    public sealed class Weather
    {
        const double Dt = World.StepSeconds;
        readonly Random random;
        public readonly Drop[] Drops = new Drop[920];
        public readonly Drop[] Splashes = new Drop[192];
        public Conditions Target;
        public double Rain { get; private set; }
        public double Cloud { get; private set; }
        public double Wind { get; private set; }
        public double Wetness { get; private set; }
        public double Flash { get; private set; }
        public int StrikeX { get; private set; }
        public int Count { get; private set; }
        public int Impacts { get; private set; }
        public double Shelter { get { return Math.Min(1, Rain * 2.15 + Wetness * .14); } }
        public bool Reduced;
        double gust, nextStrike = 3.4, flashAge = 8, runoff;
        int splash;

        public Weather(int seed) { random = new Random(seed ^ 0x3402); }

        // Thumbnails and a newly launched scene can start inside a shower.
        // Later changes approach the new target on the simulation clock.
        public void Settle(Conditions sample)
        {
            Target = sample;
            Rain = sample.Rain;
            Cloud = sample.Cloud;
            Wind = sample.Wind;
            Wetness = Rain;
            gust = sample.Gust;
            Resize();
        }

        void Reset(ref Drop d, bool scatter)
        {
            d.X = random.NextDouble() * World.Width;
            d.Depth = random.NextDouble();
            d.Speed = 548 + 642 * d.Depth + 89 * random.NextDouble();
            d.Landing = World.Ground + 6 + (World.Height - World.Ground - 11) * d.Depth;
            d.Y = scatter ? random.NextDouble() * d.Landing : -24;
        }

        void Resize()
        {
            int count = (int)(Rain * Drops.Length);
            while (Count < count) Reset(ref Drops[Count++], true);
            Count = count;
        }

        internal void Step(World world)
        {
            if (Rain == 0 && Cloud == 0 && Wind == 0 && Wetness == 0 && gust == 0 &&
                Target.Rain == 0 && Target.Cloud == 0 && Target.Wind == 0 && Target.Gust == 0 && !Target.Thunder)
                return;
            Rain = Approach(Rain, Target.Rain, .021);
            Cloud = Approach(Cloud, Target.Cloud, .017);
            gust = Approach(gust, Target.Gust, .021);
            double t = world.Time;
            double squall = .5 + .27 * Math.Sin(.84 * t) + .23 * Math.Cos(.49 * t);
            Wind = Approach(Wind, Target.Wind + gust * squall * Math.Sign(Target.Wind), .042);
            Wetness = Approach(Wetness, Rain, Rain > Wetness ? .009 : .0015);
            Resize();
            if (!Target.Thunder || Reduced)
            {
                flashAge = 8;
                nextStrike = 3.4;
            }
            else if ((nextStrike -= Dt) <= 0)
            {
                StrikeX = 174 + random.Next(902);
                flashAge = 0;
                nextStrike = 13 + random.NextDouble() * 28;
            }
            flashAge += Dt;
            Flash = flashAge > 1.2 ? 0 : Math.Min(1, flashAge * 7) * Math.Exp(-3.7 * flashAge);

            for (int i = 0; i < Splashes.Length; i++) Splashes[i].Age += Dt;
            for (int i = 0; i < Count; i++)
            {
                Drop d = Drops[i];
                d.X += Dt * d.Speed * world.Wind * .17;
                if (d.X < 0) d.X += World.Width;
                if (d.X >= World.Width) d.X -= World.Width;
                d.Y += Dt * d.Speed;
                if (d.Y >= d.Landing)
                {
                    d.Y = d.Landing;
                    // Every drop changes the same surface that carries leaves.
                    world.Lake.Disturb((int)d.X, (int)d.Y, (float)(.28 + d.Depth * .61), false);
                    Impacts++;
                    if (random.Next(3) == 0)
                    {
                        d.Age = 0;
                        Splashes[splash] = d;
                        splash = (splash + 1) % Splashes.Length;
                    }
                    Reset(ref d, false);
                }
                Drops[i] = d;
            }
            // Water keeps dripping off the island after the front has passed.
            runoff += Dt * Wetness * 4;
            if (runoff >= 1)
            {
                runoff--;
                world.Lake.Disturb(1788 + random.Next(-162, 163), World.Ground + 9, 1.4f, true);
            }
        }

        static double Approach(double current, double target, double gain)
        {
            return Math.Abs(target - current) < .0005 ? target : current + (target - current) * gain;
        }
    }
}
