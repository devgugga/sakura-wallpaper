using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Sakura.Domain;
using Sakura.Application;
using Sakura.Rendering;

namespace Sakura.Tests
{
    internal static class Program
    {
        const int Seed = 7503;
        static readonly string DirectoryPath = AppDomain.CurrentDomain.BaseDirectory;
        static void Require(bool condition, string reason)
        {
            if (!condition)
                throw new InvalidOperationException(reason);
        }

        static void Locality()
        {
            Blossom[] anchors =
            {
                new Blossom(1797, 357),
                new Blossom(2020, 342)
            };
            var touched = new World(anchors, Seed);
            var control = new World(anchors, Seed);
            touched.TouchFlowers(1797, 357, 60, 0);
            Require(touched.Released == 1, "A fast swipe should detach a nearby petal.");
            for (int i = 0; i < 180; i++)
            {
                touched.Step();
                control.Step();
                double x, y, cx, cy;
                touched.Tree.Position(1, out x, out y);
                control.Tree.Position(1, out cx, out cy);
                Require(x == cx && y == cy && touched.Wind == control.Wind, "Touch moved a distant cluster.");
                touched.Tree.Position(0, out x, out y);
                control.Tree.Position(0, out cx, out cy);
                if (i == 2)
                    Require(Math.Abs(x - cx) > 1, "Near flowers did not move.");
                if (i == 179)
                    Require(Math.Abs(x - cx) < .01, "Touched flowers did not settle.");
            }
        }

        // Use the original direct sine as an independent reference. The CPU and
        // GPU renderers share the same phase calculation, so comparing them
        // alone cannot detect a phase error after a long session.
        static void PhaseParity()
        {
            foreach (double t in new[] { 0, World.StepSeconds, 3600.25, 86400, 604800.5 })
            {
                var gust = new WavePhase(1.23 * t * 1.78);
                var drift = new WavePhase(-1.4 * t);
                for (int j = 0; j < World.Height - World.Shore; j++)
                {
                    double phase = .27 * (j % 43) - .11 * (j % 33);
                    double expected = Math.Sin((1.23 * t + phase) * 1.78 + .23 * (j % 33));
                    double actual = gust.SineWith(new WavePhase(phase * 1.78 + .23 * (j % 33)));
                    Require(Math.Abs(expected - actual) < 1e-9, "Wind phase drifted.");
                    double wave = drift.SineWith(new WavePhase(.11 * j));
                    Require(Math.Abs(Math.Sin(.11 * j - 1.4 * t) - wave) < 1e-9, "Lake phase drifted.");
                }
            }
        }

        static void SurfaceEdges()
        {
            var water = new Surface();
            foreach (int x in new int[]
            {
                0,
                World.Width - 1
            }

            )
                foreach (int y in new int[]
                {
                    World.Shore,
                    World.Height - 1
                }

                )
                    water.Disturb(x, y, 2, true);
            for (int i = 0; i < water.Heights.Length; i += Surface.Stride)
                Require(water.Heights[i] == 0 && water.Heights[i + Surface.Stride - 1] == 0, "Wave crossed a guard cell.");
        }

        // Compare every cell, including the fixed boundary, against the
        // original indexed stencil as the two buffers exchange roles.
        static void WaveParity()
        {
            var world = new World(new[] { new Blossom(1700, 500) }, Seed);
            const int stride = Surface.Stride, rows = Surface.Rows;
            var previous = new float[stride * rows];
            for (int tick = 0; tick < 24; tick++)
            {
                int x = (tick & 1)==0 ? 0 : World.Width - 1;
                int y = (tick & 2)==0 ? World.Shore : World.Height - 1;
                world.Lake.Disturb(x, y, 1.3f, true);
                world.Lake.Disturb(1000 + tick, 1175, 2.2f, false);
                var h = world.Lake.Heights;
                for (int row=1; row<rows-1; row++)
                    for (int col=1; col<stride-1; col++)
                    {
                        int k = row*stride+col;
                        previous[k] = .998f * (1.952f * h[k] - .952f * previous[k] +
                            .395f * (h[k-1] + h[k+1] + h[k-stride] + h[k+stride] - 4 * h[k]));
                    }
                world.Step();
                for (int k=0; k<previous.Length; k++)
                    Require(world.Lake.Heights[k]==previous[k], "Wave stencil mismatch.");
                Array.Copy(h,previous,h.Length);
            }
        }

