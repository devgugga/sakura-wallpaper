using System;
using Sakura.Application;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract partial class SceneRenderer : ISceneRenderer
    {
        public Preferences Options = new Preferences();
        internal const int Shore = World.Shore, Ground = World.Ground, stride = Surface.Stride;
        internal readonly int scale, width, heightPixels, density;
        internal readonly SkyPainter painter;
        internal readonly Seasons seasons;
        Season lastSeason;
        WeatherRegion lastRegion;
        long lastSky = long.MinValue, lastPaint;
        public void SetTime(DateTime utc, bool exact = false, DateTime? calendar = null)
        {
            long bucket = utc.Ticks / (TimeSpan.TicksPerSecond * 15);
            if (!exact && !calendar.HasValue && bucket == lastSky && lastSeason==Options.Season && painter.Cloud == Options.Forecast.Cloud && lastRegion == Options.Region)
                return;
            // Only small, automatic solar changes may be spread over several frames.
            bool gradual = !exact && !calendar.HasValue && lastSky != long.MinValue &&
                bucket == lastSky + 1 && lastSeason == Options.Season && lastRegion == Options.Region &&
                painter.Cloud == Options.Forecast.Cloud;
            var sky = new Ephemeris(utc, Options.Latitude, Options.Longitude);
            // At high noon a minute moves the sun by less than half a world
            // pixel. Keep full cadence around the faster horizon transitions.
            int period = sky.Altitude > 30 || sky.Altitude < -14 ? 4 : 1;
            lastSky = bucket;
            if (gradual && bucket - lastPaint < period) return;
            lastPaint = bucket;
            lastSeason=Options.Season;
            lastRegion = Options.Region;
            double phase = Seasons.Phase(Options.Calendar(calendar ?? utc), lastSeason);
            if (lastSeason == Season.Auto && Options.Latitude > 0) phase = (phase + 2) % 4;
            seasons.Update(phase);
            painter.Cloud = Options.Forecast.Cloud;
            PaintSky(sky, gradual);
        }

        readonly Landscape.Dot[][] letters;
        internal readonly double stretch;
        readonly short[] ridges;
        internal readonly Landscape.Stamp[] flowers;
        internal readonly int[] slope = new int[1440 - Shore], blend = new int[320];
        internal readonly double[] rowPhase = new double[1440 - Shore];
        internal readonly Random random;
        double meteor = -10, mx, my, nextMeteor;
        internal static double Clamp(double v)
        {
            return Math.Min(1, Math.Max(0, v));
        }

        internal static double Sq(double v)
        {
            return v * v;
        }

        internal SceneRenderer(Landscape landscape, int seed)
        {
            seasons=new Seasons(landscape);
            letters = landscape.Letters;
            foreach (char c in "*+.^v/\\|{}()<>~=o:@%#-'x")
                symbols[c] = new Landscape.Stamp { Slot = c * 16 + 8, Dots = landscape.Character(c) };
            stretch = landscape.Stretch;
            ridges = landscape.Ridges;
            width = landscape.Width;
            heightPixels = landscape.Height;
            scale = landscape.Scale;
            density = landscape.Density;
            painter = new SkyPainter(landscape,seasons);
            flowers = landscape.Flowers;
            random = new Random(seed);
            for (int j = 0; j < rowPhase.Length; j++)
            {
                rowPhase[j] = random.NextDouble() * 6.283;
                slope[j] = (int)((random.NextDouble() - .5) * (5 + j * .048));
            }

            for (int i = 0; i < blend.Length; i++)
                blend[i] = (int)(256 * Clamp((717 - Math.Abs(8 * i - 1788)) / 265.0));
            nextMeteor = 11 + random.NextDouble() * 9;
        }

        public abstract bool IsWater(int x, int y);
        internal abstract void PaintSky(Ephemeris sky, bool gradual);
        public abstract void Draw(World state);
        internal abstract void DrawSpark(int x, int y, int color, int radius, int extent);
        internal abstract void DrawPetal(int x, int y, int r, double cs, double sn,
            double length, double thick, double alpha, bool pale);

        void Spark(int x, int y, int color, double lum, int radius)
        {
            x = x * density / scale;
            y /= scale;
            radius = Math.Max(1, radius / scale);
            if (x < radius || x >= width - radius || y < radius || y >= heightPixels - radius || lum < .01)
                return;
            // At the edge of a faint glow even its brightest channel rounds to zero.
            // Bound the sprite by the last pixel that can contribute to the frame.
            int ink = Rgb.Color(color, lum);
            int peak = Math.Max(ink >> 16, Math.Max((ink >> 8) & 255, ink & 255));
            if (peak < 2) return;
            int extent = radius < 32 ? sparkExtent[radius * 256 + peak] : Extent(radius, peak);
            DrawSpark(x, y, ink, radius, extent);
        }

        // The glow falloff only depends on radius and the strongest channel.
        // Cache the exact last contributing pixel for common sprite sizes.
        static readonly byte[] sparkExtent = BuildExtents();

        static byte[] BuildExtents()
        {
            var extents = new byte[32 * 256];
            for (int r = 1; r < 32; r++)
                for (int peak = 2; peak <= 255; peak++)
                    extents[r * 256 + peak] = (byte)Extent(r, peak);
            return extents;
        }

        static int Extent(int radius, int peak)
        {
            int minimum = (255 + peak) / peak;
            return Math.Min(radius, (int)Math.Sqrt(radius * (255 - minimum) / (12 * minimum)));
        }

        internal void Stars(double t)
        {
            if (t >= nextMeteor)
            {
                meteor = t;
                mx = 730 + random.NextDouble() * 1020;
                my = 30 + 180 * random.NextDouble();
                nextMeteor = t + 21 + 54 * random.NextDouble();
            }

            for (int i = 1; i <= 247; i++)
            {
                int x = 128 + (i * 129703) % 2389, y = 19 + ((i * 2371 + i * i * 91) % 434);
                if (painter.OnMoon(x, y)) continue;
                double glimmer = .46 + .4 * Math.Sin(t * (.6 + i % 12 * .094) + i * 1.47);
                Spark(x, y, 0xadf4ff, glimmer * glimmer * painter.Night * (1 - painter.Cloud), 3 + i % 4);
            }

            double age = t - meteor;
            if (age >= 0 && age < 1.6)
            {
                for (int i = 0; i < 105; i++)
                {
                    double a = age - i * .0025;
                    if (a < 0)
                        break;
                    double b = Clamp(a * 4) * Clamp((1.3 - a) * 2.2) * Sq(1 - i / 105.0);
                    int x = (int)(mx - 490 * a), y = (int)(my + 218 * a);
                    if (!painter.OnMoon(x, y)) Spark(x, y, 0xa0eaff, b * .62 * painter.Night * (1 - painter.Cloud), i < 5 ? 7 : 2);
                }
            }
        }

        // Keep the seeded wave phase and perspective identical across backends.
        internal void ReflectionRow(int j, double t, out int dx, out int ySky, out int yTree, out int level, out int shine)
        {
            double depth = j / (double)(1440 - Shore);
            double phase = rowPhase[j];
            double chop = Math.Sin(phase + t * .95) + .61 * Math.Sin(.37 * j + t * 1.62) + .52 * Math.Sin(.11 * j - t * 1.4);
            dx = (int)(chop * (3 + depth * 11)) + slope[j];
            ySky = Math.Max(0, Math.Min(Shore - 1, (int)(Shore - 1 - j * 1.71 + chop * (4 + 14 * depth))));
            yTree = Math.Min(Ground - 1, (int)(Ground - 1 - (j + Shore - Ground) * 2.47 + chop * (5 + 17 * depth)));
            level = (int)(135 - depth * 76 + 17 * chop);
            shine = (int)((72 + 46 * chop) * painter.Strength);
        }

        void Glints(World state)
        {
            double age=state.Time-state.GlintTime;
            if (age<.12 || age>5.4) return;
            const string text=Landscape.Credit;
            double fade=Clamp((5.4-age)/1.8);
            double gain=(scale==1 ? .82 : .45)/Math.Sqrt(stretch);
            for (int i=0; i<text.Length; i++)
            {
                int offset=(i-text.Length/2)*16;
                double phase=age-.12-Math.Abs(offset)/132.0;
                if (phase<=0) continue;
                double reveal=Clamp(phase/.58);
                int x=state.GlintX+(int)Math.Round(offset/stretch);
                int y=state.GlintY+23;
                int cell=1+x/8+(1+(y-Shore)/3)*stride;
                double wave=state.Lake.Heights[cell];
                double dy=Math.Sin(offset*.052-age*2.6)*(1.1+5*(1-reveal*fade))+
                    Math.Max(-2,Math.Min(2,wave*6));
                double power=gain*fade*reveal*(.88+.12*Math.Sin(i*1.6+age*3));
                foreach (var dot in letters[text[i]])
                {
                    int px=x+(int)Math.Round((2*dot.X+Math.Sin(dot.Y+age*4)*(1-fade)*7)/stretch);
                    int py=y+(int)Math.Round(2*dot.Y+dy);
                    Spark(px,py,0xffb3ce,power*dot.Alpha,3);
                }
            }
        }

        internal void Petals(World state)
        {
            Pond(state);
            Heron(state);
            Rainfall(state);
            Banks(state.Time,state.Wind);
            Blossoms(state);
            if (Options.Petals && seasons.Winter>.001 && state.Weather.Rain<.3) Snow(state);
            if (Options.Petals) Glints(state);
            var petals=state.Petals;
            double t=state.Time;
            for (int i = 0; Options.Petals && i < petals.Length; i++)
            {
                Petal p = petals[i];
                if (p.Life <= 0)
                    continue;
                double alpha = Clamp(p.Rest > 0 ? p.Rest : 1);
                int x = (int)(p.X * density) / scale, y = (int)p.Y / scale;
                int r = (int)p.Size / scale + 2;
                if (x < r || y < r || x >= width - r || y >= heightPixels - r)
                    continue;
                Spark(x * scale / density, y * scale, seasons.Petal, .42 * alpha, r * scale + 5);
                double cs = Math.Cos(p.Spin), sn = Math.Sin(p.Spin), thick = 1.05 + .53 * p.Size * Math.Abs(Math.Cos(p.Roll));
                double length = (p.Size + .6) / scale;
                thick /= scale;
                if (seasons.Autumn>.001) Lobes(x,y,cs,sn,length,alpha*seasons.Autumn,p.Pale);
                DrawPetal(x, y, r, cs, sn, length, thick, alpha, p.Pale);
            }

            if (!Options.Fireflies || painter.Night < .01 || state.Weather.Shelter >= 1)
                return;
            SummerLights(state);
            for (int i = 0; i < 92; i++)
            {
                double a = .48 * t + .37 * i;
                int x = (int)(380 + (i * 1327) % 2120 + 63 * Math.Sin(a) + 15 * Math.Cos(1.4 * a + i));
                int y = (int)(801 + 187 * Math.Sin(.7 * a + 1.24 * i) + 24 * Math.Sin(a + .8 * i));
                double glow = Math.Max(0, Math.Sin(1.27 * t + i * 3.94 + Math.Sin(a)));
                Scatter(state.Life, ref x, ref y, ref glow);
                Spark(x, y, i % 3 == 0 ? 0xffb075 : 0x8dfad7, glow * glow * (.88-.82*seasons.Winter) * painter.Night * (1 - state.Weather.Shelter), 9);
            }
        }
    }
}
