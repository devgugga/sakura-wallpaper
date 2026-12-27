using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Sakura.Domain;
using Sakura.Application;
using Sakura.Rendering;

namespace Sakura.Windows
{
    // One simulation and one render thread drive every active desktop output.
    internal static class Desktop
    {
        const string StopName = Preferences.Stop;
        static readonly string directory = AppDomain.CurrentDomain.BaseDirectory;
        static Preferences settings;
        static EventWaitHandle changed;
        static readonly WeatherFeed forecast = new WeatherFeed();
        static DateTime weatherCheck;
        static long impactTicks;
        static Tray tray;
        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();
        [DllImport("gdi32.dll")]
        static extern bool GdiFlush();
        static Arrival arrival;
        static Outputs outputs;
        static bool displaysChanged, testLayouts;
        static bool applying, login;
        static readonly IntPtr Z = IntPtr.Zero;
        static readonly Native.WndProc proc = Window;
        static Native.BitmapInfo bmi;
        static IntPtr hwnd, host, view, shell;
        static Wallpaper wallpaper;
        static SceneRenderer renderer;
        static GpuRenderer gpu;
        static World world;
        static int seed, presented;
        static bool forceCpu;
        const string FrameProperty = "Sakura.PresentedFrames";
        static Landscape landscape;
        static bool closed, preview, dirty, raised, paused, testing;
        static DateTime? overrideUtc;
        static bool refresh;
        // Preview controls never change the system clock or the live desktop.
        static DayTour tour;
        static bool stormPreview;
        static double clearAt;
        static double tourSeconds;
        static bool PreviewTime(int key)
        {
            var instant = overrideUtc ?? DateTime.UtcNow;
            DateTime localDay = instant.AddHours(-3).Date;
            if (key == 65)
            {
                tour = null;
                StormTour.Start(settings, world);
                overrideUtc = StormTour.Morning;
                clearAt = world.Time + StormTour.BreakFrame * World.StepSeconds;
                paused = false;
                refresh = true;
                return true;
            }
            if (key == 84 || key == 36)
            {
                clearAt = 0;
                settings.Season = Season.Auto;
                settings.Weather = WeatherMode.Clear;
            }
            if (key == 84)
            {
                tour = new DayTour(instant);
                tourSeconds = 0;
                paused = false;
                return true;
            }

            if ((key >= 49 && key <= 52) || (key >= 36 && key <= 40))
                tour = null;
            switch (key)
            {
                case 49:
                    instant = new DayTour(instant).Sunrise.AddMinutes(37);
                    break;
                case 50:
                    instant = localDay.AddHours(15);
                    break;
                case 51:
                    instant = new DayTour(instant).Sunset.AddMinutes(-37);
                    break;
                case 52:
                    instant = localDay.AddHours(25);
                    break;
                case 37:
                    instant = instant.AddMinutes(-10);
                    break;
                case 39:
                    instant = instant.AddMinutes(10);
                    break;
                case 38:
                    instant = instant.AddDays(1);
                    break;
                case 40:
                    instant = instant.AddDays(-1);
                    break;
                case 36:
                    overrideUtc = null;
                    refresh = true;
                    return true;
                default:
                    return false;
            }

            overrideUtc = instant;
            refresh = true;
            return true;
        }

        static void Detect()
        {
            host = view = Z;
            raised = false;
            shell = Native.FindWindow("Progman", null);
            if (shell == Z)
                return;
            // Ask Explorer for a wallpaper layer. Support both the newer layered
            // DefView layout and the older top-level WorkerW arrangement.
            IntPtr result;
            Native.SendMessageTimeout(shell, 0x052c, (IntPtr)13, (IntPtr)1, 2, 1000, out result);
            view = Native.FindWindowEx(shell, Z, "SHELLDLL_DefView", null);
            raised = view != Z && ((Native.GetWindowLong(shell, -20) & 0x200000) != 0 || (Native.GetWindowLong(view, -20) & 0x80000) != 0);
            if (raised)
            {
                host = shell;
                return;
            }

            IntPtr item = Z;
            for (int n = 0; n < 2048; n++)
            {
                item = Native.FindWindowEx(Z, item, null, null);
                if (item == Z)
                    break;
                view = Native.FindWindowEx(item, Z, "SHELLDLL_DefView", null);
                if (view == Z)
                    continue;
                host = Native.FindWindowEx(Z, item, "WorkerW", null);
                if (host != Z && Native.FindWindowEx(host, Z, "SHELLDLL_DefView", null) != Z)
                    host = Z;
                break;
            }
        }

