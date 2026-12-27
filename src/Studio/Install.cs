using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Sakura.Application;

namespace Sakura.Studio
{
    static class Install
    {
        static readonly string testRoot = Path.Combine(Path.GetTempPath(),"Sakura-test-"+Guid.NewGuid().ToString("N"));
        static string Folder(Environment.SpecialFolder location)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"--check") < 0)
                return Environment.GetFolderPath(location);
            string path = Path.Combine(testRoot,location.ToString());
            Directory.CreateDirectory(path);
            return path;
        }
        public static readonly string Home = Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), "Programs", "Sakura");
        static readonly string Startup = Path.Combine(Folder(Environment.SpecialFolder.Startup),"Sakura Wallpaper.lnk");
        static readonly string Menu = Path.Combine(Folder(Environment.SpecialFolder.Programs),"Sakura Wallpaper.lnk");
        static readonly string[] Files = { "Sakura.exe", "Sakura.Studio.exe", "Sakura.Application.dll",
            "Sakura.Domain.dll", "Sakura.Rendering.dll", "Sakura.bin", "LICENSE", "Quickstart.txt", "Stop.cmd", "Eco.cmd", "Preview.cmd" };
        public static bool AtLogin { get { return File.Exists(Startup); } }
        public static bool Exists { get { return File.Exists(Path.Combine(Home, ".sakura-install")); } }
        public static bool IsHome(string dir)
        {
            return string.Equals(Path.GetFullPath(dir).TrimEnd('\\'),Home,StringComparison.OrdinalIgnoreCase);
        }

        static void Shortcut(string path, string file, string args)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link = shell.CreateShortcut(path);
            if (File.Exists(path) && !string.Equals(link.TargetPath,Path.Combine(Home,file),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Já existe um atalho de outro aplicativo com esse nome.");
            link.TargetPath = Path.Combine(Home,file);
            link.WorkingDirectory = Home;
            link.Arguments = args;
            link.Description = "Sakura Wallpaper";
            link.Save();
        }

        static void RemoveShortcut(string path, string file)
        {
            if (!File.Exists(path)) return;
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link = shell.CreateShortcut(path);
            if (string.Equals(link.TargetPath,Path.Combine(Home,file),StringComparison.OrdinalIgnoreCase))
                File.Delete(path);
        }

        public static void Login(bool enabled)
        {
            if (enabled) Shortcut(Startup,"Sakura.exe","--apply");
            else RemoveShortcut(Startup,"Sakura.exe");
        }

        public static void Stage(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach(string name in Files)
                File.Copy(Path.Combine(source,name), Path.Combine(target,name),false);
            File.WriteAllText(Path.Combine(target,".sakura-install"),"Sakura Wallpaper v1");
        }

        // Install only after the user clicks Install. This runs as the current
        // user and never changes the system wallpaper or machine-wide registry.
        public static void Commit(Preferences options,bool login)
        {
            if (Directory.Exists(Home))
                throw new IOException("Já existe uma pasta Sakura neste local. Abra o painel existente ou remova a instalação anterior.");
            string stage = Home+"-"+Guid.NewGuid().ToString("N");
            try
            {
                Stage(Program.Root,stage);
                options.Save(stage);
                Directory.Move(stage,Home);
                try
                {
                    Shortcut(Menu,"Sakura.Studio.exe","--settings");
                    Login(login);
                }
                catch
                {
                    RemoveShortcut(Menu,"Sakura.Studio.exe");
                    Directory.Move(Home,stage);
                    throw;
                }
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage,true);
            }
        }

        public static void Remove()
        {
            if (!Exists || File.ReadAllText(Path.Combine(Home,".sakura-install")) != "Sakura Wallpaper v1")
                throw new IOException("Instalação não reconhecida.");
            foreach(var p in Process.GetProcessesByName("Sakura.Studio"))
                using(p)
                    if (p.Id != Process.GetCurrentProcess().Id && IsHome(Path.GetDirectoryName(p.MainModule.FileName)))
                        throw new IOException("Feche o painel do Sakura antes de remover.");
            if (OwnsWallpaper(Home)) Stop();
            Login(false);
            RemoveShortcut(Menu,"Sakura.Studio.exe");
            foreach(string file in Files) File.Delete(Path.Combine(Home,file));
            File.Delete(Path.Combine(Home,"Sakura.ini"));
            File.Delete(Path.Combine(Home,".sakura-install"));
            if (Directory.GetFileSystemEntries(Home).Length==0) Directory.Delete(Home);
        }
        public static bool OwnsWallpaper(string root)
        {
            foreach(var p in Process.GetProcessesByName("Sakura"))
                using(p)
                    try
                    {
                        if (string.Equals(Path.Combine(root,"Sakura.exe"),p.MainModule.FileName,
                            StringComparison.OrdinalIgnoreCase) && p.MainWindowHandle==IntPtr.Zero) return true;
                    }
                    catch (InvalidOperationException) {}
                    catch (System.ComponentModel.Win32Exception) {}
            return false;
        }
        public static void Check()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"--check") < 0 ||
                !Home.StartsWith(testRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected isolated installation.");
            try
            {
                var options = new Preferences { Fps=24, Touch=false, Night=true };
                Commit(options,false);
                if (!Exists || !File.Exists(Menu) || AtLogin) throw new IOException("Installation check failed.");
                Login(true);
                var loaded=Preferences.Load(Home);
                if (loaded.Touch || !loaded.Night || loaded.Fps!=24 || !AtLogin)
                    throw new IOException("Preferences check failed.");
                // Exercise the actual process boundary without attaching to
                // Explorer or signaling a running wallpaper on this machine.
                long impact=DateTime.UtcNow.Ticks;
                using (var gate=new RevealGate(impact))
                using (var child=Process.Start(new ProcessStartInfo(Path.Combine(Home,"Sakura.exe"),
                    "--check --cpu --arrival="+impact) { WorkingDirectory=Home, UseShellExecute=false }))
                {
                    if (!child.WaitForExit(10000) || child.ExitCode!=0)
                        throw new IOException("Hidden wallpaper process failed.");
                    gate.Fade(9,8);
                    if (gate.Fade(10,8)!=1) throw new IOException("Desktop first-frame signal missing.");
                }
                Remove();
                if (Exists || File.Exists(Menu) || AtLogin) throw new IOException("Removal check failed.");
            }
            finally
            {
                if (Directory.Exists(testRoot)) Directory.Delete(testRoot,true);
            }
        }

        public static void Stop()
        {
            EventWaitHandle signal;
            if (!EventWaitHandle.TryOpenExisting(Preferences.Stop,out signal)) return;
            using(signal) signal.Set();
            for (int i=0;i<100;i++)
            {
                Thread.Sleep(20);
                if (!EventWaitHandle.TryOpenExisting(Preferences.Stop,out signal)) return;
                signal.Dispose();
            }
            throw new IOException("O wallpaper anterior ainda está encerrando.");
        }
        public static void Run(string dir,string file,string args)
        {
            using (var process=Process.Start(new ProcessStartInfo(Path.Combine(dir,file),args)
                { WorkingDirectory=dir, UseShellExecute=false })) {}
        }
        public static void Start(string dir,long impact)
        {
            Stop();
            Run(dir, "Sakura.exe",impact>0 ? "--arrival="+impact : "--apply");
        }
        public static void Update(string dir, Preferences options)
        {
            options.Save(dir);
            EventWaitHandle signal;
            if (OwnsWallpaper(dir) && EventWaitHandle.TryOpenExisting(Preferences.Changed,out signal))
                using(signal) signal.Set();
        }
    }
}
