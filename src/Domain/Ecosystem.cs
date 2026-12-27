using System;

namespace Sakura.Domain
{
    public struct Drift
    {
        public double X, Y, Vx, Vy, Size, Angle, Life, Lift;
        public bool Pale;
    }

    // One garden per World. The fixed pools survive renderer and display changes.
    public sealed partial class Ecosystem
    {
        const double Dt = World.StepSeconds;
        readonly World world;
        readonly Random rng;
        public readonly Drift[] Water = new Drift[192], Bank = new Drift[84], Powder = new Drift[64];
        public readonly double[] Buds = new double[144], Snow = new double[144], Ice = new double[96];
        int waterIndex, bankIndex, powderIndex;
        double spring, summer, autumn, winter, stretch = 1;
        bool initialized, particles;
        double vortexX, vortexY, vortexPower;
        public double PointerX { get; private set; }
        public double PointerY { get; private set; }
        public double Pulse { get; private set; }

        internal Ecosystem(World world, int seed)
        {
            this.world = world;
            rng = new Random(seed ^ 0x71aa);
            for (int i = 0; i < Buds.Length; i++)
                Buds[i] = rng.NextDouble();
            Populate();
        }

        public void Configure(double spring, double summer, double autumn, double winter,
            double stretch, bool particles, bool touch)
        {
            this.spring = spring;
            this.summer = summer;
            this.autumn = autumn;
            this.winter = winter;
            this.particles = particles;
            this.stretch = stretch;
            if (!touch) Pulse = 0;
            if (initialized) return;
            initialized = true;
            for (int i = 0; i < Snow.Length; i++)
                Snow[i] = winter * (.2 + .54 * Buds[i]);
            for (int i = 0; i < Ice.Length; i++)
                Ice[i] = winter * .31;
        }

        // Indices stay attached to the same glyph when the tree is reprojected.
        public void Site(int i, out double x, out double y)
        {
            world.Tree.Position((47 + 7919 * i) % world.Tree.Flowers.Length, out x, out y);
        }

        static double Square(double v) { return v * v; }
        public double Influence(double x, double y, double radius)
        {
            if (Pulse < .001) return 0;
            double d = Square((x - PointerX) * stretch) + Square(y - PointerY);
            return Pulse * Math.Max(0, 1 - d / (radius * radius));
        }

        public void Touch(int x, int y, double speed)
        {
            PointerX = x;
            PointerY = y;
            Pulse = Math.Min(1, .27 + speed * .035);
            if (winter < .01 || !particles) return;
            if (y < World.Shore)
            {
                for (int i = 0; i < Snow.Length; i++)
                {
                    double px, py;
                    Site(i, out px, out py);
                    double loss = Snow[i] * Influence(px, py, 116);
                    if (loss < .048) continue;
                    Snow[i] -= loss;
                    Powder[powderIndex] = new Drift { X = px, Y = py, Size = 3 + loss * 10,
                        Vx = (px - x) * .85, Vy = -26 * rng.NextDouble(), Life = 6 };
                    powderIndex = (powderIndex + 1) % Powder.Length;
                }
            }
            else
            {
                for (int i = 0; i < Ice.Length; i++)
                    Ice[i] *= 1 - .83 * Influence(IceX(i), IceY(i), 86);
            }
        }

        public double IceX(int i)
        {
            double reach = (42 + (i * 67 % 83) + 124 * Square((i % 48) / 47.0)) * Ice[i] / stretch;
            return i < 48 ? reach : World.Width - 1 - reach;
        }

        public int IceY(int i) { return 1106 + 7 * (i % 48); }

        internal void Swirl(ref Petal p)
        {
            if (autumn < .01 || p.Y > 1010) return;
            double dx = (p.X - vortexX) * stretch, dy = p.Y - vortexY;
            double force = vortexPower * Math.Max(0, 1 - (dx * dx + dy * dy) / 110000);
            p.Vx -= dy * force / stretch;
            p.Vy += dx * force;
        }

