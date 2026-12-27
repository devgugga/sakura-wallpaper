using System;

namespace Sakura.Domain
{
    // Each position has a fixed phase offset. The whole field shares one
    // clock per frequency, so only the clocks need trigonometry on each tick.
    public struct WavePhase
    {
        readonly double sin, cos;

        public WavePhase(double radians)
        {
            sin = Math.Sin(radians);
            cos = Math.Cos(radians);
        }

        public double SineWith(WavePhase offset)
        {
            return sin * offset.cos + cos * offset.sin;
        }
    }
}
