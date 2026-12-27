using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Sakura.Application;
using Microsoft.Win32;

namespace Sakura.Studio
{
    static class Install
    {
        public const string Version = ProductInfo.Version;
        static readonly bool testing = Array.IndexOf(Environment.GetCommandLineArgs(),"--check") >= 0;
        static readonly string registration = testing ? @"Software\SakuraTest-"+Guid.NewGuid().ToString("N")
            : @"Software\Microsoft\Windows\CurrentVersion\Uninstall\devgugga.Sakura";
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
        public static bool AtLogin { get { return testing ? File.Exists(Startup) : SignIn.ShortcutEnabled(Startup) || SignIn.Enabled(); } }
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
                throw new IOException(Ui.Shortcut);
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
            if (enabled)
            {
                if (!testing && SignIn.TryRegister(false)) RemoveShortcut(Startup,"Sakura.exe");
                else Shortcut(Startup,"Sakura.exe","--apply");
            }
            else
            {
                if (!testing && SignIn.Enabled()) SignIn.Remove();
                RemoveShortcut(Startup,"Sakura.exe");
            }
        }

        public static void Stage(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach(string name in Files)
                File.Copy(Path.Combine(source,name), Path.Combine(target,name),false);
            File.WriteAllText(Path.Combine(target,".sakura-install"),"Sakura Wallpaper v1");
        }

        static string UninstallCommand { get { return "\""+Path.Combine(Home,"Sakura.Studio.exe")+"\" --uninstall"; } }
        static bool Registered()
        {
            using (var key=Registry.CurrentUser.OpenSubKey(registration))
                return key!=null && (string)key.GetValue("UninstallString")==UninstallCommand;
        }
        static void Register()
        {
            long size=0;
            foreach(string file in Files) size+=new FileInfo(Path.Combine(Home,file)).Length;
            using (var key=Registry.CurrentUser.CreateSubKey(registration))
            {
                key.SetValue("UninstallString",UninstallCommand);
                key.SetValue("DisplayName","Sakura Wallpaper");
                key.SetValue("DisplayVersion",Version);
                key.SetValue("Publisher","devgugga");
                key.SetValue("DisplayIcon",Path.Combine(Home,"Sakura.Studio.exe")+",0");
                key.SetValue("InstallLocation",Home);
                key.SetValue("URLInfoAbout","https://github.com/devgugga/sakura-wallpaper");
                key.SetValue("EstimatedSize",(int)((size+1023)/1024));
                key.SetValue("NoModify",1);
                key.SetValue("NoRepair",1);
            }
        }

