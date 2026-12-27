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
            var target = art.Anchors[art.Anchors.Length / 2];
            touched.TouchFlowers((int)target.X, (int)target.Y, 17, 0);
            for (int i = 0; i < 3; i++)
            {
                control.Step();
                touched.Step();
            }

            raster.Draw(control);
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

        static void Stress(Landscape art)
        {
            var state = new World(art.Anchors, Seed);
            var raster = new CpuRenderer(art, Seed);
            var app = new Wallpaper(state, raster);
            Random rng = new Random(987);
            for (int i = 0; i < 18000; i++)
            {
                if (i % 2 == 0)
                    app.MovePointer(rng.Next(World.Width), rng.Next(World.Height), rng.Next(-200, 200), rng.Next(-200, 200));
                state.Step();
                if (i % 60 == 0)
                    raster.Draw(state);
            }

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

        static int Main(string[] args)
        {
            try
            {
                Locality();
                SurfaceEdges();
                foreach (bool eco in new bool[]
                {
                    false,
                    true
                }

                )
                {
                    var art = new Landscape(Path.Combine(DirectoryPath, "Sakura.bin"), eco);
                    Integration(art);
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