        static void Integration(Landscape art)
        {
            var world = new World(art.Anchors, Seed);
            var raster = new CpuRenderer(art, Seed);
            var app = new Wallpaper(world, raster);
            Require(raster.IsWater(700, 1200) && !raster.IsWater(1788, 1050), "Island mask mismatch.");
            app.MovePointer(740, 1200, 50, 0);
            app.Frame(1.0 / 15);
            Require(world.Time == 2 * World.StepSeconds, "Wrong time step.");
            int active = 0;
            foreach (float h in world.Lake.Heights)
                if (h != 0)
                    active++;
            Require(active > 1, "Ripples did not spread.");
            app.Frame(100);
            Require(world.Time < .26, "Unbounded catch-up after sleep.");
            Require(art.Anchors.Length > 5000, "Missing canopy.");
            var control = new World(art.Anchors, Seed);
            var touched = new World(art.Anchors, Seed);
            DateTime fixedTime = new DateTime(2026, 12, 26, 21, 25, 0, DateTimeKind.Utc);
            raster.SetTime(fixedTime);
            var target = art.Anchors[art.Anchors.Length / 2];
            touched.TouchFlowers((int)target.X, (int)target.Y, 17, 0);
            for (int i = 0; i < 3; i++)
            {
                control.Step();
                touched.Step();
            }

            raster.Draw(control);
            CheckShoreline(art, raster.Pixels);
            CheckOpenWater(raster);
            int[] baseline = (int[])raster.Pixels.Clone();
            raster.Draw(touched);
            int changed = 0;
            for (int y = 0; y < World.Shore / art.Scale; y++)
            {
                for (int x = 0; x < art.Width; x++)
                {
                    int k = y * art.Width + x;
                    if (baseline[k] == raster.Pixels[k])
                        continue;
                    double dx = x * art.Scale - target.X, dy = y * art.Scale - target.Y;
                    Require(dx * dx + dy * dy < 116 * 116, "Changed a pixel outside the brush.");
                    changed++;
                }
            }

            Require(changed > 0, "No visible response.");
            touched = new World(art.Anchors, Seed);
            control = new World(art.Anchors, Seed);
            touched.TouchFlowers(1770, 891, 130, 5);
            touched.Step();
            control.Step();
            raster.Draw(control);
            Array.Copy(raster.Pixels, baseline, baseline.Length);
            raster.Draw(touched);
            for (int i = 0; i < baseline.Length; i++)
                Require(baseline[i] == raster.Pixels[i], "Trunk swipe disturbed the scene.");
            Console.WriteLine("Passed {0}px, {1} flowers, {2} local pixels changed", art.Width, art.Anchors.Length, changed);
        }

        static void Year(Landscape art)
        {
            var state=new World(art.Anchors,Seed);
            var scene=new CpuRenderer(art,Seed);
            var time=new DateTime(2026,12,24,1,28,0,DateTimeKind.Utc);
            int[] spring=null;
            for (int i=0;i<4;i++)
            {
                scene.Options.Season=Season.Auto;
                var date=new DateTime(2027,new[]{10,1,4,7}[i],16,15,0,0,DateTimeKind.Utc);
                if (i==2) date=date.AddHours(-12);
                scene.SetTime(time,true,date);
                scene.Draw(state);
                var actual=(int[])scene.Pixels.Clone();
                scene.Options.Season=(Season)(i+1);
                scene.SetTime(time);
                scene.Draw(state);
                int sky=0,lake=0;
                if (i==0) spring=actual;
                for(int k=0;k<actual.Length;k++)
                {
                    Require(actual[k]==scene.Pixels[k],"Wrong southern calendar phase.");
                    if (spring[k]==actual[k]) continue;
                    if (k/art.Width<500/art.Scale) sky++;
                    if (k/art.Width>1100/art.Scale) lake++;
                }
                Require(i==0 || (sky>10000 && lake>10000),"Season did not reach the landscape.");
            }
            Console.WriteLine("Four calendar peaks, manual seasons, sky and lake passed.");
        }

        static void EcosystemMemory(Landscape art)
        {
            var world = new World(art.Anchors, Seed);
            var life = world.Life;
            var renderer = new CpuRenderer(art, Seed);
            var app = new Wallpaper(world, renderer);
            var time = new DateTime(2026, 12, 24, 1, 28, 0, DateTimeKind.Utc);
            renderer.Options.Season = Season.Spring;
            renderer.SetTime(time, true);
            renderer.Configure(world);
            double bud = life.Buds[0];
            bool flying = false, rested = false;
            for (int i = 0; i < 300; i++)
            {
                world.Step();
                Insect b = life.Butterflies[0];
                if (!b.Perched) flying = true;
                if (flying && b.Perched)
                {
                    double x, y;
                    life.Site(b.Site, out x, out y);
                    Require(Math.Abs(x - b.X) + Math.Abs(y - b.Y) < .001, "Missed moving perch.");
                    rested = true;
                }
            }
            Require(rested && life.Buds[0] != bud, "No pollination cycle.");

            world = new World(art.Anchors, Seed);
            life = world.Life;
            renderer.Options.Season = Season.Autumn;
            renderer.SetTime(time, true);
            renderer.Configure(world);
            world.Petals[0] = new Petal { X = 1500, Y = 1199, Landing = 1200, Vy = 100, Life = 10, Size = 5 };
            world.Step();
            Require(world.Hits == 1 && life.Water[0].Life > 20 && world.Petals[0].Life == 0, "Landing handoff.");
            double before = life.Water[0].X;
            world.Lake.Disturb(1492, 1200, 2, false);
            world.Step();
            Require(life.Water[0].Vx < -4, "Wave slope ignored.");
            for (int i = 0; i < 180; i++) world.Step();
            Require(life.Water[0].Life > 0 && life.Water[0].X != before, "Drift expired too soon.");
            world.Replant(art.Anchors);
            Require(life == world.Life && life.Water[0].Life > 0, "Lost drift on replant.");
            for (int i = 0; i < 1200; i++) world.Step();
            Require(life.Bank[0].Life > 0, "No leaves caught by island.");

            renderer.Options.Season = Season.Summer;
            renderer.SetTime(time, true);
            renderer.Configure(world);
            app = new Wallpaper(world, renderer);
            Koi fish = life.School[0];
            life.Water[0] = new Drift { X = fish.X + 22, Y = fish.Y, Life = 12, Size = 4 };
            world.Step();
            Require(life.Water[0].Vx > 0 && life.School[0].X != fish.X, "School did not stir leaf.");
            app.MovePointer((int)fish.X - 40, (int)fish.Y, 48, 1);
            Require(life.Influence(fish.X, fish.Y, 160) > .8, "Missing pointer impulse.");
            for (int i = 0; i < 240; i++) world.Step();
            Require(life.Pulse == 0 && life.Dragonflies[0].X != 232, "Pointer decay or insect motion.");

            renderer.Options.Season = Season.Winter;
            renderer.SetTime(time, true);
            renderer.Configure(world);
            for (int i = 0; i < 900; i++) world.Step();
            double px, py;
            life.Site(0, out px, out py);
            double snow = life.Snow[0], ice = life.Ice[28];
            app.MovePointer((int)px, (int)py, 52, 2);
            app.MovePointer((int)life.IceX(28), life.IceY(28), 52, 2);
            Require(life.Powder[0].Life > 0 && life.Snow[0] < snow * .2 && life.Ice[28] < ice * .3, "No thaw.");
            for (int i = 0; i < 300; i++) world.Step();
            Require(life.Powder[0].Life <= 0 && life.Snow[0] > .2 && life.Ice[28] > .26, "Frost failed to return.");
            Console.WriteLine("Seasonal memory, perching, drift, school, touch and frost passed.");
        }

