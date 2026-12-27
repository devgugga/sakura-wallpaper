using System;
using System.Threading;

namespace Sakura.Application
{
    // Scope the signal to one installation. A stale process cannot release
    // the overlay for a later opening, even if it is still shutting down.
    public sealed class RevealGate : IDisposable
    {
        readonly EventWaitHandle ready;
        double fadeStart = -1;
        public const double FadeSeconds = .49;

        static string Name(long impact)
        {
            return @"Local\Sakura.FirstFrame." + impact.ToString("X16");
        }

        public RevealGate(long impact)
        {
            ready = new EventWaitHandle(false, EventResetMode.ManualReset, Name(impact));
        }

        public static void Presented(long impact)
        {
            EventWaitHandle signal;
            if (EventWaitHandle.TryOpenExisting(Name(impact), out signal))
                using (signal) signal.Set();
        }

        // Continue animating the lake while waiting. A late first frame still
        // gets the full crossfade instead of jumping straight to the desktop.
        public double Fade(double seconds, double duration)
        {
            if (fadeStart < 0)
            {
                if (seconds < duration - FadeSeconds || !ready.WaitOne(0)) return 0;
                fadeStart = seconds;
            }
            return Math.Min(1, (seconds - fadeStart) / FadeSeconds);
        }

        public bool WaitForFrame(int milliseconds) { return ready.WaitOne(milliseconds); }

        public void Dispose() { ready.Dispose(); }
    }
}
