using System;
using Sakura.Application;

namespace Sakura.Rendering
{
    // A continuous southern year. Each season peaks halfway through its
    // three months. The curve crosses New Year without a palette reset.
    internal sealed class Seasons
    {
        readonly Landscape landscape;
        internal readonly int[] Ink;
        internal int Halo, Petal, Pale, Edge, Mist, Lake, Zenith, Grass;
        internal double Spring, Summer, Autumn, Winter;
        static readonly int[] mist = {0x78446e,0x027069,0xa23918,0x679bd3};
        static readonly int[] lake = {0x070719,0x021e24,0x200e16,0x102338};
        static readonly int[] zenith = {0x080819,0x001620,0x180b20,0x051c36};
        static readonly int[] grass = {0x3baba1,0x4fcd83,0xdd873e,0x9acbea};
        double last = -1;
        static readonly int[] halos = { 0x9c126e, 0x096447, 0xa42e09, 0x203861 };
        static readonly int[] tips = { 0xffc5d4, 0xe3ffae, 0xffeab4, 0xebfaff };
        static readonly int[] petals = { 0xff427e, 0x4fd487, 0xff5a16, 0x87c8ff };
        static readonly int[] pale = { 0xff9fb9, 0xb3ed68, 0xffb22a, 0xd2eeff };

        public Seasons(Landscape landscape)
        {
            this.landscape=landscape;
            Ink=new int[landscape.Flowers.Length];
        }

        static double Smooth(double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        static int Mix(int a,int b,double weight)
        {
            int f=(int)(weight*256);
            return Rgb.Mul(a,256-f)+Rgb.Mul(b,f);
        }

        public static double Phase(DateTime utc,Season mode)
        {
            if (mode!=Season.Auto) return (int)mode-1;
            DateTime local=utc.AddHours(-3);
            double month=local.Month+(local.Day-1+local.Hour/24.0)/DateTime.DaysInMonth(local.Year,local.Month);
            return ((month+1.5)/3.0)%4;
        }

        // Stable per-character thresholds thin the crown in autumn and
        // let it grow back in clusters without per-frame randomness.
        int Color(int season,int n,double patch,double rank)
        {
            int original=landscape.Flowers[n].Ink;
            if (season==0) return original;
            double light=(original>>16)/255.0;
            double highlight=(original>>8 & 255)/255.0;
            double value=Math.Min(1,light*.79+highlight*.52);
            if (season==1)
                return Rgb.Color(Mix(0x13bd86,0xddff55,Smooth(patch*.8+highlight*.72-.24)),value);
            if (season==2)
                return rank<.12 ? 0 : Rgb.Color(Mix(0xf02413,0xffcc36,Smooth(patch+highlight*.65-.18)),value*1.08);
            return rank<.76 ? 0 : Rgb.Color(Mix(0x649bd7,0xe9ffff,patch),value);
        }

        static double Weight(int season,int from,int to,double f)
        {
            return season==from ? 1-f : season==to ? f : 0;
        }

        internal void Update(double phase)
        {
            if (last==phase) return;
            last=phase;
            int from=(int)phase, to=(from+1)%4;
            double t=phase-from, f=Smooth(t);
            Spring=Weight(0,from,to,f);
            Summer=Weight(1,from,to,f);
            Autumn=Weight(2,from,to,f);
            Winter=Weight(3,from,to,f);
            Mist=Mix(mist[from],mist[to],f);
            Lake=Mix(lake[from],lake[to],f);
            Zenith=Mix(zenith[from],zenith[to],f);
            Grass=Mix(grass[from],grass[to],f);
            Halo=Mix(halos[from],halos[to],f);
            Petal=Mix(petals[from],petals[to],f);
            Pale=Mix(pale[from],pale[to],f);
            Edge=Mix(tips[from],tips[to],f);
            for (int n=0;n<Ink.Length;n++)
            {
                var p=landscape.Anchors[n];
                double x=(p.X-1788)*landscape.Stretch;
                double patch=.5+.19*Math.Sin(.018*x+p.Y*.014)+.19*Math.Cos(.037*p.Y-.009*x);
                double rank=unchecked((uint)(n*2654435761u))/4294967296.0;
                patch+=.22*(rank-.5);
                double progress=Smooth((t-.38*patch-.12*rank)*2);
                int a=Color(from,n,patch,rank), b=Color(to,n,patch,rank);
                Ink[n]=Mix(a,b,progress);
            }
        }
    }
}