        static int LitPixels(Landscape art, int[] dark, int[] lit, int x, int y, int w, int h)
        {
            int count = 0;
            for (int row = y / art.Scale; row < (y + h) / art.Scale; row++)
                for (int column = x / art.Scale; column < (x + w) / art.Scale; column++)
                {
                    int i = row * art.Width + column;
                    if ((lit[i] & 255) - (dark[i] & 255) > 12) count++;
                }
            return count * art.Scale * art.Scale;
        }

        static void Lightning(Landscape art, CpuRenderer scene, World world)
        {
            // Hold simulation time fixed. The two draws differ only by the pulse.
            scene.Options.Reduced = true;
            scene.Draw(world);
            var dark = (int[])scene.Pixels.Clone();
            scene.Options.Reduced = false;
            scene.Draw(world);
            int x = world.Weather.StrikeX;
            int crown = LitPixels(art, dark, scene.Pixels, 1330, 120, 790, 470);
            int trunk = LitPixels(art, dark, scene.Pixels, 1690, 710, 210, 220);
            int peaks = LitPixels(art, dark, scene.Pixels, 225, 475, 990, 380);
            int lake = LitPixels(art, dark, scene.Pixels, x - 120, 1070, 240, 360);
            Console.WriteLine("Lit area in world pixels: crown {0}, trunk {1}, mountains {2}, lake {3}.",
                crown, trunk, peaks, lake);
            Require(crown > 10000 && trunk > 1000 && peaks > 18000 && lake > 2000,
                "Lightning failed to reach a material.");
            scene.Options.Reduced = true;
            scene.Draw(world);
            for (int i = 0; i < dark.Length; i++)
                Require(dark[i] == scene.Pixels[i], "Flash leaked into the cached scene.");
            scene.Options.Reduced = false;
        }

        static void WeatherCycle(Landscape art)
        {
            var scene = new CpuRenderer(art,Seed);
            scene.Options.Season=Season.Autumn;
            var midnight=new DateTime(2026,12,24,1,28,0,DateTimeKind.Utc);
            scene.SetTime(midnight,true);
            var world=new World(art.Anchors, Seed);
            scene.Configure(world);
            for (int i=0; i<220; i++) world.Step();
            Require(world.Life.Strikes==1 && world.Weather.Count==0, "Autumn fishing or offline default failed.");
            scene.Draw(world);
            int feathers=0;
            for(int row=975/art.Scale; row<1030/art.Scale; row++)
                for(int x=1250/art.Scale; x<1325/art.Scale; x++)
                    if ((scene.Pixels[row*art.Width+x] & 255)>150) feathers++;
            Require(feathers>15,"The shoreline obscured the night heron.");
            scene.Options.Weather=WeatherMode.Storm;
            scene.Configure(world);
            bool fork=false;
            for (int i=0; i<240; i++)
            {
                world.Step();
                if (!fork && world.Weather.Flash > .54)
                {
                    Lightning(art, scene, world);
                    fork = true;
                }
            }
            Require(world.Life.Fishing==0 && fork && world.Weather.Impacts>2000, "Storm did not reach shore.");
            Require(world.Weather.Shelter==1 && world.Weather.Wetness>.6 && world.Weather.Count<=920, "Rain budget.");
            scene.Options.Weather=WeatherMode.Clear;
            scene.Configure(world);
            for(int i=0; i<480; i++) world.Step();
            Require(world.Weather.Count==0 && world.Weather.Wetness>.1 && world.Life.Fishing==1, "Lost rain memory.");
            scene.Options.Reduced=true;
            scene.Options.Weather=WeatherMode.Storm;
            scene.Configure(world);
            for(int i=0; i<200; i++)
            {
                world.Step();
                Require(world.Weather.Flash==0,"Reduced motion lightning.");
            }
            Console.WriteLine("Heron, rainfall, shelter, lightning and runoff passed.");
        }

