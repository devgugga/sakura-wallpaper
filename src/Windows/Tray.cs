using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using Sakura.Application;

namespace Sakura.Windows
{
    // Explorer owns the menu and the notification icon. No UI framework or
    // background polling is necessary in the wallpaper process.
    internal sealed class Tray : IDisposable
    {
        const uint Callback = 0x8001, LeftUp = 0x202, RightUp = 0x205;
        const uint Add = 0, Delete = 2;
        const string User = "user32.dll", Shell = "shell32.dll";
        static readonly IntPtr Z = IntPtr.Zero;

        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct IconData
        {
            public int Size;
            public IntPtr Window;
            public uint Id, Flags, Message;
            public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Tooltip;
            public uint State, Mask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=256)] public string Info;
            public uint Timeout;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=64)] public string Title;
            public uint InfoFlags;
            public Guid Guid;
            public IntPtr Balloon;
        }

        [DllImport(Shell, CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path, int index, IntPtr large, out IntPtr small, uint count);
        [DllImport(Shell, CharSet=CharSet.Unicode)]
        static extern bool Shell_NotifyIcon(uint action, ref IconData icon);
        [DllImport(User)] static extern bool DestroyIcon(IntPtr icon);
        [DllImport(User)] static extern IntPtr CreatePopupMenu();
        [DllImport(User)] static extern bool DestroyMenu(IntPtr menu);
        [DllImport(User, CharSet=CharSet.Unicode)]
        static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport(User)] static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr owner, IntPtr rect);
        [DllImport(User)] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport(User)] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
        [DllImport(User, CharSet=CharSet.Unicode)]
        static extern IntPtr GetProp(IntPtr window, string key);
        [DllImport(User, CharSet=CharSet.Unicode)]
        static extern uint RegisterWindowMessage(string message);

        readonly string studio;
        readonly Action exit, displaysChanged;
        readonly Native.WndProc procedure;
        readonly uint restart = RegisterWindowMessage("TaskbarCreated");
        IconData data;
        bool registered;
        long lastOpen;
        readonly int pid=Process.GetCurrentProcess().Id;
        EventWaitHandle frozen;
        public bool FullScreenRequested;
        public IntPtr Owner { get { return data.Window; } }
        public bool Frozen { get { return frozen.WaitOne(0); } }

        public Tray(string directory, Action exit, Action displaysChanged)
        {
            studio = Path.Combine(directory, "Sakura.Studio.exe");
            this.exit = exit;
            this.displaysChanged = displaysChanged;
            procedure = Window;
        }

        public void Register(bool check)
        {
            frozen=new EventWaitHandle(false,EventResetMode.ManualReset,Playback.Name(pid));
            var info = new Native.ClassInfo { name = Playback.TrayClass, proc = procedure, inst = Native.GetModuleHandle(null) };
            if (Native.RegisterClass(ref info) == 0) throw new InvalidOperationException(Ui.TrayError);
            // A hidden top-level tool window receives TaskbarCreated broadcasts.
            data.Window = Native.CreateWindowEx(0x80, info.name, Playback.TrayTitle(pid), 0x80000000, 0, 0, 0, 0, Z, Z, info.inst, Z);
            if (data.Window == Z) throw new InvalidOperationException(Ui.TrayError);
            ExtractIconEx(studio, 0, Z, out data.Icon, 1);
            data.Size = Marshal.SizeOf(typeof(IconData));
            data.Id = 1;
            data.Flags = 1 | 2 | 4; // callback, icon, tooltip
            data.Message = Callback;
            data.Tooltip = "Sakura Wallpaper";
            if (check)
            {
                data.Flags |= 8;
                data.State = data.Mask = 1; // NIS_HIDDEN for the integration test
            }
            registered = data.Icon != Z && Shell_NotifyIcon(Add, ref data);
            if (check)
            {
                if (Native.FindWindow(Playback.TrayClass, Playback.TrayTitle(pid)) != data.Window)
                    throw new InvalidOperationException("Studio could not find the tray.");
                if (!registered) throw new InvalidOperationException("Tray registration failed.");
                Command(2);
                if (!Frozen) throw new InvalidOperationException("Tray freeze failed.");
                Command(2);
                if (Frozen) throw new InvalidOperationException("Tray resume failed.");
                if (!Playback.Paused(pid,true) || !Frozen || !Native.IsWindow(data.Window))
                    throw new InvalidOperationException("Studio pause failed.");
                Command(2);
                if (Playback.Paused(pid,false)) throw new InvalidOperationException("Studio state stale.");
            }
        }

        IntPtr Window(IntPtr h, uint message, IntPtr w, IntPtr l)
        {
            if (message == Playback.FullScreenMessage) { FullScreenRequested = true; return Z; }
            // WM_DISPLAYCHANGE goes to top-level windows, not Explorer children.
            if (message == 0x007e) displaysChanged();
            if (message == restart && restart != 0 && data.Icon != Z)
                registered = Shell_NotifyIcon(Add, ref data);
            if (message != Callback || w != (IntPtr)1) return Native.DefWindowProc(h, message, w, l);
            if (l == (IntPtr)LeftUp) Command(1);
            if (l == (IntPtr)RightUp) Menu();
            return Z;
        }

        void Menu()
        {
            Native.Point point;
            if (!Native.GetCursorPos(out point)) return;
            IntPtr menu = CreatePopupMenu();
            if (menu == Z) return;
            try
            {
                AppendMenu(menu, 0, (UIntPtr)1, Ui.OpenStudio);
                AppendMenu(menu, 0, (UIntPtr)2, Frozen ? Ui.Resume : Ui.Freeze);
                AppendMenu(menu, 0x800, UIntPtr.Zero, null);
                AppendMenu(menu, 0, (UIntPtr)3, Ui.Exit);
                SetForegroundWindow(data.Window);
                int choice = TrackPopupMenu(menu, 0x102, point.x, point.y, 0, data.Window, Z);
                PostMessage(data.Window, 0, Z, Z);
                Command(choice);
            }
            finally { DestroyMenu(menu); }
        }

        void Command(int choice)
        {
            if (choice == 3) exit();
            if (choice == 2) Playback.Paused(pid,true);
            if (choice != 1) return;
            // The setup process can own the settings panel after the reveal.
            // Bring that panel forward even if its executable lives in Temp.
            IntPtr item = Z;
            while ((item = Native.FindWindowEx(Z, item, null, "Sakura")) != Z)
            {
                if (GetProp(item, Preferences.StudioWindow) == Z) continue;
                if (Native.IsIconic(item)) Native.ShowWindow(item, 9);
                SetForegroundWindow(item);
                return;
            }
            long now = Stopwatch.GetTimestamp();
            if (now - lastOpen < Stopwatch.Frequency) return;
            lastOpen = now;
            try
            {
                using (Process.Start(new ProcessStartInfo(studio, "--settings")
                    { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(studio) })) {}
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                Notice.Error(error.Message);
            }
        }

        public void Dispose()
        {
            if (frozen!=null) frozen.Dispose();
            if (registered) Shell_NotifyIcon(Delete, ref data);
            if (data.Icon != Z) DestroyIcon(data.Icon);
            if (data.Window != Z) Native.DestroyWindow(data.Window);
        }
    }
}
