using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Sakura.Application;
using Forms = System.Windows.Forms;

namespace Sakura.Studio
{
    sealed class StudioWindow : Window
    {
        readonly PanelView panel = new PanelView();
        readonly Viewbox box;
        readonly DispatcherTimer heartbeat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Curtain curtain = new Curtain();
        string folder = Program.Root;
        bool revealing, launch, started, testing;
        double entered, last, begin;
        long impact;
        int languageReturn;
        Updates release;
        bool checkedUpdates, updateBusy;
        string updateState;

        void RefreshUpdate()
        {
            panel.UpdateAvailable=release!=null;
            panel.UpdateLabel=updateState=="checking" ? Ui.Checking : updateState=="downloading" ? Ui.Download :
                updateState=="failed" ? Ui.Retry : release!=null ? Ui.Update+" "+release.Tag :
                updateState=="latest" ? Ui.Latest : Ui.Check;
            panel.InvalidateVisual();
        }

        async void CheckUpdates(bool manual)
        {
            if (testing || !panel.Installed || panel.Demo || panel.Page!=3 || updateBusy ||
                (!manual && checkedUpdates)) return;
            checkedUpdates=true;
            updateBusy=true;
            try
            {
                if (release==null)
                {
                    updateState="checking";
                    RefreshUpdate();
                    release=await Updates.Latest();
                    updateState="latest";
                }
                else if (manual && MessageBox.Show(this,Ui.Confirm,"Sakura "+release.Tag,
                    MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK)
                {
                    updateState="downloading";
                    RefreshUpdate();
                    string path=await release.Download();
                    if (!IsVisible) return;
                    using (Process.Start(new ProcessStartInfo(path){UseShellExecute=true})) {}
                    Close();
                }
            }
            catch(Exception)
            {
                updateState="failed";
                release=null;
                if (manual && IsVisible) MessageBox.Show(this,Ui.Network,Title);
            }
            finally
            {
                updateBusy=false;
                RefreshUpdate();
            }
        }
        RevealGate gate;

        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool SetProp(IntPtr hwnd,string key,IntPtr value);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr RemoveProp(IntPtr hwnd,string key);
        void MarkSettings()
        {
            if (!testing && panel.Page==3 && !panel.Demo)
                SetProp(new WindowInteropHelper(this).Handle,Preferences.StudioWindow,(IntPtr)1);
        }

        void ReleaseGate()
        {
            if (gate!=null) gate.Dispose();
            gate=null;
        }
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hwnd);