        internal bool Catch(ref Petal p)
        {
            if (!particles || autumn < .01 || p.Y < 999 || p.Y - Dt * p.Vy >= 999) return false;
            double local = (p.X - 1788) * stretch;
            if (Math.Abs(local) > 417 || rng.NextDouble() > autumn * .68) return false;
            // Store the offset in island coordinates, independent of span width.
            Bank[bankIndex] = new Drift { X = local, Y = 999 + 37 * Square(local / 417) + rng.NextDouble() * 18,
                Life = 46 + rng.NextDouble() * 52, Size = p.Size, Angle = p.Spin, Pale = p.Pale };
            bankIndex = (bankIndex + 1) % Bank.Length;
            return true;
        }

        internal bool Float(Petal p)
        {
            if (!particles || winter > .96) return false;
            Water[waterIndex] = new Drift { X = p.X, Y = p.Y, Vx = p.Vx * .22, Vy = p.Vy * .08,
                Life = 22 + rng.NextDouble() * 40, Size = p.Size, Angle = p.Spin, Pale = p.Pale };
            waterIndex = (waterIndex + 1) % Water.Length;
            return true;
        }

        // Read the same padded height field that displaces the reflection.
        void Advect(ref Drift d)
        {
            int k = 1 + (int)d.X / 8 + (1 + ((int)d.Y - World.Shore) / 3) * Surface.Stride;
            float[] h = world.Lake.Heights;
            d.Lift = Math.Max(-5, Math.Min(5, h[k] * 5));
            double push = Influence(d.X, d.Y, 138);
            double current = (10 + 7 * world.Weather.Rain) * world.Wind + 6 * Math.Sin(d.Y * .032 + world.Time * .31);
            d.Vx += .064 * (current - d.Vx) + (h[k-1] - h[k+1]) * 4 + push * (d.X - PointerX) * .17;
            d.Vy += .085 * (2 * Math.Sin(d.X * .021) - d.Vy) +
                (h[k-Surface.Stride] - h[k+Surface.Stride]) * 2 + push * (d.Y - PointerY) * .09;
            d.X += d.Vx * Dt;
            d.Y = Math.Max(World.Ground + 8, Math.Min(World.Height - 2, d.Y + d.Vy * Dt));
            d.Angle += (d.Vy * .06 + d.Vx * .009) * Dt;
            d.Life -= Dt * (1 + 12 * winter);
            if (d.X < 0 || d.X >= World.Width) d.Life = 0;
        }

        void Fall(ref Drift flake)
        {
            flake.Life -= Dt;
            flake.Vx += .04 * (world.Wind * 70 - flake.Vx);
            flake.Vy += Dt * (262 - .78 * flake.Vy);
            flake.X += Dt * flake.Vx;
            flake.Y += Dt * flake.Vy;
            if (flake.Y < World.Ground + 35) return;
            world.Lake.Disturb((int)flake.X, (int)flake.Y, 1.45f, true);
            flake.Life = 0;
        }

        internal void Step()
        {
            if (!initialized) return;
            Pulse *= .946;
            if (Pulse < .001) Pulse = 0;
            if (autumn > .01)
            {
                vortexX = 1530 + 352 * Math.Sin(world.Time * .34);
                vortexY = 690 + 89 * Math.Cos(world.Time * .71);
                vortexPower = Dt * autumn * (1.6 + 4.1 * Square(Math.Sin(world.Time * .39))) *
                    (world.Wind < 0 ? -1 : 1);
            }
            for (int i = 0; i < Water.Length; i++)
                if (Water[i].Life > 0) Advect(ref Water[i]);
            for (int i = 0; i < Bank.Length; i++)
                if (Bank[i].Life > 0) Bank[i].Life -= Dt * (1 + 16 * (1 - autumn));
            for (int i = 0; i < Powder.Length; i++)
                if (Powder[i].Life > 0) Fall(ref Powder[i]);
            for (int i = 0; i < Snow.Length; i++)
            {
                if (spring > .01)
                {
                    Buds[i] += Dt * spring * (.024 + .0023 * (i % 13));
                    if (Buds[i] >= 1) Buds[i] -= 1;
                }
                Snow[i] += Dt * (winter * (1 - world.Weather.Rain) - Snow[i]) * (.032 + .007 * (i % 9));
            }
            for (int i = 0; i < Ice.Length; i++)
                Ice[i] += Dt * (winter * (1 - world.Weather.Rain) - Ice[i]) * (.017 + .004 * (i % 8));
            if (spring > .01 && world.Weather.Shelter < 1) Pollinate();
            if (autumn > .01) FishAtDusk();
            if (summer > .01) Swim();
        }
    }
}