        static void AtmosphereCycle(Landscape art)
        {
            var world = new World(art.Anchors, Seed);
            var a = world.Air;
            a.Altitude = 19;
            a.Migration = 1;
            for (int i = 0; i < 30; i++) world.Step();
            Require(a.Mist == 0 && a.Shafts == 0 && a.Bow == 0, "Dry air produced rain effects.");
            var tour = new Preferences();
            StormTour.Start(tour, world);
            Require(tour.Fps == 30 && tour.Weather == WeatherMode.Storm && tour.Season == Season.Spring,
                "Storm preview settings.");
            for (int i = 0; i < 160; i++) world.Step();
            Require(a.Moisture > .95 && a.Shafts == 0 && a.Count == 0, "Storm shelter.");
            world.Weather.Target = new Conditions();
            for (int i = 0; i < 250; i++) world.Step();
            Require(a.Mist > .1 && a.Shafts > .75 && a.Bow > .6 && a.Count == 9, "Missing clearing.");
            // Look for both shallow glides and independent downstrokes
            // while a single flight passes the camera.
            bool gliding = false, flapping = false;
            for (int tick = 0; tick < 110; tick++)
            {
                world.Step();
                foreach (var bird in a.Flock)
                {
                    gliding |= bird.Stroke == .24;
                    flapping |= bird.Stroke < -.5;
                    Require(bird.Size > .6 && bird.Size <= 1 && Math.Abs(bird.Stroke) <= 1,
                        "Invalid flock pose.");
                }
            }
            Require(gliding && flapping, "The flock lost its beat and glide cycle.");
            a.Altitude = 68;
            for (int i = 0; i < 300; i++) world.Step();
            Require(a.Bow < .02 && a.Shafts > .5, "Rainbow under a high sun.");
            a.Altitude = -12;
            world.Weather.Reduced = true;
            double drift = a.Drift;
            for (int i = 0; i < 220; i++) world.Step();
            Require(a.Shafts < .01 && a.Mist > .05 && a.Count == 0 && drift == a.Drift, "Night mist or motion.");
            a.Altitude = 50;
            for (int i = 0; i < 4500; i++) world.Step();
            Require(a.Moisture < .001 && a.Mist < .01 && a.Shafts < .01, "Reservoir did not dry.");
            var chart = new StarChart();
            DateTime utc = new DateTime(2026,10,14,3,0,0,DateTimeKind.Utc);
            chart.Project(utc,-23.55,-46.63);
            int x = chart.Visible[0].X;
            Require(chart.Count > 100 && chart.Count < 220, "Local horizon.");
            chart.Project(utc.AddHours(1),-23.55,-46.63);
            Require(chart.Visible[0].X != x, "Sidereal time.");
            int shifted = chart.Visible[0].X;
            chart.Project(utc,-23.55,-46.63+15.04107);
            Require(Math.Abs(shifted-chart.Visible[0].X) <= 1, "Longitude sign.");
        }

