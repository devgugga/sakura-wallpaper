using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Sakura.Application;
using Sakura.Domain;

namespace Sakura.Windows
{
    // Explorer owns the parent. Each monitor gets a child covering just its
    // physical bounds, even when the virtual desktop has gaps or a negative X.
    internal sealed class Outputs : IDisposable
    {
        static readonly IntPtr Z = IntPtr.Zero;
        public IntPtr[] Handles = new IntPtr[0];
        public int[] Edges;
        public double Stretch = 1;
        Native.Display[] displays;
        Native.Point[] origins;
        readonly bool preview, testing;
        readonly IntPtr host, view;
        readonly bool raised;
        const string ClassName = "MoonlitSakuraWindow";

        public Outputs(bool preview, bool testing, IntPtr host, IntPtr view, bool raised, Native.WndProc proc)
        {
            this.preview = preview;
            this.testing = testing;
            this.host = host;
            this.view = view;
            this.raised = raised;
            var info = new Native.ClassInfo { name = ClassName, proc = proc,
                inst = Native.GetModuleHandle(null), cursor = Native.LoadCursor(Z, (IntPtr)32512) };
            if (Native.RegisterClass(ref info) == 0) throw new Exception(Ui.WindowError);
        }

        static Native.Display Inspect(IntPtr monitor)
        {
            var info = new Native.Display { Size = Marshal.SizeOf(typeof(Native.Display)) };
            if (!Native.GetMonitorInfo(monitor, ref info)) throw new InvalidOperationException(Ui.DisplayError);
            return info;
        }

        Native.Display[] Select(Preferences options, out int[] edges)
        {
            edges = null;
            Stretch = 1;
            if (options.Mode != DisplayMode.Single)
            {
                var screens = new List<Native.Display>();
                Native.MonitorProc collect = delegate(IntPtr handle, IntPtr dc, IntPtr bounds, IntPtr data)
                {
                    var info = new Native.Display { Size = Marshal.SizeOf(typeof(Native.Display)) };
                    if (!Native.GetMonitorInfo(handle, ref info)) return false;
                    screens.Add(info);
                    return true;
                };
                if (Native.EnumDisplayMonitors(Z, Z, collect, Z) && screens.Count > 1)
                {
                    screens.Sort((a,b) => a.Bounds.l.CompareTo(b.Bounds.l));
                    if (options.Mode == DisplayMode.Duplicate) return screens.ToArray();
                    var areas = screens.ConvertAll(d => new DisplayArea(d.Bounds.l, d.Bounds.t,
                        d.Bounds.r - d.Bounds.l, d.Bounds.b - d.Bounds.t)).ToArray();
                    if (DisplayLayout.Horizontal(areas))
                    {
                        edges = DisplayLayout.Edges(areas);
                        Stretch = DisplayLayout.Stretch(areas);
                        return screens.ToArray();
                    }
                }
            }
            var point = new Native.Point { x = options.X, y = options.Y };
            return new[] { Inspect(Native.MonitorFromPoint(point, 1)) };
        }

        public void Arrange(Preferences options)
        {
            displays = Select(options, out Edges);
            if (testing && options.Mode != DisplayMode.Single && displays.Length == 1)
            {
                // Exercise multiple real HWNDs even on a one-screen test host.
                displays = new[] { displays[0], displays[0] };
                if (options.Mode == DisplayMode.Span)
                {
                    Stretch = 2;
                    Edges = new[] { 0, World.Width / 2, World.Width };
                }
            }
            for (int i = displays.Length; i < Handles.Length; i++) Native.DestroyWindow(Handles[i]);
            Array.Resize(ref Handles, displays.Length);
            origins = new Native.Point[displays.Length];
            for (int i = 0; i < displays.Length; i++)
            {
                var r = displays[i].Bounds;
                origins[i] = new Native.Point { x = r.l, y = r.t };
                if (!preview && !Native.ScreenToClient(host, ref origins[i])) throw new Exception(Ui.DisplayError);
                if (Handles[i] != Z && Native.IsWindow(Handles[i])) continue;
                int w = r.r - r.l, h = r.b - r.t;
                if (preview)
                {
                    w = Math.Min(1280, w * 3 / 4);
                    h = w * 9 / 16 + 38;
                    origins[i].x += (r.r - r.l - w) / 2;
                    origins[i].y += (r.b - r.t - h) / 2;
                }
                uint ex = preview ? 0u : 0x08000080u | (raised ? 0x80000u : 0u);
                Handles[i] = Native.CreateWindowEx(ex, ClassName, "Sakura    ·    " + Ui.Tour,
                    preview ? 0x00ca0000u : 0x40000000u, origins[i].x, origins[i].y, w, h, host, Z,
                    Native.GetModuleHandle(null), Z);
                if (Handles[i] == Z)
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                if (raised && !Native.SetLayeredWindowAttributes(Handles[i], 0, 255, 2))
                    throw new Exception(Ui.LayerError);
            }
        }