        static void PrepareWindows()
        {
            if (!preview)
            {
                var wait=Stopwatch.StartNew();
                while (true)
                {
                    Detect();
                    if (host!=Z || !login || wait.Elapsed.TotalSeconds>=30) break;
                    // Explorer may still be building WorkerW at logon.
                    Thread.Sleep(250);
                }
                if (host == Z) throw new Exception(Ui.LayerError);
            }
            outputs = new Outputs(preview, testing, host, view, raised, proc);
            outputs.Arrange(settings);
            hwnd = outputs.Handles[0];
        }

        static void Create()
        {
            InitializeRenderer();
            Configure();
            if (arrival != null)
            {
                renderer.SetTime(overrideUtc ?? DateTime.UtcNow, true);
                renderer.Configure(world);
                world.Weather.Settle(settings.Forecast);
                arrival.Advance((DateTime.UtcNow.Ticks - impactTicks) / (double)TimeSpan.TicksPerSecond);
                arrival = null;
            }
            if (testing)
                return;
            if (!preview)
                Render(0);
            outputs.Show();
        }

        static bool leaveFullScreen;
        static void ToggleFullScreen()
        {
            leaveFullScreen = false;
            bool leaving = outputs.FullScreen;
            if (!leaving)
            {
                try { outputs.EnterFullScreen(tray.Owner); }
                catch (InvalidOperationException ex)
                {
                    if (testing) throw;
                    Notice.Error(ex.Message);
                    return;
                }
            }
            if (gpu != null) gpu.Dispose();
            gpu = null;
            if (leaving) outputs.LeaveFullScreen();
            InitializeRenderer();
            Configure();
            lastX = -1;
            Render(0);
            outputs.Show();
        }

        static IntPtr Window(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (outputs != null && outputs.FullScreen)
            {
                if (m == 16 || m == 0x205 || (m == 256 && w == (IntPtr)27))
                {
                    leaveFullScreen = true;
                    return Z;
                }
                if (m == 28 && w == Z) leaveFullScreen = true;
                if (m == 132) return (IntPtr)1;
                if (m == 256 && w == (IntPtr)32) return Z;
            }
            if ((m == 2 && h == hwnd) || m == 16 || (m == 256 && w == (IntPtr)27))
            {
                closed = true;
                return Z;
            }

            if (preview && m == 256 && PreviewTime((int)w))
                return Z;
            if (m == 256 && w == (IntPtr)32)
            {
                paused = !paused;
                return Z;
            }

            if (m == 15)
            {
                Native.ValidateRect(h, Z);
                dirty = true;
                return Z;
            }

            if (m == 20)
                return (IntPtr)1;
            if (m == 132 && !preview)
                return (IntPtr)(-1);
            if (m == 126 && !preview)
                displaysChanged = true;
            return Native.DefWindowProc(h, m, w, l);
        }

        static int lastX = -1, lastY, lastDisplay = -1;
        static void Pointer()
        {
            int x, y;
            int display = outputs.Pointer(out x, out y);
            // A boundary crossing must never become a swipe across the world.
            if (display >= 0 && display == lastDisplay && lastX >= 0)
            {
                int dx = x - lastX, dy = y - lastY;
                if (dx * dx + dy * dy > 4)
                {
                    wallpaper.MovePointer(x, y, dx, dy);
                }
            }

            lastDisplay = display;
            lastX = x;
            lastY = y;
        }

        static void UseCpu()
        {
            if (gpu != null)
            {
                gpu.Dispose();
                gpu = null;
            }
            renderer = new CpuRenderer(landscape, seed);
            renderer.Options = settings;
            renderer.SetTime(overrideUtc ?? DateTime.UtcNow);
            wallpaper = new Wallpaper(world, renderer);
        }

        static void InitializeRenderer()
        {
            if (!forceCpu)
            {
                try
                {
                    gpu = new GpuRenderer(landscape, seed, outputs.Handles, outputs.Edges);
                    renderer = gpu;
                    wallpaper = new Wallpaper(world, renderer);
                    return;
                }
                catch (Exception ex)
                {
                    if (testing || !(ex is ExternalException || ex is NotSupportedException ||
                        ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                        ex is ArgumentException))
                        throw;
                    Trace.WriteLine(ex);
                }
            }
            UseCpu();
        }

        static void Configure()
        {
            renderer.Options = settings;
            overrideUtc = settings.Night ? (DateTime?)settings.SkyTime(DateTime.UtcNow) : null;
            refresh = true;
        }

