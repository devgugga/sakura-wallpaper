using System;
using System.Runtime.CompilerServices;

namespace Sakura.Rendering
{
    internal static class Rgb
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Add(int a, int b)
        {
            int lo = (a & 0x7f7f7f) + (b & 0x7f7f7f), hi = (a ^ b) & 0x808080;
            int overflow = ((a & b) | (lo & hi)) & 0x808080;
            return (lo ^ hi) | overflow | (overflow - (overflow >> 7));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Mul(int color, int power)
        {
            return (int)((((uint)(color & 0xff00ff) * (uint)power) >> 8) & 0xff00ff) | ((color & 0xff00) * power >> 8 & 0xff00);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Color(int color, double lum)
        {
            if (lum <= 1)
                return (int)((color >> 16) * lum) << 16 | (int)((color >> 8 & 255) * lum) << 8 | (int)((color & 255) * lum);
            return Math.Min(255, (int)((color >> 16) * lum)) << 16 | Math.Min(255, (int)((color >> 8 & 255) * lum)) << 8 | Math.Min(255, (int)((color & 255) * lum));
        }
    }
}