        IntPtr[] desktop;
        public bool FullScreen { get { return desktop != null; } }

        // The original Explorer children stay attached. Only the presentation
        // targets change. Owned popups never change icon visibility or shell state.
        public void EnterFullScreen(IntPtr owner)
        {
            desktop = Handles;
            Handles = new IntPtr[desktop.Length];
            for (int i = 0; i < Handles.Length; i++)
            {
                var r = displays[i].Bounds;
                Handles[i] = Native.CreateWindowEx(0x80, ClassName, "Sakura", 0x80000000,
                    r.l, r.t, r.r-r.l, r.b-r.t, owner, Z, Native.GetModuleHandle(null), Z);
                if (Handles[i] == Z)
                {
                    LeaveFullScreen();
                    throw new InvalidOperationException(Ui.WindowError);
                }
            }
        }

        public void LeaveFullScreen()
        {
            var popups = Handles;
            Handles = desktop;
            desktop = null;
            foreach (IntPtr h in popups) if (h != Z) Native.DestroyWindow(h);
        }

        public void Show()
        {
            if (testing) return;
            for (int i = 0; i < Handles.Length; i++)
            {
                var r = displays[i].Bounds;
                if (FullScreen)
                {
                    Native.ShowWindow(Handles[i], 5);
                    if (i == Handles.Length - 1) Native.SetForegroundWindow(Handles[i]);
                }
                else if (preview) Native.ShowWindow(Handles[i], 5);
                else if (!Native.SetWindowPos(Handles[i], raised ? view : Z, origins[i].x, origins[i].y,
                    r.r-r.l, r.b-r.t, 0x50)) throw new Exception(Ui.LayerError);
            }
        }

        public bool Covered(IntPtr shell)
        {
            if (FullScreen) return false;
            if (preview) return Native.IsIconic(Handles[0]);
            IntPtr desktop = Native.OpenInputDesktop(0, false, 1);
            if (desktop == Z) return true;
            Native.CloseDesktop(desktop);
            IntPtr foreground = Native.GetForegroundWindow();
            foreach (var display in displays)
            {
                var work = display.Work;
                if (Fills(foreground, shell, work)) continue;
                var center = new Native.Point { x = (work.l + work.r) / 2, y = (work.t + work.b) / 2 };
                if (!Fills(Native.GetAncestor(Native.WindowFromPoint(center), 2), shell, work)) return false;
            }
            return true;
        }

        bool Fills(IntPtr window, IntPtr shell, Native.Rect work)
        {
            Native.Rect r;
            if (window == Z || window == shell || window == host || window == view ||
                window == Native.GetAncestor(view, 2) || Array.IndexOf(Handles, window) >= 0 ||
                Native.IsIconic(window) || !Native.GetWindowRect(window, out r)) return false;
            return r.l <= work.l + 2 && r.t <= work.t + 2 && r.r >= work.r - 2 && r.b >= work.b - 2;
        }

        public int Pointer(out int x, out int y)
        {
            x = y = -1;
            Native.Point q;
            if (!Native.GetCursorPos(out q)) return -1;
            for (int i = 0; i < Handles.Length; i++)
            {
                var b = displays[i].Bounds;
                if (!preview && (q.x < b.l || q.x >= b.r || q.y < b.t || q.y >= b.b)) continue;
                IntPtr hit = Native.WindowFromPoint(q);
                if (hit != Handles[i] && (preview || Native.GetAncestor(hit, 2) != Native.GetAncestor(view, 2))) return -1;
                Native.Rect client;
                if (!Native.GetClientRect(Handles[i], out client) || !Native.ScreenToClient(Handles[i], ref q) ||
                    q.x < 0 || q.y < 0 || q.x >= client.r || q.y >= client.b) return -1;
                x = DisplayLayout.MapX(Edges, i, q.x, client.r);
                y = q.y * World.Height / client.b;
                return i;
            }
            return -1;
        }

        public void Dispose()
        {
            if (FullScreen) LeaveFullScreen();
            foreach (IntPtr h in Handles)
                if (h != Z && Native.IsWindow(h)) Native.DestroyWindow(h);
        }
    }
}
