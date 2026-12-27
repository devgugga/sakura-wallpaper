using System;

namespace Sakura.Domain
{
    // A flower is attached to one spring. Wood never enters the wind field.
    public struct Blossom
    {
        public readonly float X, Y;
        public readonly int Node;
        public Blossom(float x, float y)
        {
            X = x;
            Y = y;
            Node = Canopy.NodeAt(x, y);
        }
    }

    public sealed class Canopy
    {
        const int Pitch = 34, Origin = 1100, Columns = 43, Rows = 33;
        const int Radius = 72;
        const int Count = Columns * Rows;
        struct WindSample
        {
            public int Node;
            public WavePhase Sway, Gust, Lift;
        }

        readonly WindSample[] occupied;
        readonly int[] representative = new int[Count];
        readonly double[] sway = new double[Count], speed = new double[Count];
        readonly double[] touch = new double[Count], velocity = new double[Count];
        readonly double[] flex = new double[Count], lift = new double[Count];
        readonly double[] height = new double[Count], stiffness = new double[Count];
        public readonly Blossom[] Flowers;
        internal static int NodeAt(float x, float y)
        {
            if (!(x >= Origin && x < World.Width && y >= 0 && y < World.Ground))
                throw new ArgumentOutOfRangeException("x", "Blossom outside the canopy grid.");
            return (int)((x - Origin) / Pitch) + (int)(y / Pitch) * Columns;
        }

        public Canopy(Blossom[] flowers)
        {
            if (flowers.Length == 0)
                throw new ArgumentException("Empty canopy.");
            Flowers = flowers;
            int count = 0;
            for (int i = 0; i < flowers.Length; i++)
            {
                int k = flowers[i].Node;
                if (representative[k] == 0)
                    count++;
                representative[k] = i + 1;
            }

            occupied = new WindSample[count];
            for (int k = 0, index = 0; k < Count; k++)
            {
                if (representative[k] == 0)
                    continue;
                int row = k / Columns, col = k % Columns;
                double phase = col * .27 - row * .11;
                occupied[index++] = new WindSample {
                    Node = k,
                    Sway = new WavePhase(phase),
                    Gust = new WavePhase(phase * 1.78 + .23 * row),
                    Lift = new WavePhase(.29 * row + .46 * col)
                };
                height[k] = Math.Max(0, 1 - row / 30.0);
                stiffness[k] = 10 + 3 * (1.8 + 1.1 * Math.Sin(.47 * col + .67 * row)) + 24 * (1 - height[k]);
            }
        }

        // Pointer impulses have their own damped spring. Touch cannot propagate
        // to another cell, change the wind generator or bend the trunk.
        internal int Brush(int x, int y, double impulse)
        {
            int column = (x - Origin) / Pitch, row = y / Pitch;
            int nearest = -1;
            double best = Radius * Radius;
            for (int j = Math.Max(0, row - 3); j <= Math.Min(Rows - 1, row + 3); j++)
            {
                for (int i = Math.Max(0, column - 3); i <= Math.Min(Columns - 1, column + 3); i++)
                {
                    int k = i + j * Columns;
                    if (representative[k] == 0)
                        continue;
                    double dx = x - (Origin + Pitch * i + Pitch / 2 + flex[k]);
                    double dy = y - (Pitch * j + Pitch / 2 + lift[k]);
                    double d = dx * dx + dy * dy;
                    if (d >= Radius * Radius)
                        continue;
                    double w = 1 - d / (Radius * Radius);
                    velocity[k] = Math.Max(-105, Math.Min(105, velocity[k] + impulse * w * w));
                    if (d < best)
                    {
                        best = d;
                        nearest = representative[k] - 1;
                    }
                }
            }

            return nearest;
        }

        internal void Step(double time, double wind)
        {
            const double dt = World.StepSeconds;
            var swayClock = new WavePhase(1.23 * time);
            var gustClock = new WavePhase(1.23 * time * 1.78);
            var liftClock = new WavePhase(2.2 * time);
            for (int n = 0; n < occupied.Length; n++)
            {
                int k = occupied[n].Node;
                double h = height[k];
                double field = wind * (1 + .36 * swayClock.SineWith(occupied[n].Sway))
                    + .16 * gustClock.SineWith(occupied[n].Gust);
                double target = h * h * 23 * field;
                speed[k] += dt * ((target - sway[k]) * stiffness[k] - speed[k] * 5.2);
                sway[k] += dt * speed[k];
                velocity[k] -= dt * (90 * touch[k] + 12 * velocity[k]);
                touch[k] += dt * velocity[k];
                if (Math.Abs(touch[k]) + Math.Abs(velocity[k]) < .0001)
                    touch[k] = velocity[k] = 0;
                flex[k] = sway[k] + .11 * h * speed[k] + touch[k];
                lift[k] = .32 * sway[k] + h * liftClock.SineWith(occupied[n].Lift) * (1.6 + Math.Abs(wind)) + .27 * touch[k];
            }
        }

        // The renderer can reconstruct all blossom positions from one sample
        // per occupied spring instead of streaming a sprite per blossom.
        public const int NodeCount = Count;
        public int CopyMotion(float[] target)
        {
            // The renderer uses flutter multipliers between -3 and +3.
            // Bound the displacement while the occupied nodes are in cache.
            double reach = 0;
            for (int n = 0; n < occupied.Length; n++)
            {
                int k = occupied[n].Node;
                target[k * 4] = (float)flex[k];
                target[k * 4 + 1] = (float)(speed[k] * .065);
                target[k * 4 + 2] = (float)lift[k];
                double extent = Math.Abs(flex[k]) + Math.Abs(speed[k]) * (.065 * 3);
                if (extent > reach) reach = extent;
            }
            return (int)reach + 1;
        }

        public void Position(int index, out double x, out double y)
        {
            Blossom b = Flowers[index];
            int k = b.Node;
            x = b.X + flex[k] + speed[k] * .065 * (index % 7 - 3);
            y = b.Y + lift[k] * (1 + .16 * (index % 5 - 2));
        }
    }
}
