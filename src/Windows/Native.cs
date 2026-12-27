using System;
using System.Runtime.InteropServices;

namespace Sakura.Windows
{
    internal static class Native
    {
        const string U = "user32.dll", G = "gdi32.dll";
        [StructLayout(LayoutKind.Sequential)]
        internal struct Point
        {
            public int x, y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            public int l, t, r, b;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Msg
        {
            public IntPtr hwnd;
            public uint msg;
            public IntPtr wp, lp;
            public uint time;
            public Point pt;
            public uint priv;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct ClassInfo
        {
            public uint style;
            public WndProc proc;
            public int cls, win;
            public IntPtr inst, icon, cursor, bg;
            public string menu, name;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            public int size, width, height;
            public short planes, bits;
            public int compression, bytes, x, y, used, important;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr CreateWaitableTimerEx(IntPtr attributes, IntPtr name, uint flags, uint access);
        [DllImport("kernel32.dll")]
        internal static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);
        [DllImport("kernel32.dll")]
        internal static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        internal struct Display
        {
            public int Size;
            public Rect Bounds, Work;
            public uint Flags;
        }
        internal delegate bool MonitorProc(IntPtr screen, IntPtr dc, IntPtr rect, IntPtr data);
        [DllImport(U)]
        internal static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc callback, IntPtr data);
        [DllImport(U)]
        internal static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern bool GetMonitorInfo(IntPtr screen, ref Display info);

        internal delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindow(string cls, string text);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern bool SetProp(IntPtr hwnd, string key, IntPtr value);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern IntPtr RemoveProp(IntPtr hwnd, string key);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindowEx(IntPtr parent, IntPtr prev, string cls, string text);
        [DllImport(U)]
        internal static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, int flags, uint timeout, out IntPtr value);
        [DllImport(U)]
        internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport(U)]
        internal static extern int GetSystemMetrics(int n);
        [DllImport(U)]
        internal static extern bool SystemParametersInfo(uint action, uint param, out Rect rect, uint flags);
        [DllImport(U)]
        internal static extern bool IsWindow(IntPtr h);
        [DllImport(U)]
        internal static extern bool IsIconic(IntPtr h);
        [DllImport(U)]
        internal static extern bool GetWindowRect(IntPtr h, out Rect rect);
        [DllImport(U)]
        internal static extern bool GetClientRect(IntPtr h, out Rect rect);
        [DllImport(U)]
        internal static extern IntPtr GetForegroundWindow();
        [DllImport(U)]
        internal static extern bool GetCursorPos(out Point point);
        [DllImport(U)]
        internal static extern IntPtr WindowFromPoint(Point point);
        [DllImport(U)]
        internal static extern IntPtr GetAncestor(IntPtr h, uint flag);
        [DllImport(U)]
        internal static extern bool ScreenToClient(IntPtr h, ref Point p);
        [DllImport(U)]
        internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport(U)]
        internal static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport(U)]
        internal static extern int GetWindowLong(IntPtr h, int index);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern ushort RegisterClass(ref ClassInfo info);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr GetModuleHandle(string module);
        [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr data);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern int MessageBox(IntPtr h, string msg, string title, uint type);
        [DllImport(U)]
        internal static extern bool DestroyWindow(IntPtr h);
        [DllImport(U)]
        internal static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport(U)]
        internal static extern IntPtr LoadCursor(IntPtr inst, IntPtr id);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern bool PeekMessage(out Msg msg, IntPtr wnd, uint a, uint b, uint flags);
        [DllImport(U, CharSet = CharSet.Unicode)]
        internal static extern IntPtr DispatchMessage(ref Msg msg);
        [DllImport(U)]
        internal static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr handles, uint timeout, uint mask, uint flags);
        [DllImport(U)]
        internal static extern bool ValidateRect(IntPtr h, IntPtr area);
        [DllImport(U)]
        internal static extern IntPtr GetDC(IntPtr h);
        [DllImport(U)]
        internal static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport(G)]
        internal static extern int StretchDIBits(IntPtr dc, int x, int y, int w, int h, int a, int b, int sw, int sh, IntPtr data, ref BitmapInfo info, int mode, uint rop);
        [DllImport(U)]
        internal static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport(U)]
        internal static extern bool CloseDesktop(IntPtr h);
    }
}
