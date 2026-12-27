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
        static CpuRenderer renderer;
        static Landscape landscape;
        static bool closed, preview, dirty, raised, paused, testing;
        static Native.Rect work;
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
            hwnd = Native.CreateWindowEx(ex, info.name, "Sakura    ·    Space to pause    ·    Esc to close", style, origin.x, origin.y, w, h, host, Z, info.inst, Z);
            if (hwnd == Z)
            {
                int error = Marshal.GetLastWin32Error();
                throw new Exception("Não foi possível abrir a janela. Win32 " + error + " — " + new System.ComponentModel.Win32Exception(error).Message);
            }

            if (raised && !Native.SetLayeredWindowAttributes(hwnd, 0, 255, 2))
                throw new Exception("Camada indisponível.");
            if (testing)
                return;
            if (!preview)
                Blit();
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

        static bool Covered()
        {
            if (preview)
                return Native.IsIconic(hwnd);
            IntPtr desktop = Native.OpenInputDesktop(0, false, 1);
            if (desktop == Z)
                return true;
            Native.CloseDesktop(desktop);
            IntPtr top = Native.GetForegroundWindow();
            Native.Rect r;
            if (top == Z || top == shell || top == host || top == view || top == hwnd || Native.IsIconic(top) || !Native.GetWindowRect(top, out r))
                return false;
            return r.l <= work.l + 2 && r.t <= work.t + 2 && r.r >= work.r - 2 && r.b >= work.b - 2;
        }

        static int lastX = -1, lastY;
        static void Pointer()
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
                    wallpaper.MovePointer(x, y, dx, dy);
            }

            lastX = x;
            lastY = y;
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
                fixed (int* bytes = renderer.Pixels)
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
            int seed = Guid.NewGuid().GetHashCode();
            landscape = new Landscape(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sakura.bin"), eco);
            renderer = new CpuRenderer(landscape, seed);
            var world = new World(landscape.Anchors, seed);
            for (int i = 0; i < 180; i++)
                world.Step();
            wallpaper = new Wallpaper(world, renderer);
            bmi = new Native.BitmapInfo
            {
                size = 40,
                width = landscape.Width,
                height = -landscape.Height,
                planes = 1,
                bits = 32
            };
            wallpaper.Frame(0);
            Create();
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

                if (hidden || paused)
                {
                    last = now;
                    next = now;
                    lastX = -1;
                    if (!hidden && dirty)
                    {
                        Blit();
                        dirty = false;
                    }

                    Native.MsgWaitForMultipleObjectsEx(0, Z, 450, 0x4ff, 4);
                    continue;
                }

                if (now >= next)
                {
                    if (!testing)
                        Pointer();
                    if (testing)
                        wallpaper.MovePointer(1750, frames % 2 == 0 ? 510 : 1200, 130, 14);
                    wallpaper.Frame(now - last);
                    last = now;
                    frames++;
                    Blit();
                    dirty = false;
                    next = Math.Max(next + 1.0 / Wallpaper.FramesPerSecond, now + .015);
                }

                int ms = Math.Max(1, (int)((next - clock.Elapsed.TotalSeconds) * 1000));
                Native.MsgWaitForMultipleObjectsEx(0, Z, (uint)ms, 0x4ff, 4);
            }

            if (testing && frames < 10)
                throw new Exception("Window test failed.");
        }

        static int Main(string[] args)
        {
            string mode = args.Length == 0 ? "" : args[0];
            bool eco = mode == "--eco" || (args.Length == 2 && args[1] == "--eco");
            testing = mode == "--check";
            preview = mode == "--preview" || testing;
            try
            {
                Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
                if (args.Length > 2 || (args.Length == 2 && !(preview && eco)) || (!preview && mode != "--eco" && mode != "" && mode != "--stop"))
                    return 2;
                bool owner;
                using (EventWaitHandle exit = new EventWaitHandle(false, EventResetMode.ManualReset, preview ? null : StopName, out owner))
                {
                    if (!owner || mode == "--stop")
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
                if (hwnd != Z && Native.IsWindow(hwnd))
                    Native.DestroyWindow(hwnd);
            }
        }
    }
}
