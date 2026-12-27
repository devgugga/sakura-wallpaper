using System;
using Sakura.Domain;

namespace Sakura.Application
{
    public interface ISceneRenderer
    {
        bool IsWater(int x, int y);
        void Configure(World state);
        void Draw(World state);
    }

    public sealed class Wallpaper
    {
        public const int FramesPerSecond = 15;
        readonly ISceneRenderer renderer;
        readonly World state;
        double remainder;
        public Wallpaper(World state, ISceneRenderer renderer)
        {
            this.state = state;
            this.renderer = renderer;
        }

        public void MovePointer(int x, int y, int dx, int dy)
        {
            if (x < 0 || x >= World.Width || y < 0 || y >= World.Height)
                return;
            if (y > World.Shore + 6 && renderer.IsWater(x, y))
            {
                double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
                state.Life.Touch(x, y, distance);
                state.Lake.Disturb(x, y, (float)Math.Min(3, .032 * distance), false);
            }
            else if (y < World.Shore)
                state.TouchFlowers(x, y, dx, dy);
        }

        // Bound catch-up work after sleep or a stalled message pump.
        public void Frame(double elapsed)
        {
            renderer.Configure(state);
            remainder += Math.Min(.18, Math.Max(0, elapsed));
            while (remainder >= World.StepSeconds)
            {
                state.Step();
                remainder -= World.StepSeconds;
            }

            renderer.Draw(state);
        }
    }
}