        static void Reload(Preferences next)
        {
            bool layout = displaysChanged || settings.Mode != next.Mode ||
                settings.X != next.X || settings.Y != next.Y;
            bool quality = settings.Eco != next.Eco;
            bool lighting = settings.Night != next.Night || settings.Season != next.Season ||
                (settings.Region == null ? "" : settings.Region.ZoneId) != (next.Region == null ? "" : next.Region.ZoneId) ||
                settings.Weather != next.Weather || settings.Latitude != next.Latitude || settings.Longitude != next.Longitude;
            weatherCheck = DateTime.MinValue;
            settings = next;
            displaysChanged = false;
            Ui.LanguageTag = settings.Language;
            if (layout || quality)
            {
                if (gpu != null) gpu.Dispose();
                gpu = null;
                if (layout)
                {
                    outputs.Arrange(settings);
                    hwnd = outputs.Handles[0];
                }
                bool reshape = landscape.Stretch != outputs.Stretch;
                if (quality || reshape)
                {
                    landscape = new Landscape(Path.Combine(directory, "Sakura.bin"), settings.Eco, outputs.Stretch);
                    if (reshape) world.Replant(landscape.Anchors);
                    bmi.width = landscape.Width;
                    bmi.height = -landscape.Height;
                }
                InitializeRenderer();
            }
            if (layout || quality || lighting)
            {
                Configure();
                refresh = true;
            }
            else
            {
                renderer.Options = settings;
                dirty = true;
            }
            lastX = -1;
            if (layout)
            {
                Render(0);
                outputs.Show();
            }
        }

        static bool Render(double elapsed)
        {
            var now = DateTime.UtcNow;
            if (!testing && now >= weatherCheck)
            {
                Report report = forecast.Poll(settings, now);
                if (report != settings.Current)
                {
                    settings.Current = report;
                    refresh = true;
                }
                weatherCheck = now.AddSeconds(1);
            }
            bool submitted = false;
            try
            {
                if (refresh)
                    renderer.SetTime(overrideUtc ?? DateTime.UtcNow, true);
                wallpaper.Frame(elapsed);
                if (gpu != null) submitted = gpu.Present();
            }
            catch (ExternalException)
            {
                if (testing || gpu == null) throw;
                // Both texture mapping and presentation can report device loss.
                // Repaint the current state without advancing the simulation twice.
                UseCpu();
                wallpaper.Frame(0);
            }
            refresh = false;
            if (gpu == null) submitted = Blit();
            // A read-only diagnostic for sampling cadence without logging each frame.
            presented++;
            Native.SetProp(hwnd, FrameProperty, (IntPtr)(gpu == null ? -presented : presented));

            // Repaint the cached sky in the slack after presentation. Preview
            // scrubbing still updates immediately, before the requested frame.
            if (!overrideUtc.HasValue || (!preview && settings.Night))
            {
                try
                {
                    if (settings.Night) overrideUtc=settings.SkyTime(DateTime.UtcNow);
                    renderer.SetTime(overrideUtc ?? DateTime.UtcNow);
                }
                catch (ExternalException)
                {
                    if (testing || gpu == null) throw;
                    UseCpu();
                }
            }
            return submitted;
        }

        static unsafe bool Blit()
        {
            bool submitted = false;
            fixed (int* bytes = ((CpuRenderer)renderer).Pixels)
            {
                for (int i = 0; i < outputs.Handles.Length; i++)
                {
                    IntPtr handle = outputs.Handles[i];
                    Native.Rect rect;
                    if (!Native.GetClientRect(handle, out rect) || rect.r < 1 || rect.b < 1) continue;
                    IntPtr dc = Native.GetDC(handle);
                    if (dc == Z) continue;
                    try
                    {
                        int[] edges = outputs.Edges;
                        int left = edges == null ? 0 : edges[i] * landscape.Density / landscape.Scale;
                        int right = edges == null ? landscape.Width : edges[i+1] * landscape.Density / landscape.Scale;
                        int lines = Native.StretchDIBits(dc, 0, 0, rect.r, rect.b, left, 0,
                            right - left, landscape.Height, (IntPtr)bytes, ref bmi, 0, 0xcc0020);
                        if (testing && lines < 1) throw new Exception("GDI blit failed.");
                        submitted |= lines > 0;
                    }
                    finally { Native.ReleaseDC(handle, dc); }
                }
            }
            return submitted;
        }

