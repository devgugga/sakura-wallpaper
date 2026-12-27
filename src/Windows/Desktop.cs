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
    // One borderless child of the desktop. No startup entry or wallpaper setting is changed.
    internal static class Desktop
    {
        const string StopName = Preferences.Stop;
        static readonly string directory = AppDomain.CurrentDomain.BaseDirectory;
        static Preferences settings;
        static EventWaitHandle changed;
        static long impactTicks;
        static Tray tray;
        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();
        [DllImport("gdi32.dll")]
        static extern bool GdiFlush();
        static Arrival arrival;
        static Native.Point origin;
        static bool applying;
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
        static Native.Rect work;
        static DateTime? overrideUtc;
        static double interactiveUntil;
        static bool refresh;
        const int IdleFramesPerSecond = 8;
        // Preview controls never change the system clock or the live desktop.
        static DayTour tour;
        static double tourSeconds;
        static bool PreviewTime(int key)
        {
            var instant = overrideUtc ?? DateTime.UtcNow;
            DateTime localDay = instant.AddHours(-3).Date;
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

        static int screenW, screenH;
        static void Detect()
        {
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

        static void SelectDisplay()
        {
            var info = new Native.Display { Size = Marshal.SizeOf(typeof(Native.Display)) };
            var target = new Native.Point { x = settings.X, y = settings.Y };
            if (!Native.GetMonitorInfo(Native.MonitorFromPoint(target, 1), ref info))
                throw new InvalidOperationException("Monitor indisponível.");
            screenW = info.Bounds.r - info.Bounds.l;
            screenH = info.Bounds.b - info.Bounds.t;
            work = info.Work;
            origin = new Native.Point { x = info.Bounds.l, y = info.Bounds.t };
        }

        static void Create()
        {
            SelectDisplay();
            if (!preview)
            {
                Detect();
                if (host == Z)
                    throw new Exception("O Windows não disponibilizou a camada atrás dos ícones. Use a prévia.");
            }

            Native.ClassInfo info = new Native.ClassInfo
            {
                name = "MoonlitSakuraWindow",
                proc = proc,
                inst = Native.GetModuleHandle(null),
                cursor = Native.LoadCursor(Z, (IntPtr)32512)
            };
            if (Native.RegisterClass(ref info) == 0)
                throw new Exception("Falha ao registrar a janela.");
            uint ex = preview ? 0u : 0x08000080u | (raised ? 0x80000u : 0u);
            uint style = preview ? 0x00ca0000u : 0x40000000u;
            int w = preview ? Math.Min(1280, screenW * 3 / 4) : screenW, h = preview ? w * 9 / 16 + 38 : screenH;
            if (preview)
            {
                origin.x = (screenW - w) / 2;
                origin.y = (screenH - h) / 2;
            }
            else if (!Native.ScreenToClient(host, ref origin))
                throw new Exception("Falha ao identificar o monitor.");
            hwnd = Native.CreateWindowEx(ex, info.name, "Sakura    ·    T  ciclo    ·    1–4  cenas    ·    ← →  10 min    ·    ↑ ↓  dia    ·    Home  agora    ·    Esc  fechar", style, origin.x, origin.y, w, h, host, Z, info.inst, Z);
            if (hwnd == Z)
            {
                int error = Marshal.GetLastWin32Error();
                throw new Exception("Não foi possível abrir a janela. Win32 " + error + " — " + new System.ComponentModel.Win32Exception(error).Message);
            }

            if (raised && !Native.SetLayeredWindowAttributes(hwnd, 0, 255, 2))
                throw new Exception("Camada indisponível.");
            InitializeRenderer();
            Configure();
            if (arrival != null)
            {
                arrival.Advance((DateTime.UtcNow.Ticks - impactTicks) / (double)TimeSpan.TicksPerSecond);
                arrival = null;
            }
            if (testing)
                return;
            if (!preview)
                Render(0);
            if (preview)
                Native.ShowWindow(hwnd, 5);
            else if (!Native.SetWindowPos(hwnd, raised ? view : Z, origin.x, origin.y, w, h, 0x50))
                throw new Exception("Não foi possível posicionar a cena atrás dos ícones.");
        }

        static IntPtr Window(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == 2 || m == 16 || (m == 256 && w == (IntPtr)27))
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
                closed = true;
            return Native.DefWindowProc(h, m, w, l);
        }

        static bool FillsWorkArea(IntPtr window)
        {
            Native.Rect rect;
            if (window == Z || window == shell || window == host || window == view || window == hwnd || window == Native.GetAncestor(view, 2) || Native.IsIconic(window) || !Native.GetWindowRect(window, out rect))
                return false;
            return rect.l <= work.l + 2 && rect.t <= work.t + 2 && rect.r >= work.r - 2 && rect.b >= work.b - 2;
        }

        static bool Covered()
        {
            if (preview)
                return Native.IsIconic(hwnd);
            IntPtr desktop = Native.OpenInputDesktop(0, false, 1);
            if (desktop == Z)
                return true;
            Native.CloseDesktop(desktop);
            if (FillsWorkArea(Native.GetForegroundWindow()))
                return true;
            // A maximized window on the primary screen may no longer have focus
            // when the user is working on another display.
            var center = new Native.Point
            {
                x = (work.l + work.r) / 2,
                y = (work.t + work.b) / 2
            };
            return FillsWorkArea(Native.GetAncestor(Native.WindowFromPoint(center), 2));
        }

        static int lastX = -1, lastY;
        static void Pointer(double now)
        {
            Native.Point q;
            Native.Rect r;
            if (!Native.GetCursorPos(out q) || !Native.GetClientRect(hwnd, out r) || r.r <= 0 || r.b <= 0)
            {
                lastX = -1;
                return;
            }

            IntPtr hit = Native.WindowFromPoint(q);
            if (hit != hwnd && (preview || Native.GetAncestor(hit, 2) != Native.GetAncestor(view, 2)))
            {
                lastX = -1;
                return;
            }

            if (!Native.ScreenToClient(hwnd, ref q) || q.x < 0 || q.y < 0 || q.x >= r.r || q.y >= r.b)
            {
                lastX = -1;
                return;
            }

            int x = q.x * 2560 / r.r, y = q.y * 1440 / r.b;
            if (lastX >= 0)
            {
                int dx = x - lastX, dy = y - lastY;
                if (dx * dx + dy * dy > 4)
                {
                    interactiveUntil = now + 2.5;
                    wallpaper.MovePointer(x, y, dx, dy);
                }
            }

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
            if (overrideUtc.HasValue) renderer.SetTime(overrideUtc.Value, true);
            wallpaper = new Wallpaper(world, renderer);
        }

        static void InitializeRenderer()
        {
            if (!forceCpu)
            {
                try
                {
                    gpu = new GpuRenderer(landscape, seed, hwnd);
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
            refresh = settings.Night;
        }

        static void Reload()
        {
            var previous = settings;
            settings = Preferences.Load(directory);
            if (previous.X != settings.X || previous.Y != settings.Y)
            {
                SelectDisplay();
                if (!Native.ScreenToClient(host, ref origin) ||
                    !Native.SetWindowPos(hwnd, raised ? view : Z, origin.x, origin.y, screenW, screenH, 0x50))
                    throw new InvalidOperationException("Não foi possível mover a cena.");
            }
            if (previous.Eco != settings.Eco)
            {
                if (gpu != null) gpu.Dispose();
                gpu = null;
                landscape = new Landscape(Path.Combine(directory, "Sakura.bin"), settings.Eco);
                bmi.width = landscape.Width;
                bmi.height = -landscape.Height;
                InitializeRenderer();
            }
            Configure();
            refresh = true;
            lastX = -1;
        }

        static bool Render(double elapsed)
        {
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
            if (!overrideUtc.HasValue)
            {
                try { renderer.SetTime(DateTime.UtcNow); }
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
            Native.Rect rect;
            if (!Native.GetClientRect(hwnd, out rect) || rect.r < 1 || rect.b < 1)
                return false;
            IntPtr dc = Native.GetDC(hwnd);
            if (dc == Z)
                return false;
            try
            {
                fixed (int* bytes = ((CpuRenderer)renderer).Pixels)
                {
                    int lines = Native.StretchDIBits(dc, 0, 0, rect.r, rect.b, 0, 0, landscape.Width, landscape.Height, (IntPtr)bytes, ref bmi, 0, 0xcc0020);
                    if (testing && lines < 1)
                        throw new Exception("GDI blit failed.");
                    return lines > 0;
                }
            }
            finally
            {
                Native.ReleaseDC(hwnd, dc);
            }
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
            seed = impactTicks == 0 ? Guid.NewGuid().GetHashCode() : Arrival.Seed;
            landscape = new Landscape(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sakura.bin"), eco);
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
            if (testing) PreviewTime(51);
            if (!preview || testing)
            {
                tray = new Tray(directory, delegate { closed = true; });
                tray.Register(testing);
            }
            // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, SYNCHRONIZE | TIMER_MODIFY_STATE
            timer = Native.CreateWaitableTimerEx(Z, Z, 2, 0x100002);
            Stopwatch clock = Stopwatch.StartNew();
            double next = 0, check = 0, interval = 0;
            int frames = 0;
            bool hidden = false;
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
                if (!preview && changed.WaitOne(0))
                {
                    Reload();
                    eco = settings.Eco;
                    check = next = interval = 0;
                }
                if (now >= check)
                {
                    if (!Native.IsWindow(hwnd) || (!preview && !Native.IsWindow(host)))
                        break;
                    hidden = now >= coverAfter && Covered();
                    check = now + (hidden ? .22 : .65);
                }

                if (hidden || paused || (tray != null && tray.Frozen))
                {
                    interval = 0;
                    next = now;
                    lastX = -1;
                    if (!hidden && (dirty || refresh))
                    {
                        Render(0);
                        dirty = false;
                    }

                    Native.MsgWaitForMultipleObjectsEx(0, Z, hidden ? 225u : 450u, 0x4ff, 4);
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
                        Pointer(now);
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
                    // Keep Detailed smooth while the primary screen is visible,
                    // including when another monitor owns the cursor or focus.
                    bool smooth = preview || (gpu != null && !eco) || now < interactiveUntil;
                    int rate = smooth ? settings.Fps : IdleFramesPerSecond;
                    interval = 1.0 / rate;
                    next += interval;
                }

                WaitForFrame(next - clock.Elapsed.TotalSeconds);
            }

            if (testing && frames < 10)
                throw new Exception("Window test failed.");
        }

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
                    case "--preview": preview = true; break;
                    case "--stop": stop = true; break;
                    case "--apply": applying = true; break;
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
                    settings = preview ? new Preferences() : Preferences.Load(directory);
                    settings.Eco |= eco;
                    Run(exit, settings.Eco);
                }

                return 0;
            }
            catch (Exception ex)
            {
                if (testing)
                    Console.Error.WriteLine(ex);
                else
                    Native.MessageBox(Z, ex.Message, "Sakura", 16);
                return 1;
            }
            finally
            {
                if (tray != null) tray.Dispose();
                if (timer != Z) Native.CloseHandle(timer);
                if (gpu != null) gpu.Dispose();
                if (hwnd != Z && Native.IsWindow(hwnd))
                {
                    Native.RemoveProp(hwnd, FrameProperty);
                    Native.DestroyWindow(hwnd);
                }
            }
        }
    }
}
