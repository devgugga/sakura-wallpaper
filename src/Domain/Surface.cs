using System;

namespace Sakura.Domain
{
    public sealed class Surface
    {
        // One guard cell on every side. Reflections sample the slope, not the height.
        public const int Stride = World.Width / 8 + 2;
        public const int Rows = (World.Height - World.Shore + 2) / 3 + 2;
        float[] heights = new float[Stride * Rows], previous = new float[Stride * Rows];
        public float[] Heights
        {
            get
            {
                return heights;
            }
        }

        public void Disturb(int x, int y, float strength, bool spread)
        {
            if (x < 0 || x >= World.Width || y < World.Shore || y >= World.Height)
                return;
            int k = 1 + x / 8 + (1 + (y - World.Shore) / 3) * Stride;
            heights[k] -= strength;
            if (!spread)
                return;
            float side = .53f * strength;
            if (x >= 8)
                heights[k - 1] -= side;
            if (x < World.Width - 8)
                heights[k + 1] -= side;
            if (y >= World.Shore + 3)
                heights[k - Stride] -= side;
            if (y < World.Height - 3)
                heights[k + Stride] -= side;
        }

        // Integrate the damped wave equation in place, reusing both time slices.
        // The one-cell border supplies all four neighbors, including at the
        // first and last interior columns. Both buffers stay pinned for one tick.
        internal unsafe void Step()
        {
            fixed (float* a = heights, b = previous)
            {
                for (int k = Stride + 1; k < Stride * (Rows - 1); k += Stride)
                {
                    float* end = a + k + Stride - 2;
                    float* dest = b + k;
                    for (float* p = a + k; p < end; p++, dest++)
                    {
                        float sum = p[-1] + p[1] + p[-Stride] + p[Stride];
                        *dest = .998f * (1.952f * p[0] - .952f * dest[0] + .395f * (sum - 4 * p[0]));
                    }
                }
            }
            float[] swap = previous;
            previous = heights;
            heights = swap;
        }
    }
}