        static void WeatherInput()
        {
            const string json=@"{""current"":{""time"":1798375500,""interval"":900,""weather_code"":95,
                ""precipitation"":1.5,""cloud_cover"":92,""wind_speed_10m"":36,
                ""wind_direction_10m"":90,""wind_gusts_10m"":64}}";
            using (var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
            {
                var result=WeatherFeed.Parse(input);
                Require(result.Fresh(result.Utc.AddMinutes(18)) && !result.Fresh(result.Utc.AddHours(2)) &&
                    result.Millimeters==6 && result.Conditions.Thunder && result.Conditions.Wind<0,"Forecast conversion.");
            }
            bool rejected=false;
            using (var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json.Replace("92","192"))))
                try { WeatherFeed.Parse(input); }
                catch (InvalidDataException) { rejected=true; }
            Require(rejected,"Invalid cloud cover accepted.");
            var feed=new WeatherFeed();
            Require(feed.Poll(new Preferences(),DateTime.UtcNow)==null && !feed.Loading, "Unrequested network call.");
        }

        static void Stress(Landscape art)
        {
            var state = new World(art.Anchors, Seed);
            var raster = new CpuRenderer(art, Seed);
            var app = new Wallpaper(state, raster);
            Random rng = new Random(987);
            double lastGlint=state.GlintTime;
            int glints=0;
            for (int i = 0; i < 18000; i++)
            {
                if (i % 4500 == 0)
                {
                    raster.Options.Season = (Season)(1 + i / 4500);
                    raster.Options.Weather = i==4500 || i==9000 ? WeatherMode.Storm : WeatherMode.Clear;
                    raster.SetTime(DateTime.UtcNow, true);
                    raster.Configure(state);
                }
                if (i % 2 == 0)
                    app.MovePointer(rng.Next(World.Width), rng.Next(World.Height), rng.Next(-200, 200), rng.Next(-200, 200));
                int hits=state.Hits;
                state.Step();
                if (lastGlint!=state.GlintTime)
                {
                    Require(state.Hits>hits && state.GlintTime==state.Time, "Accent without impact.");
                    Require(glints==0 || state.Time-lastGlint>=105, "Repeated accent too soon.");
                    lastGlint=state.GlintTime;
                    glints++;
                }
                if (i % 60 == 0)
                    raster.Draw(state);
            }

            Require(glints>=2 && glints<=6, "Unexpected accent frequency.");
            Require(state.Hits > 0 && state.Hits <= state.Released, "Petal accounting failed.");
            foreach (float h in state.Lake.Heights)
                Require(Math.Abs(h) < 100, "Unstable surface.");
            Console.WriteLine("10 simulated minutes, {0} petals, {1} impacts", state.Released, state.Hits);
        }

        static void Benchmark(Landscape art)
        {
            var world = new World(art.Anchors, Seed);
            var raster = new CpuRenderer(art, Seed);
            var app = new Wallpaper(world, raster);
            for (int i = 0; i < 90; i++)
                app.Frame(1.0 / 15);
            var timer = new Stopwatch();
            int before = GC.CollectionCount(0);
            timer.Start();
            for (int i = 0; i < 240; i++)
                app.Frame(1.0 / 15);
            timer.Stop();
            Console.WriteLine("{0}px simulation and render, {1:F2} ms/frame, {2} gen 0 collections", art.Width, timer.Elapsed.TotalMilliseconds / 240, GC.CollectionCount(0) - before);
            if (art.Scale != 1)
                return;
            using (var image = new Bitmap(art.Width, art.Height, PixelFormat.Format32bppRgb))
            {
                var bits = image.LockBits(new Rectangle(0, 0, art.Width, art.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(raster.Pixels, 0, bits.Scan0, raster.Pixels.Length);
                image.UnlockBits(bits);
                image.Save(Path.Combine(DirectoryPath, "sample.png"), ImageFormat.Png);
            }
        }

        static void Displays()
        {
            var left = new DisplayArea(-1920, 772, 1920, 1080);
            var right = new DisplayArea(0, 0, 3840, 2160);
            Require(DisplayLayout.Horizontal(new[] { right, left }), "Offset displays rejected.");
            Require(!DisplayLayout.Horizontal(new[] { right }), "Span requires two screens.");
            Require(!DisplayLayout.Horizontal(new[] { right, new DisplayArea(0, 2160, 1920, 1080) }), "Stacked displays accepted.");
            Require(!DisplayLayout.Horizontal(new[] { right, new DisplayArea(-1080, 0, 1080, 1920) }), "Portrait span accepted.");
            var edges = DisplayLayout.Edges(new[] { left, right });
            Require(DisplayLayout.Stretch(new[] {left,right})==2, "Disk aspect correction failed.");
            Require(edges[0]==0 && edges[1]==1280 && edges[2]==2560, "DPI-dependent split.");
            Require(DisplayLayout.MapX(edges,0,1919,1920)==1279 && DisplayLayout.MapX(edges,1,0,3840)==1280,
                "Pointer crossed a gap.");
            Require(DisplayLayout.MapX(null,0,960,1920)==DisplayLayout.MapX(null,1,1920,3840),
                "Mirrored pointers disagree.");
            edges = DisplayLayout.Edges(new[] {left, right, new DisplayArea(3840, 100, 3440, 1440)});
            Require(edges[3]==World.Width && edges[2]-edges[1]<edges[3]-edges[2] &&
                (edges[1]&1)==0 && (edges[2]&1)==0, "Ultrawide or Eco edges invalid.");
            string dir = Path.Combine(DirectoryPath, "layout-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Require(Preferences.Load(dir).Mode==DisplayMode.Single, "Unexpected layout default.");
                foreach (DisplayMode mode in Enum.GetValues(typeof(DisplayMode)))
                {
                    new Preferences { Mode=mode, Season=Season.Winter, Weather=WeatherMode.Rain, Region=new WeatherRegion(-23.5532, -46.6325), X=-1920, Y=772, Language="fr" }.Save(dir);
                    var saved = Preferences.Load(dir);
                    Require(saved.Region.North==-236 && saved.Region.East==-466 && saved.Weather==WeatherMode.Rain && saved.Mode==mode && saved.Season==Season.Winter && saved.X==-1920 && saved.Y==772 && saved.Language=="fr",
                        "Display preferences lost.");
                }
                string ini=Path.Combine(dir,"Sakura.ini");
                using (var previous=File.Open(ini,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete))
                {
                    for (int i=0; i<40; i++)
                    {
                        var changed=new Preferences { Night=i%2==0, Fps=i%2==0 ? 30 : 15 };
                        changed.Save(dir);
                        var actual=Preferences.Load(dir);
                        Require(actual.Night==changed.Night && actual.Fps==changed.Fps, "Lost a rapid change.");
                    }
                    using (var text=new StreamReader(previous))
                        Require(text.ReadToEnd().Contains("mode=2"), "Old reader saw a partial write.");
                }
                using (File.Open(ini, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    bool blocked=false;
                    try { new Preferences { Fps=24 }.Save(dir); }
                    catch (IOException) { blocked=true; }
                    Require(blocked && Preferences.Load(dir).Fps==15 && Directory.GetFiles(dir).Length==1,
                        "Failed save changed settings or leaked temporary files.");
                }
                File.WriteAllText(ini,"weather=1\nregion=-236,-466");
                var legacy=Preferences.Load(dir);
                Require(legacy.Weather==WeatherMode.Live && legacy.Region.North==-236 && legacy.Region.East==-466 &&
                    legacy.Region.City=="" && !legacy.Region.Manual,"Legacy region lost.");
                var utc=new DateTime(2026,12,24,17,0,0,DateTimeKind.Utc);
                new Preferences { Night=true, Region=new WeatherRegion(35.69,139.69,"Tokyo","Tokyo · JP","Tokyo Standard Time",true) }.Save(dir);
                var tokyo=Preferences.Load(dir);
                Require(tokyo.Region.Manual && tokyo.Region.City=="Tokyo" && tokyo.Region.Area=="Tokyo · JP" &&
                    tokyo.Calendar(utc)==new DateTime(2026,12,25,2,0,0) && tokyo.SkyTime(utc)==utc.AddHours(20),
                    "Selected city or local night lost.");
                File.WriteAllText(ini,"mode=999\nseason=999\nweather=999\nregion=40,1881");
                Require(Preferences.Load(dir).Region==null && Preferences.Load(dir).Weather==WeatherMode.Clear,"Invalid weather settings.");
                Require(Preferences.Load(dir).Season==Season.Auto,"Invalid season accepted.");
                Require(Preferences.Load(dir).Mode==DisplayMode.Single, "Invalid layout accepted.");
            }
            finally
            {
                File.Delete(Path.Combine(dir,"Sakura.ini"));
                Directory.Delete(dir);
            }
            Console.WriteLine("Display layout, seam, pointer and persistence checks passed.");
        }

        static void CheckOutputs(Landscape art)
        {
            var row = new[] { new DisplayArea(-1920,0,1920,1080), new DisplayArea(0,0,3440,1440) };
            int[] splits = DisplayLayout.Edges(row);
            var span = new Landscape(Path.Combine(DirectoryPath,"Sakura.bin"), art.Scale==2, DisplayLayout.Stretch(row));
            foreach (int[] edges in new int[][] { null, splits })
            using (var left = new System.Windows.Forms.Form())
            using (var right = new System.Windows.Forms.Form())
            using (var whole = new System.Windows.Forms.Form())
            {
                var scene = edges == null ? art : span;
                var world = new World(scene.Anchors, Seed);
                Require(scene.Density == (edges == null ? 1 : 2), "Wrong panoramic sampling density.");
                using (var gpu = new GpuRenderer(scene, Seed, new[] { left.Handle, right.Handle }, edges))
                using (var baseline = new GpuRenderer(scene, Seed, whole.Handle))
                {
                    // Render an independent, unsplit reference. Reading back the
                    // panorama from the same pair of buffers would hide seam bugs.
                    var time = new DateTime(2026, 12, 24, 14, 28, 0, DateTimeKind.Utc);
                    gpu.Options.Weather = baseline.Options.Weather = WeatherMode.Storm;
                    gpu.SetTime(time, true);
                    gpu.Configure(world);
                    for (int i = 0; world.Weather.Flash < .54 && i < 130; i++) world.Step();
                    Require(world.Weather.Flash >= .54, "No flash for display comparison.");
                    foreach (int steps in new[] { 0, 45, 4, 72, 240 })
                    {
                        if (steps == 72)
                        {
                            gpu.Options.Weather = baseline.Options.Weather = WeatherMode.Clear;
                            time = time.AddHours(-4);
                            gpu.SetTime(time, true);
                            gpu.Configure(world);
                        }
                        if (steps == 4) world.TouchFlowers(1788, 410, 95, 35);
                        for (int i = 0; i < steps; i++) world.Step();
                        if (steps > 0) Require(world.Weather.Flash == 0, "Flash still active.");
                        // Force a full restore in the reference only. The split
                        // buffers must clear the flash and then follow the wind.
                        baseline.SetTime(time, true);
                        baseline.Draw(world);
                        gpu.Draw(world);
                        var reference = baseline.ReadBack();
                        for (int i = 0; i < 2; i++)
                        {
                            var pixels = gpu.ReadDisplay(i);
                            int offset = edges == null ? 0 : edges[i] * scene.Density / art.Scale;
                            int width = edges == null ? art.Width : (edges[i+1] - edges[i]) * scene.Density / art.Scale;
                            Require(pixels.Length == width * art.Height, "Incorrect output size.");
                            for (int y = 0; y < art.Height; y++)
                                for (int x = 0; x < width; x++)
                                    if (pixels[y*width+x] != reference[y*scene.Width+offset+x])
                                        throw new Exception("Output differs from full redraw at " + (x + offset) + ", " + y);
                        }
                        gpu.Present();
                    }
                }
            }
            Console.WriteLine("{0}px GPU duplicate and span matched full redraws through flash and wind.", art.Width);
        }

        static void CheckOpenWater(SceneRenderer scene)
        {
            // The left third has lights on the far bank, but no island.
            for (int y = World.Shore + 1; y <= World.Shore + 3; y++)
                for (int x = 0; x < World.Width / 3; x++)
                    Require(scene.IsWater(x, y), "Distant lights leaked into the water mask.");
        }

        static void CheckShoreline(Landscape art, int[] pixels)
        {
            // Both renderers used to agree on the same broken cell-wide mask.
            // Scan the entire strip, including odd columns in wide scenes.
            int end = World.Ground / art.Scale * art.Width;
            for (int i = World.Shore / art.Scale * art.Width; i < end; i++)
                if ((pixels[i] & 0xffffff) == 0)
                    throw new Exception("Unpainted shoreline at " + i % art.Width + ", " + i / art.Width);
        }

        static void CompareGpu(Landscape art)
        {
            var world = new World(art.Anchors, Seed);
            var cpu = new CpuRenderer(art, Seed);
            using (var window = new System.Windows.Forms.Form())
            using (var gpu = new GpuRenderer(art, Seed, window.Handle))
            {
                for (int y = World.Shore; y < World.Ground; y++)
                    for (int x = 0; x < World.Width; x++)
                        Require(cpu.IsWater(x, y) == gpu.IsWater(x, y), "GPU island mask mismatch.");

                var date = new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc);
                CheckOpenWater(cpu);
                CheckOpenWater(gpu);
                // Low light and the two transitions exercise disk and glyph edges across bands.
                foreach (double hour in new[] { 1, 7.9, 8.3, 9, 15, 21, 21.85, 22.2, 10.1, 10.2 })
                {
                    for (int i = 0; i < 370; i++) world.Step();
                    world.TouchFlowers(1830, 410, 100, 40);
                    world.Lake.Disturb(1510, 1210, 2, true);
                    world.Step();
                    if (hour==21.85)
                    {
                        for (int i=0; world.GlintTime<0 && i<3600; i++) world.Step();
                        Require(world.GlintTime>=0, "No qualifying impact.");
                        for (int i=0; i<45; i++) world.Step();
                    }
                    cpu.Options.Season=gpu.Options.Season=hour==1 ? Season.Autumn : hour==7.9 ? Season.Spring :
                        hour==15 ? Season.Autumn : hour==21 ? Season.Winter :
                        hour==22.2 ? Season.Summer : Season.Auto;
                    cpu.Options.Weather=gpu.Options.Weather=hour==15 ? WeatherMode.Drizzle :
                        hour==22.2 || hour==21 ? WeatherMode.Storm : WeatherMode.Clear;
                    cpu.SetTime(date.AddHours(hour), true);
                    gpu.SetTime(date.AddHours(hour), true);
                    cpu.Configure(world);
                    for (int i = 0; i < (hour==22.2 || hour==1 ? 107 : 45); i++) world.Step();
                    if (hour==22.2) Require(world.Weather.Flash>.35, "No flash for GPU parity.");
                    if (hour==8.3)
                    {
                        DateTime next = date.AddHours(hour).AddSeconds(15);
                        cpu.SetTime(next, true);
                        gpu.SetTime(next);
                        for (int i=0; i<36; i++) gpu.Draw(world);
                    }
                    // Exercise the first and last packed wave cells, including
                    // the boundary between individual and paired lake scanlines.
                    foreach (int y in new[] { World.Shore, World.Ground, World.Height - 1 })
                    {
                        world.Lake.Disturb(0, y, 1.5f, true);
                        world.Lake.Disturb(World.Width - 1, y, 1.5f, true);
                    }
                    cpu.Draw(world);
                    gpu.Draw(world);
                    int[] actual = gpu.ReadBack();
                    CheckShoreline(art, cpu.Pixels);
                    CheckShoreline(art, actual);
                    long total = 0;
                    int peak = 0, changed = 0;
                    for (int i = 0; i < actual.Length; i++)
                    {
                        int delta = 0;
                        for (int c = 0; c < 24; c += 8)
                        {
                            int error = Math.Abs(((actual[i] >> c) & 255) - ((cpu.Pixels[i] >> c) & 255));
                            total += error;
                            delta = Math.Max(delta, error);
                        }
                        peak = Math.Max(peak, delta);
                        if (delta > 4) changed++;
                    }
                    double mean = total / (3.0 * actual.Length);
                    Console.WriteLine("{0}px {1} UTC GPU mean error {2:F4}/255, peak {3}, >4 on {4} pixels",
                        art.Width, hour, mean, peak, changed);
                    Require(mean < .1 && changed < actual.Length / 10000, "GPU differs from CPU reference.");
                    gpu.Present();
                }
            }
        }

        static void ArrivalHandoff(Landscape art)
        {
            var reveal = new Arrival(art.Anchors);
            var desktop = new Arrival(art.Anchors);
            for (int i = -90; i <= 83; i++) reveal.Advance(i / 30.0);
            desktop.Advance(83 / 30.0);
            Require(reveal.World.Time == desktop.World.Time, "Transition time mismatch.");
            var a = reveal.World.Lake.Heights;
            var b = desktop.World.Lake.Heights;
            for (int i = 0; i < a.Length; i++)
                Require(a[i] == b[i], "Wave changed during the handoff.");

            var impact = new Arrival(art.Anchors);
            impact.Advance(0);
            var control = new World(art.Anchors, Arrival.Seed);
            for (int i = 0; i < 271; i++) control.Step();
            impact.Advance(.04);
            int cell = (1 + (Arrival.Y - World.Shore) / 3) * Surface.Stride + 1 + Arrival.X / 8;
            Require(impact.World.Lake.Heights[cell] != control.Lake.Heights[cell], "Missing arrival wave.");
            Console.WriteLine("Opening ripple and deterministic desktop handoff passed.");
        }

        static void Languages()
        {
            Require(Ui.Tags.Length==7 && Ui.Names.Length==Ui.Tags.Length, "Language list mismatch.");
            Require(Ui.Normalize("pt-PT")=="pt-BR" && Ui.Normalize("zh-CN")=="zh-Hans" &&
                Ui.Normalize("es-MX")=="es" && Ui.Normalize("unknown")=="en", "Locale fallback failed.");
            foreach (string tag in Ui.Tags)
            {
                Ui.LanguageTag=tag;
                for (int i=0; i<=4; i++)
                    Require(!string.IsNullOrWhiteSpace(Ui.WeatherName(i)) && !string.IsNullOrWhiteSpace(Ui.SeasonName(i)), "Season name missing.");
                foreach (var entry in typeof(Ui).GetProperties())
                    Require(!string.IsNullOrWhiteSpace((string)entry.GetValue(null,null)), "Translation missing.");
            }
            Ui.LanguageTag=Ui.Default;
            Console.WriteLine("All seven language catalogs and locale fallbacks passed.");
        }

        static void FirstFrameGate()
        {
            long id = DateTime.UtcNow.Ticks;
            using (var gate = new RevealGate(id))
            {
                RevealGate.Presented(id - 1);
                Require(gate.Fade(10, 8.65) == 0, "A stale signal exposed the desktop.");
                RevealGate.Presented(id);
                Require(gate.Fade(10.1, 8.65) == 0, "A late frame skipped the crossfade.");
                double mid = gate.Fade(10.35, 8.65);
                Require(mid > 0 && mid < 1 && gate.Fade(10.6, 8.65) == 1, "Incomplete crossfade.");
            }
            using (var gate = new RevealGate(id + 1))
            {
                RevealGate.Presented(id + 1);
                Require(gate.Fade(7.5, 8.65) == 0 && gate.Fade(8.2, 8.65) == 0,
                    "An early frame shortened the camera pullback.");
                Require(gate.Fade(8.7, 8.65) == 1, "Early ready signal lost.");
            }
            Console.WriteLine("First-frame gate passed for early, late and stale signals.");
        }

        static void Astronomy()
        {
            // USNO primary phases in UTC. Check intermediate quarters as well
            // as the extrema, where brightness changes very slowly.
            DateTime start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            var newMoon = Ephemeris.SaoPaulo(start.AddDays(8).AddMinutes(52));
            var first = Ephemeris.SaoPaulo(start.AddDays(16).AddMinutes(342));
            var full = Ephemeris.SaoPaulo(start.AddDays(23).AddMinutes(88));
            var last = Ephemeris.SaoPaulo(start.AddDays(29).AddMinutes(1139));
            Require(newMoon.Illuminated < .001 && full.Illuminated > .999, "Lunar extremes.");
            Require(first.Waxing && !last.Waxing && Math.Abs(first.Illuminated - .5) < .01 && Math.Abs(last.Illuminated - .5) < .01, "Lunar quarters.");
            // 26 Dec 2026, Sao Paulo. Local 05:19 and 18:54 are UTC-03.
            foreach (int minute in new int[]
            {
                499,
                1314
            }

            )
            {
                var sun = Ephemeris.SaoPaulo(start.AddDays(25).AddMinutes(minute));
                Require(Math.Abs(sun.Altitude + .833) < .43, "Solar crossing outside two-minute tolerance.");
            }

            var tour = new DayTour(start.AddDays(25.5));
            Require(Math.Abs((tour.Sunrise - start.AddDays(25)).TotalMinutes - 499) < 2, "Dawn timing");
            Require(Math.Abs((tour.Sunset - start.AddDays(25)).TotalMinutes - 1314) < 2, "Dusk timing");
            for (int i = 1; i <= DayTour.Duration * 15; i++)
                Require(tour.At(i / 15.0) > tour.At((i - 1) / 15.0), "A tour reversed time.");
            Console.WriteLine("Solar crossings and all four lunar phases passed.");
        }

        static int Main(string[] args)
        {
            try
            {
                Displays();
                Languages();
                FirstFrameGate();
                Astronomy();
                Locality();
                WeatherInput();
                SurfaceEdges();
                PhaseParity();
                WaveParity();
                foreach (bool eco in new bool[]
                {
                    false,
                    true
                }

                )
                {
                    var art = new Landscape(Path.Combine(DirectoryPath, "Sakura.bin"), eco);
                    Integration(art);
                    Year(art);
                    EcosystemMemory(art);
                    WeatherCycle(art);
                    AtmosphereCycle(art);
                    ArrivalHandoff(art);
                    if (Array.IndexOf(args, "--gpu") >= 0)
                    {
                        CompareGpu(art);
                        CompareGpu(new Landscape(Path.Combine(DirectoryPath,"Sakura.bin"), art.Scale==2, 2));
                        CheckOutputs(art);
                    }
                    if (Array.IndexOf(args, "--stress") >= 0)
                        Stress(art);
                    if (Array.IndexOf(args, "--benchmark") >= 0)
                        Benchmark(art);
                }

                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }
}