        // A one-shot deadline can wake this thread without changing the system
        // timer period. Window messages interrupt the wait, including close.
        static unsafe void WaitForFrame(double seconds)
        {
            if (seconds <= 0) return;
            long due = -Math.Max(1L, (long)(seconds * TimeSpan.TicksPerSecond));
            uint timeout = (uint)Math.Ceiling(seconds * 1000);
            IntPtr handle = timer;
            if (handle != Z && Native.SetWaitableTimer(handle, ref due, 0, Z, Z, false))
            {
                if (Native.MsgWaitForMultipleObjectsEx(1, (IntPtr)(&handle), timeout + 16, 0x4ff, 4) != uint.MaxValue)
                    return;
            }
            Native.MsgWaitForMultipleObjectsEx(0, Z, timeout, 0x4ff, 4);
        }

        static IntPtr timer;
        static void Run(EventWaitHandle exit, bool eco)
        {
            seed = impactTicks == 0 && !stormPreview ? Guid.NewGuid().GetHashCode() : Arrival.Seed;
            if (testLayouts) settings.Mode = DisplayMode.Duplicate;
            PrepareWindows();
            landscape = new Landscape(Path.Combine(directory, "Sakura.bin"), eco, outputs.Stretch);
            if (impactTicks != 0)
            {
                arrival = new Arrival(landscape.Anchors);
                world = arrival.World;
            }
            else
            {
                world = new World(landscape.Anchors, seed);
                for (int i = 0; i < 180; i++) world.Step();
            }
            bmi = new Native.BitmapInfo
            {
                size = 40,
                width = landscape.Width,
                height = -landscape.Height,
                planes = 1,
                bits = 32
            };
            Create();
            if (stormPreview) PreviewTime(65);
            if (testLayouts && outputs.Handles.Length < 2) throw new Exception("Duplicate outputs missing.");
            if (testing)
            {
                PreviewTime(testLayouts ? 51 : 65);
                if (!testLayouts) clearAt = world.Time + .45;
            }
            if (!preview || testing)
            {
                tray = new Tray(directory, delegate { closed = true; }, delegate { displaysChanged = true; });
                tray.Register(testing);
            }
            // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, SYNCHRONIZE | TIMER_MODIFY_STATE
            timer = Native.CreateWaitableTimerEx(Z, Z, 2, 0x100002);
            Stopwatch clock = Stopwatch.StartNew();
            double next = 0, check = 0, interval = 0;
            int frames = 0;
            bool hidden = false, checkedFullScreen = false;
            bool opening = impactTicks != 0 && (!preview || testing);
            // Studio's fullscreen overlay is temporary. It must not suppress
            // presentation before Explorer has a frame ready for the reveal.
            double coverAfter = opening ? 6 : 0;
            while (!closed && !exit.WaitOne(0))
            {
                Native.Msg msg;
                while (Native.PeekMessage(out msg, Z, 0, 0, 1))
                {
                    Native.DispatchMessage(ref msg);
                    if (closed)
                        break;
                }

                if (closed)
                    break;
                double now = clock.Elapsed.TotalSeconds;
                if (testing && now >= 2)
                    break;
                if (testLayouts && !checkedFullScreen && frames == 1)
                {
                    checkedFullScreen = true;
                    var current = world;
                    ToggleFullScreen();
                    if (!outputs.FullScreen || current != world) throw new Exception("Full screen lost the world.");
                    Window(outputs.Handles[0], 256, (IntPtr)27, Z);
                    if (!leaveFullScreen || closed) throw new Exception("Escape did not dismiss full screen.");
                }
                if (testLayouts && outputs.FullScreen && leaveFullScreen)
                {
                    ToggleFullScreen();
                    if (outputs.FullScreen || hwnd != outputs.Handles[0]) throw new Exception("Desktop restore failed.");
                }
                if (testLayouts && now > .55 && settings.Mode == DisplayMode.Duplicate)
                {
                    Reload(new Preferences { Mode = DisplayMode.Span, Eco = eco });
                    if (outputs.Edges == null || outputs.Handles.Length < 2) throw new Exception("Span missing.");
                }
                if (testLayouts && now > 1.25 && settings.Mode == DisplayMode.Span)
                {
                    Reload(new Preferences { Eco = eco });
                    if (outputs.Edges != null || outputs.Handles.Length != 1) throw new Exception("Single output missing.");
                }
                bool reload = !preview && (changed.WaitOne(0) || displaysChanged);
                if (tray != null && (tray.FullScreenRequested || (outputs.FullScreen && (leaveFullScreen || reload))))
                {
                    tray.FullScreenRequested = false;
                    ToggleFullScreen();
                    check = next = interval = 0;
                }
                if (reload)
                {
                    Reload(Preferences.Load(directory));
                    eco = settings.Eco;
                    check = next = interval = 0;
                }
                if (now >= check)
                {
                    if (!Native.IsWindow(hwnd) || (!preview && !Native.IsWindow(host)))
                        break;
                    hidden = now >= coverAfter && outputs.Covered(shell);
                    check = now + (hidden ? .22 : .65);
                }

                if (hidden || paused || (!outputs.FullScreen && tray != null && tray.Frozen))
                {
                    interval = 0;
                    next = now;
                    lastX = -1;
                    if (!hidden && (dirty || refresh))
                    {
                        Render(0);
                        dirty = false;
                    }

                    Native.MsgWaitForMultipleObjectsEx(0, Z, hidden ? 225u : 120u, 0x4ff, 4);
                    continue;
                }

                if (now >= next)
                {
                    // Step on the scheduled timeline. Small wakeup jitter must
                    // never turn two physics steps into alternating one and three.
                    double late = now - next;
                    double elapsed = interval;
                    if (interval == 0 || late >= interval)
                    {
                        next = now;
                        if (interval > 0) elapsed += late;
                    }
                    if (!testing && settings.Touch)
                        Pointer();
                    if (clearAt > 0 && world.Time >= clearAt)
                    {
                        settings.Weather = WeatherMode.Clear;
                        clearAt = 0;
                        refresh = true;
                    }
                    if (tour != null)
                    {
                        tourSeconds += Math.Min(.18, elapsed);
                        overrideUtc = tour.At(tourSeconds);
                        refresh = true;
                        if (tourSeconds >= DayTour.Duration)
                            tour = null;
                    }
                    if (testing)
                        wallpaper.MovePointer(1750, frames % 2 == 0 ? 510 : 1200, 130, 14);
                    bool submitted = Render(elapsed);
                    if (opening && submitted && (gpu != null || GdiFlush()) && DwmFlush() >= 0)
                    {
                        RevealGate.Presented(impactTicks);
                        opening = false;
                    }
                    frames++;
                    dirty = false;
                    // Resolution and cadence are independent, including in Eco.
                    interval = 1.0 / settings.Fps;
                    next += interval;
                }

                WaitForFrame(next - clock.Elapsed.TotalSeconds);
            }

            if (testLayouts && settings.Mode != DisplayMode.Single) throw new Exception("Layout check incomplete.");
            if (testing && !testLayouts && (clearAt != 0 || world.Air.Moisture < .1))
                throw new Exception("Storm preview did not clear.");
            if (testing && frames < 10)
                throw new Exception("Window test failed.");
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool eco = false, stop = false;
            foreach (string arg in args)
            {
                switch (arg)
                {
                    case "--eco": eco = true; break;
                    case "--cpu": forceCpu = true; break;
                    case "--check": testing = true; break;
                    case "--check-layouts": testing = testLayouts = true; break;
                    case "--after-storm": preview = stormPreview = true; break;
                    case "--preview": preview = true; break;
                    case "--stop": stop = true; break;
                    case "--apply": applying = true; break;
                    case "--login": applying = login = true; break;
                    default:
                        if (!arg.StartsWith("--arrival=") || !long.TryParse(arg.Substring(10), out impactTicks) ||
                            impactTicks < 1 || impactTicks > DateTime.MaxValue.Ticks) return 2;
                        applying = true;
                        break;
                }
            }
            if ((stop && args.Length != 1) || (preview && testing)) return 2;
            preview |= testing;
            try
            {
                Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
                bool owner;
                using (changed = new EventWaitHandle(false, EventResetMode.AutoReset, preview ? null : Preferences.Changed))
                using (EventWaitHandle exit = new EventWaitHandle(false, EventResetMode.ManualReset, preview ? null : StopName, out owner))
                {
                    if (!owner || stop)
                    {
                        if (applying && !stop) changed.Set();
                        else exit.Set();
                        return 0;
                    }

                    if (!preview)
                        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
                    var saved = Preferences.Load(directory);
                    Ui.LanguageTag = saved.Language;
                    settings = preview ? new Preferences() : saved;
                    settings.Eco |= eco;
                    if (preview && !testing) settings.Reduced = saved.Reduced;
                    Run(exit, settings.Eco);
                }

                return 0;
            }
            catch (Exception ex)
            {
                if (testing)
                    Console.Error.WriteLine(ex);
                else
                    Notice.Error(ex.Message);
                return 1;
            }
            finally
            {
                if (tray != null) tray.Dispose();
                if (timer != Z) Native.CloseHandle(timer);
                if (gpu != null) gpu.Dispose();
                if (hwnd != Z && Native.IsWindow(hwnd)) Native.RemoveProp(hwnd, FrameProperty);
                if (outputs != null) outputs.Dispose();
            }
        }
    }
}