        public StudioWindow(string mode)
        {
            testing=mode=="--check";
            if (testing) { Opacity=0; ShowInTaskbar=false; ShowActivated=false; }
            Title = "Sakura";
            WindowStyle=WindowStyle.None;
            AllowsTransparency=true;
            ResizeMode=ResizeMode.NoResize;
            Background=Brushes.Transparent;
            Width=900; Height=560;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var stage = new Grid();
            Content=stage;
            box = new Viewbox { Child=panel, Stretch=Stretch.Uniform };
            stage.Children.Add(curtain);
            stage.Children.Add(box);
            panel.Setup=mode=="--setup";
            panel.Installed=Install.IsHome(folder) && Install.Exists;
            bool menu = mode=="--settings" || panel.Installed || (mode=="" && File.Exists(Path.Combine(folder,"Sakura.ini")));
            panel.Demo=!menu;
            panel.Active=menu && Install.OwnsWallpaper(folder);
            panel.Options=panel.Setup ? new Preferences() : Preferences.Load(folder);
            if (panel.Setup && Install.Exists) panel.Options=Preferences.Load(Install.Home);
            Ui.LanguageTag=panel.Options.Language;
            RefreshUpdate();
            if (!SystemParameters.ClientAreaAnimation) panel.Options.Reduced=true;
            panel.Startup=Install.AtLogin;
            for(int i=0;i<panel.Displays.Length;i++)
                if(panel.Displays[i].Bounds.Contains(panel.Options.X,panel.Options.Y)) panel.Display=i;
            panel.Chosen=Choose;
            panel.Page=menu?3:0;
            panel.Landscape=Picture(menu);
            panel.LayoutControls();
            Loaded += delegate
            {
                Place(false);
                MarkSettings();
                entered=clock.Elapsed.TotalSeconds;
                heartbeat.Start();
                if (panel.Setup && Install.Exists) { Existing(); return; }
                CheckUpdates(false);
                if (testing) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate {
                    Choose("languages"); Choose("lang-ja");
                    if (panel.Page!=0 || Ui.LanguageTag!="ja") throw new Exception("Language selection failed.");
                    Choose("next"); Choose("eco"); Choose("next");
                    panel.Options.Reduced=false;
                    Choose("finish");
                }));
            };
            Activated += delegate {
                if (panel.Page==3 && !panel.Demo && !revealing)
                {
                    panel.Active=Install.OwnsWallpaper(folder);
                    panel.LayoutControls();
                    panel.InvalidateVisual();
                }
            };
            Closed += delegate { heartbeat.Stop(); ReleaseGate(); };
            Closing += delegate(object sender,System.ComponentModel.CancelEventArgs e)
            {
                RemoveProp(new WindowInteropHelper(this).Handle,Preferences.StudioWindow);
                if (revealing && launch && !started)
                {
                    try { Launch(0); }
                    catch(Exception error) { MessageBox.Show(error.Message,Title); }
                }
            };
            heartbeat.Tick += Tick;
            KeyDown += delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape) { if (revealing) Finish(); else if (panel.Page==5) Go(languageReturn); else Close(); }
                if(e.Key==Key.Enter && panel.Page!=5 && !revealing && !(Keyboard.FocusedElement is Button))
                    Choose(panel.Page<2?"next":panel.Page==2?"finish":"close");
            };
            MouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                if (!revealing && e.LeftButton==MouseButtonState.Pressed && !(e.Source is Button)) DragMove();
            };
        }

        void Existing()
        {
            if (MessageBox.Show(this,Ui.Upgrade,"Sakura "+Install.Version,
                MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK)
            {
                try
                {
                    Install.Upgrade();
                    Install.Run(Install.Home,"Sakura.Studio.exe","--settings");
                }
                catch(Exception e) { MessageBox.Show(this,e.Message,Title); }
            }
            Close();
        }

        void Place(bool full)
        {
            var hwnd=new WindowInteropHelper(this).Handle;
            var screen=panel.Displays[panel.Display];
            var b=full?screen.Bounds:screen.WorkingArea;
            double scale=Math.Min(Math.Min((b.Width-30)/900.0,(b.Height-30)/560.0),
                Math.Max(GetDpiForWindow(hwnd)/96.0, Math.Min(b.Width/1840.0,b.Height/1130.0)));
            int w=full?b.Width:(int)(900*scale), h=full?b.Height:(int)(560*scale);
            SetWindowPos(hwnd,IntPtr.Zero,b.Left+(b.Width-w)/2,b.Top+(b.Height-h)/2,w,h,0x14);
        }

        ImageSource Picture(bool live)
        {
            DateTime time=live?panel.Options.SkyTime(DateTime.UtcNow):Program.Moonlight;
            var scene=new Valley(Program.Root,panel.Options,time);
            scene.Update(-3);
            return scene.Image;
        }

        void Go(int page)
        {
            panel.Page=page;
            if (page!=5 && page!=3) box.Opacity=1;
            MarkSettings();
            CheckUpdates(false);
            panel.Notice=null;
            panel.Enter=0;
            entered=clock.Elapsed.TotalSeconds;
            panel.LayoutControls();
            heartbeat.Start();
        }

        void Choose(string id)
        {
            if (revealing || panel.Busy) return;
            var p = panel.Options;
            try
            {
                if (id.StartsWith("lang-"))
                {
                    p.Language=Ui.LanguageTag=Ui.Normalize(id.Substring(5));
                    RefreshUpdate();
                    Go(languageReturn);
                    if (panel.Page==3 && !panel.Demo) Install.Update(folder,p);
                    return;
                }
                switch (id)
                {
                    case "close": Close(); return;
                    case "languages": languageReturn=panel.Page; Go(5); return;
                    case "return": Go(languageReturn); return;
                    case "updates": CheckUpdates(true); return;
                    case "back": Go(panel.Page-1); return;
                    case "home": Go(0); return;
                    case "next": Go(panel.Page+1); return;
                    case "play": Begin(false); return;
                    case "finish":
                        if (panel.Setup)
                        {
                            panel.Busy=true;
                            panel.InvalidateVisual();
                            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(Commit));
                        }
                        else Begin(false);
                        return;
                    case "screen":
                        panel.Display=(panel.Display+1)%panel.Displays.Length;
                        var bounds=panel.Displays[panel.Display].Bounds;
                        p.X=bounds.Left; p.Y=bounds.Top;
                        break;
                    case "detail": p.Eco=false; break;
                    case "eco": p.Eco=true; break;
                    case "night": p.Night=!p.Night; break;
                    case "motion": p.Reduced=!p.Reduced; break;
                    case "touch": p.Touch=!p.Touch; break;
                    case "petals": p.Petals=!p.Petals; break;
                    case "flies": p.Fireflies=!p.Fireflies; break;
                    case "stars": p.Stars=!p.Stars; break;
                    case "startup":
                        if(panel.Installed) Install.Login(!panel.Startup);
                        panel.Startup=!panel.Startup;
                        break;
                    case "apply":
                        if (panel.Demo && panel.Setup) { Go(2); return; }
                        if (panel.Active && !panel.Demo)
                        {
                            if (Install.OwnsWallpaper(folder)) Install.Stop();
                            panel.Active=false;
                        }
                        else
                        {
                            p.Save(folder);
                            Install.Start(folder,0);
                            panel.Active=true;
                            panel.Demo=false;
                            MarkSettings();
                        }
                        panel.LayoutControls();
                        return;
                    default:
                        if(id.StartsWith("fps")) p.Fps=int.Parse(id.Substring(3));
                        break;
                }
                if (panel.Page==3 && !panel.Demo) Install.Update(folder,p);
                if (id=="night" || id=="detail" || id=="eco" || id=="stars" || id=="flies" || id=="petals")
                    panel.Landscape=Picture(true);
                panel.InvalidateVisual();
            }
            catch(Exception e) { MessageBox.Show(this,e.Message,Title); }
        }

        void Commit()
        {
            try
            {
                Install.Commit(panel.Options,panel.Startup);
                folder=Install.Home;
                panel.Installed=true;
                panel.Setup=false;
                panel.Demo=false;
                panel.Busy=false;
                Begin(true);
            }
            catch (Exception e)
            {
                panel.Busy=false;
                panel.InvalidateVisual();
                MessageBox.Show(this,e.Message,Title);
            }
        }

        void Launch(long ticks)
        {
            started=true;
            Install.Start(folder,ticks);
            panel.Active=true;
        }

        void Begin(bool start)
        {
            launch=start;
            started=false;
            if (panel.Options.Reduced && (start || panel.Page==2))
            {
                if (start) Launch(0);
                panel.Landscape=Picture(true);
                Go(3);
                return;
            }
            var now=DateTime.UtcNow;
            curtain.Scene=new Valley(folder,panel.Options,panel.Options.SkyTime(now));
            curtain.Scene.Update(-3);
            revealing=true;
            bool grow=panel.Page==2;
            if (grow) Go(4);
            double delay=grow?2.26:0;
            begin=clock.Elapsed.TotalSeconds+delay;
            impact=DateTime.UtcNow.AddSeconds(Reveal.Impact+delay).Ticks;
            box.Width=ActualWidth;
            box.Height=ActualHeight;
            box.IsHitTestVisible=false;
            curtain.Opacity=1;
            curtain.Visibility=Visibility.Visible;
            Place(true);
            Topmost=!testing;
            heartbeat.Start();
        }

        void Finish()
        {
            ReleaseGate();
            revealing=false;
            Topmost=false;
            curtain.Visibility=Visibility.Collapsed;
            box.Opacity=1;
            box.Width=box.Height=double.NaN;
            box.IsHitTestVisible=true;
            Place(false);
            if (launch && !started)
            {
                try { Launch(0); }
                catch(Exception e) { MessageBox.Show(this,e.Message,Title); }
            }
            if (curtain.Scene!=null) panel.Landscape=curtain.Scene.Image;
            curtain.Scene=null;
            Go(3);
            if (testing)
            {
                Choose("petals"); Choose("touch"); Choose("fps24");
                if(panel.Options.Petals || panel.Options.Touch || panel.Options.Fps!=24)
                    System.Windows.Application.Current.Shutdown(3);
                else Close();
            }
        }

        void Tick(object sender,EventArgs e)
        {
            double now=clock.Elapsed.TotalSeconds;
            if (now-last < (revealing && now>=begin ? 1.0/64 : 1.0/30)) return;
            last=now;
            if (revealing)
            {
                double t=(now-begin)*(testing?3:1);
                if (panel.Page==4 && t<.55)
                {
                    panel.Growth=now-entered;
                    panel.InvalidateVisual();
                }
                box.Opacity=1-Art.Ease(t/.50);
                curtain.Seconds=Math.Max(0,t);
                // Start once the lake covers the desktop, leaving time to build
                // the renderer behind the moving camera on slower machines.
                if (launch && !started && t>=Reveal.Impact+1.15)
                {
                    try
                    {
                        gate=new RevealGate(impact);
                        Launch(impact);
                    }
                    catch(Exception ex)
                    {
                        launch=false;
                        Finish();
                        MessageBox.Show(this,ex.Message,Title);
                        return;
                    }
                }
                double fade=gate==null ? (t-Reveal.Duration+RevealGate.FadeSeconds)/RevealGate.FadeSeconds
                    : gate.Fade(t,Reveal.Duration);
                curtain.Opacity=1-Art.Ease(fade);
                curtain.InvalidateVisual();
                if (fade>=1) Finish();
                else if (gate!=null && t>Reveal.Duration+8)
                {
                    // A failed launch must never leave a topmost overlay stuck.
                    Finish();
                    panel.Active=Install.OwnsWallpaper(folder);
                    panel.Notice=Ui.Delayed;
                    panel.LayoutControls();
                }
                return;
            }
            panel.Time=now;
            panel.Enter=Art.Ease((now-entered)/.36);
            if(panel.Page==3 || panel.Page==5)
            {
                box.Opacity=panel.Enter;
                if(panel.Enter==1) heartbeat.Stop();
            }
            else if(panel.Options.Reduced && panel.Enter==1) heartbeat.Stop();
            panel.InvalidateVisual();
        }

        sealed class Curtain : FrameworkElement
        {
            public Valley Scene;
            public double Seconds;
            protected override void OnRender(DrawingContext g)
            {
                if (Scene!=null) Reveal.Paint(g,Scene,Seconds,ActualWidth,ActualHeight);
            }
        }
    }
}
