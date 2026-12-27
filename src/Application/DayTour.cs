using System;
using Sakura.Domain;

namespace Sakura.Application
{
    // Spend the most frames at the two color transitions, even as day length changes.
    public sealed class DayTour
    {
        public const int Duration = 30;
        public readonly DateTime Sunrise, Sunset;
        readonly DateTime[] stops;
        public DayTour(DateTime utc)
        {
            var midnight = utc.AddHours(-3).Date.AddHours(3);
            Sunrise = Crossing(midnight, true);
            Sunset = Crossing(midnight, false);
            stops = new[]
            {
                midnight.AddHours(3),
                Sunrise.AddMinutes(-54),
                Sunrise.AddMinutes(-18),
                Sunrise.AddMinutes(14),
                Sunrise.AddMinutes(46),
                Sunrise.AddMinutes(90),
                midnight.AddHours(10),
                midnight.AddHours(12),
                midnight.AddHours(14),
                Sunset.AddMinutes(-90),
                Sunset.AddMinutes(-46),
                Sunset.AddMinutes(-14),
                Sunset.AddMinutes(14),
                Sunset.AddMinutes(44),
                Sunset.AddMinutes(79),
                midnight.AddHours(23)
            };
        }

        static DateTime Crossing(DateTime midnight, bool rise)
        {
            double lo = rise ? 3 : 15, hi = lo + 8;
            for (int i = 0; i < 18; i++)
            {
                double mid = (lo + hi) * .5;
                if ((Ephemeris.SaoPaulo(midnight.AddHours(mid)).Altitude > -.833) == rise)
                    hi = mid;
                else
                    lo = mid;
            }

            return midnight.AddHours((lo + hi) * .5);
        }

        public DateTime At(double elapsed)
        {
            double q = Math.Max(0, Math.Min(Duration, elapsed)) / 2;
            int k = Math.Min(stops.Length - 2, (int)q);
            return stops[k].AddTicks((long)((stops[k + 1] - stops[k]).Ticks * (q - k)));
        }
    }
}
