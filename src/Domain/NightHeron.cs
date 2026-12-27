using System;

namespace Sakura.Domain
{
    public sealed partial class Ecosystem
    {
        public double Night { get; set; }
        public double Fishing { get; private set; }
        public double Dip { get; private set; }
        public int Strikes { get; private set; }
        public double RoostX { get { return 1788 - 493 / stretch; } }
        double wait = 3, strike = -1, wary;

        // A solitary night heron waits on the lip of the island. Disturbance
        // interrupts the fishing attempt and sends it back under cover.
        void FishAtDusk()
        {
            if (Influence(RoostX, 1018, 150) > .1) wary = 4;
            wary -= Dt;
            bool hunt = Night > .16 && world.Weather.Rain < .53 && wary <= 0;
            Fishing = Math.Max(0, Math.Min(1, Fishing + Dt * (hunt ? .44 : -.72)));
            if (!hunt || Fishing < 1)
            {
                strike = -1;
                Dip = 0;
                return;
            }
            if (strike < 0)
            {
                wait -= Dt;
                if (wait > 0) return;
                strike = 0;
            }
            double previous = strike;
            strike += Dt;
            double u = Math.Min(1, strike < .27 ? strike / .27 : (1.12 - strike) / .85);
            Dip = Math.Max(0, u * u * (3 - 2 * u));
            if (previous < .27 && strike >= .27)
            {
                world.Lake.Disturb((int)(RoostX - 74 / stretch), World.Ground + 4, 3.5f, true);
                Strikes++;
            }
            if (strike >= 1.12)
            {
                Dip = 0;
                strike = -1;
                wait = 7 + 19 * rng.NextDouble();
            }
        }
    }
}
