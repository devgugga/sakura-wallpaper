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
        const string StopName = @"Local\Sakura.MoonlitBloom.Exit.v1";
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

        static void Create()
        {
            screenW = Native.GetSystemMetrics(0);
            screenH = Native.GetSystemMetrics(1);
            Native.SystemParametersInfo(48, 0, out work, 0);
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
            Native.Point origin = new Native.Point();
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
            wallpaper.Frame(0);
            if (testing)
                return;
            if (!preview)
                Present();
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

        static void Present()
        {
            if (gpu != null)
            {
                try { gpu.Present(); }
                catch (ExternalException)
                {
                    if (testing) throw;
                    // Device removal or driver reset. Preserve the running world.
                    UseCpu();
                    wallpaper.Frame(0);
                }
            }
            if (gpu == null) Blit();
            // A read-only diagnostic for sampling cadence without logging each frame.
            presented++;
            Native.SetProp(hwnd, FrameProperty, (IntPtr)(gpu == null ? -presented : presented));
        }

        static unsafe void Blit()
        {
            Native.Rect rect;
            if (!Native.GetClientRect(hwnd, out rect) || rect.r < 1 || rect.b < 1)
                return;
            IntPtr dc = Native.GetDC(hwnd);
            if (dc == Z)
                return;
            try
            {
                fixed (int* bytes = ((CpuRenderer)renderer).Pixels)
                {
                    int lines = Native.StretchDIBits(dc, 0, 0, rect.r, rect.b, 0, 0, landscape.Width, landscape.Height, (IntPtr)bytes, ref bmi, 0, 0xcc0020);
                    if (testing && lines < 1)
                        throw new Exception("GDI blit failed.");
                }
            }
            finally
            {
                Native.ReleaseDC(hwnd, dc);
            }
        }

        static void Run(EventWaitHandle exit, bool eco)
        {
            seed = Guid.NewGuid().GetHashCode();
            landscape = new Landscape(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sakura.bin"), eco);
            world = new World(landscape.Anchors, seed);
            for (int i = 0; i < 180; i++)
                world.Step();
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
            Stopwatch clock = Stopwatch.StartNew();
            double last = 0, next = 0, check = 0;
            int frames = 0;
            bool hidden = false;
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
                if (now >= check)
                {
                    if (!Native.IsWindow(hwnd) || (!preview && !Native.IsWindow(host)))
                        break;
                    hidden = Covered();
                    check = now + .65;
                }

                if (refresh)
                {
                    renderer.SetTime(overrideUtc ?? DateTime.UtcNow, true);
                    dirty = true;
                    refresh = false;
                }

                if (hidden || paused)
                {
                    last = now;
                    next = now;
                    lastX = -1;
                    if (!hidden && dirty)
                    {
                        wallpaper.Frame(0);
                        Present();
                        dirty = false;
                    }

                    Native.MsgWaitForMultipleObjectsEx(0, Z, 450, 0x4ff, 4);
                    continue;
                }

                if (now >= next)
                {
                    if (!testing)
                        Pointer(now);
                    if (tour != null)
                    {
                        tourSeconds += Math.Min(.18, now - last);
                        overrideUtc = tour.At(tourSeconds);
                        renderer.SetTime(overrideUtc.Value, true);
                        if (tourSeconds >= DayTour.Duration)
                            tour = null;
                    }
                    else if (!overrideUtc.HasValue)
                        renderer.SetTime(DateTime.UtcNow);
                    if (testing)
                        wallpaper.MovePointer(1750, frames % 2 == 0 ? 510 : 1200, 130, 14);
                    wallpaper.Frame(now - last);
                    last = now;
                    frames++;
                    Present();
                    dirty = false;
                    int rate = preview || now < interactiveUntil ? Wallpaper.FramesPerSecond : IdleFramesPerSecond;
                    next = Math.Max(next + 1.0 / rate, now + .015);
                }

                int ms = Math.Max(1, (int)((next - clock.Elapsed.TotalSeconds) * 1000));
                Native.MsgWaitForMultipleObjectsEx(0, Z, (uint)ms, 0x4ff, 4);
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
                    default: return 2;
                }
            }
            if ((stop && args.Length != 1) || (preview && testing)) return 2;
            preview |= testing;
            try
            {
                Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
                bool owner;
                using (EventWaitHandle exit = new EventWaitHandle(false, EventResetMode.ManualReset, preview ? null : StopName, out owner))
                {
                    if (!owner || stop)
                    {
                        exit.Set();
                        return 0;
                    }

                    if (!preview)
                        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
                    Run(exit, eco);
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