        // Run outside the install directory so Windows can release every binary.
        // Always ask for confirmation in the removal process, even on direct launch.
        public static int Uninstall()
        {
            if (!Exists) throw new IOException(Ui.Invalid);
            if (IsHome(Program.Root))
            {
                string helper=Path.Combine(Path.GetTempPath(),"Sakura-Remove-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(helper);
                foreach (string name in Files)
                    if (name=="Sakura.Studio.exe" || name.EndsWith(".dll"))
                        File.Copy(Path.Combine(Home,name),Path.Combine(helper,name));
                Run(helper,"Sakura.Studio.exe","--uninstall");
                return 0;
            }
            Ui.LanguageTag=Preferences.Load(Home).Language;
            if (Notice.Ask(IntPtr.Zero,"Sakura",Ui.Remove,Ui.RemoveAction))
                Remove();
            return 0;
        }

        // Install only after the user clicks Install. This runs as the current
        // user and never changes the system wallpaper or machine-wide registry.
        public static void Commit(Preferences options,bool login)
        {
            if (Directory.Exists(Home))
                throw new IOException(Ui.Folder);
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
                    Register();
                }
                catch
                {
                    if (Registered()) Registry.CurrentUser.DeleteSubKey(registration,false);
                    Login(false);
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

        static void ValidateHome()
        {
            if (!Exists || (File.GetAttributes(Home) & FileAttributes.ReparsePoint)!=0 ||
                File.ReadAllText(Path.Combine(Home,".sakura-install")) != "Sakura Wallpaper v1")
                throw new IOException(Ui.Invalid);
            foreach(var p in Process.GetProcessesByName("Sakura.Studio"))
                using(p)
                    if (p.Id != Process.GetCurrentProcess().Id && IsHome(Path.GetDirectoryName(p.MainModule.FileName)))
                        throw new IOException(Ui.CloseStudio);
        }

        // Keep the INI, startup choice and any unrelated files in place.
        // Only replace the manifest files and keep the old set until commit.
        static bool CleanBackup(string path)
        {
            // Only called for the private backup created by this transaction,
            // after the replacement and registration have both succeeded.
            for (int attempt=0; attempt<5; attempt++)
            {
                try { Directory.Delete(path,true); return true; }
                catch (DirectoryNotFoundException) { return true; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Thread.Sleep(60 * (attempt + 1));
            }
            return false;
        }

        public static void Upgrade()
        {
            ValidateHome();
            bool active=OwnsWallpaper(Home);
            string stage=Home+"-new-"+Guid.NewGuid().ToString("N");
            string backup=Home+"-old-"+Guid.NewGuid().ToString("N");
            bool committed=false;
            try
            {
                Stage(Program.Root,stage);
                Directory.CreateDirectory(backup);
                if (active) Stop();
                try
                {
                    foreach (string file in Files)
                    {
                        string current=Path.Combine(Home,file);
                        File.Move(current,Path.Combine(backup,file));
                        File.Move(Path.Combine(stage,file),current);
                    }
                    Register();
                }
                catch
                {
                    foreach (string file in Files)
                    {
                        string old=Path.Combine(backup,file);
                        if (!File.Exists(old)) continue;
                        File.Delete(Path.Combine(Home,file));
                        File.Move(old,Path.Combine(Home,file));
                    }
                    if (active) Run(Home,"Sakura.exe","--apply");
                    throw;
                }
                // A scanner may still hold a mapped DLL. Cleanup must never
                // report a failed upgrade or prevent restarting the wallpaper.
                committed=true;
                if (!CleanBackup(backup)) Trace.WriteLine("Sakura backup still in use.");
                // Migrate only our own enabled v0.4 shortcut after a successful upgrade.
                if (!testing && SignIn.ShortcutEnabled(Startup))
                {
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                    dynamic link=shell.CreateShortcut(Startup);
                    if (string.Equals((string)link.TargetPath,Path.Combine(Home,"Sakura.exe"),StringComparison.OrdinalIgnoreCase)
                        && link.Arguments=="--apply" && SignIn.TryRegister(false))
                        RemoveShortcut(Startup,"Sakura.exe");
                }
                if (active) Run(Home,"Sakura.exe","--apply");
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage,true);
                if (!committed && Directory.Exists(backup) && Directory.GetFileSystemEntries(backup).Length==0)
                    Directory.Delete(backup);
            }
        }

        public static void Remove()
        {
            ValidateHome();
            if (OwnsWallpaper(Home)) Stop();
            if (!testing) SignIn.Remove();
            RemoveShortcut(Startup,"Sakura.exe");
            RemoveShortcut(Menu,"Sakura.Studio.exe");
            foreach(string file in Files) File.Delete(Path.Combine(Home,file));
            File.Delete(Path.Combine(Home,"Sakura.ini"));
            File.Delete(Path.Combine(Home,".sakura-install"));
            if (Registered()) Registry.CurrentUser.DeleteSubKey(registration,false);
            if (Directory.GetFileSystemEntries(Home).Length==0) Directory.Delete(Home);
        }
        public static bool OwnsWallpaper(string root) { return WallpaperId(root)!=0; }
        public static int WallpaperId(string root)
        {
            foreach(var p in Process.GetProcessesByName("Sakura"))
                using(p)
                    try
                    {
                        if (string.Equals(Path.Combine(root,"Sakura.exe"),p.MainModule.FileName,
                            StringComparison.OrdinalIgnoreCase) && p.MainWindowHandle==IntPtr.Zero) return p.Id;
                    }
                    catch (InvalidOperationException) {}
                    catch (System.ComponentModel.Win32Exception) {}
            return 0;
        }
        public static void Check()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"--check") < 0 ||
                !Home.StartsWith(testRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected isolated installation.");
            try
            {
                var options = new Preferences { Fps=24, Touch=false, Night=true, Language="ja" };
                Commit(options,false);
                if (!Exists || !File.Exists(Menu) || AtLogin || !Registered()) throw new IOException("Installation check failed.");
                Login(true);
                // Simulate a locked DLL halfway through file replacement.
                string sample=Path.Combine(Home,"Quickstart.txt");
                string sentinel=Path.Combine(Home,"unrelated.txt");
                File.WriteAllText(sentinel,"keep");
                File.WriteAllText(Path.Combine(Home,"LICENSE"),"previous");
                bool blocked=false;
                using (File.Open(sample, FileMode.Open, FileAccess.Read, FileShare.Read))
                    try { Upgrade(); }
                    catch (IOException) { blocked=true; }
                if (!blocked || File.ReadAllText(Path.Combine(Home,"LICENSE"))!="previous" ||
                    !File.Exists(Path.Combine(Home,"Sakura.exe"))) throw new IOException("Rollback failed.");
                string held=Path.Combine(testRoot,"locked-backup");
                Directory.CreateDirectory(held);
                string dll=Path.Combine(held,"Sakura.Application.dll");
                File.Copy(Path.Combine(Home,"Sakura.Application.dll"),dll);
                using (File.Open(dll,FileMode.Open,FileAccess.Read,FileShare.Read))
                    if (CleanBackup(held)) throw new IOException("Locked backup was not retained.");
                if (!CleanBackup(held)) throw new IOException("Released backup not removed.");
                Upgrade();
                if (File.ReadAllText(Path.Combine(Home,"LICENSE"))=="previous")
                    throw new IOException("Update did not replace the package.");
                if (!Registered()) throw new IOException("Update registration failed.");
                var loaded=Preferences.Load(Home);
                if (loaded.Touch || !loaded.Night || loaded.Fps!=24 || !AtLogin || loaded.Language!="ja")
                    throw new IOException("Preferences check failed.");
                // Exercise the actual process boundary without attaching to
                // Explorer or signaling a running wallpaper on this machine.
                long impact=DateTime.UtcNow.Ticks;
                using (var gate=new RevealGate(impact))
                using (var child=Process.Start(new ProcessStartInfo(Path.Combine(Home,"Sakura.exe"),
                    "--check --cpu --arrival="+impact) { WorkingDirectory=Home, UseShellExecute=false }))
                {
                    // Wait for the first actual submission, then control only
                    // this isolated renderer through the Studio pause channel.
                    if (!gate.WaitForFrame(6000)) throw new IOException("First frame timed out.");
                    if (!Playback.Paused(child.Id,true)) throw new IOException("Pause was missed.");
                    Thread.Sleep(240);
                    if (child.HasExited || !Playback.Paused(child.Id,false) || Playback.Paused(child.Id,true))
                        throw new IOException("Wallpaper did not survive pause and resume.");
                    if (!child.WaitForExit(10000) || child.ExitCode!=0)
                        throw new IOException("Hidden wallpaper process failed.");
                    gate.Fade(9,8);
                    if (gate.Fade(10,8)!=1) throw new IOException("Desktop first-frame signal missing.");
                }
                Remove();
                if (File.ReadAllText(sentinel)!="keep" || Exists || File.Exists(Menu) || AtLogin || Registered()) throw new IOException("Removal check failed.");
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKey(registration,false);
                if (Directory.Exists(testRoot)) Directory.Delete(testRoot,true);
            }
        }

        public static void Stop()
        {
            EventWaitHandle signal;
            if (!EventWaitHandle.TryOpenExisting(Preferences.Stop,out signal)) return;
            int pid=WallpaperId(Home);
            using(signal) signal.Set();
            if (pid!=0)
            {
                // The stop event can disappear before the process releases its DLLs.
                try
                {
                    using (var child=Process.GetProcessById(pid))
                        if (!child.WaitForExit(5000)) throw new IOException(Ui.Stopping);
                }
                catch (ArgumentException) { }
            }
            for (int i=0;i<100;i++)
            {
                Thread.Sleep(20);
                if (!EventWaitHandle.TryOpenExisting(Preferences.Stop,out signal)) return;
                signal.Dispose();
            }
            throw new IOException(Ui.Stopping);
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
