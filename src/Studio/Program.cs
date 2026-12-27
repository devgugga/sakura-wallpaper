using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sakura.Application;

namespace Sakura.Studio
{
    static class Program
    {
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly DateTime Moonlight = new DateTime(2026,12,24,1,28,0,DateTimeKind.Utc);
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (args.Length==1 && args[0]=="--uninstall") return Install.Uninstall();
                var app = new System.Windows.Application();
                if (args.Length==1 && args[0]=="--check")
                {
                    Updates.Check();
                    Install.Check();
                    return app.Run(new StudioWindow("--check"));
                }
#if PROOF
                if (args.Length==1 && args[0]=="--after-storm") { Proof.AfterStorm(); return 0; }
                if (args.Length==1 && args[0]=="--rain") { Proof.Weather(); return 0; }
                if (args.Length==1 && args[0]=="--ecosystem") { Proof.Ecosystem(); return 0; }
                if (args.Length==1 && args[0]=="--year") { Proof.Year(); return 0; }
                if (args.Length == 1 && (args[0] == "--proof" || args[0] == "--film"))
                {
                    Proof.Run(args[0] == "--film");
                    return 0;
                }
#endif
                return app.Run(new StudioWindow(args.Length == 0 ? "" : args[0]));
            }
            catch (Exception e)
            {
#if PROOF
                File.WriteAllText(Path.Combine(Root,"proof-error.txt"), e.ToString());
#else
                if (args.Length>0 && args[0]=="--check") { Console.Error.WriteLine(e); return 1; }
                Notice.Error(e.Message);
#endif
                return 1;
            }
        }
    }
}
