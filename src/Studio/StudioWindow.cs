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
        int pickerReturn;
        Forms.Screen[] displays;
        Updates release;
        bool checkedUpdates, updateBusy;
        string updateState;

        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string className,string title);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window,int message,IntPtr w,IntPtr l);

        void Contemplate()
        {
            int pid=Install.WallpaperId(folder), owner;
            IntPtr tray=FindWindow(Playback.TrayClass,Playback.TrayTitle(pid));
            if (pid==0 || tray==IntPtr.Zero || GetWindowThreadProcessId(tray,out owner)==0 || owner!=pid)
                throw new InvalidOperationException(Ui.Delayed);
            AllowSetForegroundWindow(pid);
            if (!PostMessage(tray,Playback.FullScreenMessage,IntPtr.Zero,IntPtr.Zero))
                throw new InvalidOperationException(Ui.Delayed);
        }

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
                else if (manual && Notice.Ask(new WindowInteropHelper(this).Handle,
                    "Sakura "+release.Tag,Ui.Confirm,Ui.UpdateAction))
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
                if (manual && IsVisible) ShowError(Ui.Network);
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
            if (!testing && (panel.Page==3 || panel.Page==PanelView.NewsPage) && !panel.Demo)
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
            if (menu) SyncPlayback();
            panel.Options=panel.Setup ? new Preferences() : Preferences.Load(folder);
            if (panel.Setup && Install.Exists) panel.Options=Preferences.Load(Install.Home);
            Ui.LanguageTag=panel.Options.Language;
            RefreshUpdate();
            if (!SystemParameters.ClientAreaAnimation) panel.Options.Reduced=true;
            panel.Startup=(panel.Installed || panel.Setup) && Install.AtLogin;
            RefreshDisplays();
            panel.Chosen=Choose;
            panel.BeginSearch();
            panel.Page=menu?3:0;
            if (panel.Installed && mode=="--updated")
            {
                panel.Page=PanelView.NewsPage;
                pickerReturn=3;
            }
            panel.Landscape=Picture(menu);
            panel.LayoutControls();
            Loaded += delegate
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplaysChanged;
                Place(false);
                MarkSettings();
                entered=clock.Elapsed.TotalSeconds;
                heartbeat.Start();
                if (panel.Setup && Install.Exists) { Existing(); return; }
                CheckUpdates(false);
                RefreshWeather();
                if (testing) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async delegate {
                    Choose("languages"); Choose("lang-ja");
                    if (panel.Page!=0 || Ui.LanguageTag!="ja" || panel.Enter!=1 || box.Opacity!=1)
                        throw new Exception("Language selection failed.");
                    Choose("next"); Choose("screen");
                    if (panel.Page!=PanelView.DisplaysPage || panel.Enter!=1 || box.Opacity!=1)
                        throw new Exception("Display picker failed.");
                    if (displays.Length>1)
                    {
                        if (panel.Stretch!=1)
                        {
                            Choose("mode-2");
                            for (int i=0; panel.Panorama==null && i<80; i++)
                                await System.Threading.Tasks.Task.Delay(40);
                            if (panel.Mode!=DisplayMode.Span || panel.Panorama==null || !panel.Panorama.IsFrozen)
                                throw new Exception("Panorama preview failed.");
                        }
                        Choose("mode-1");
                        if(panel.Mode!=DisplayMode.Duplicate) throw new Exception("Duplicate mode failed.");
                    }
                    Choose("display-0"); Choose("return");
                    if (panel.Page!=1 || panel.Mode!=DisplayMode.Single || panel.Enter!=1 || box.Opacity!=1)
                        throw new Exception("Display selection failed.");
                    Choose("eco"); Choose("next");
                    panel.Options.Reduced=false;
                    Choose("finish");
                }));
            };
            Activated += delegate {
                if (panel.Page!=PanelView.CityPage && (panel.Page==3 || (Picker(panel.Page) && pickerReturn==3)) && !panel.Demo && !revealing)
                {
                    SyncPlayback();
                    panel.LayoutControls();
                    panel.InvalidateVisual();
                }
            };
            Closed += delegate {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
                heartbeat.Stop();
                poll.Stop();
                ReleaseGate();
            };
            Closing += delegate(object sender,System.ComponentModel.CancelEventArgs e)
            {
                RemoveProp(new WindowInteropHelper(this).Handle,Preferences.StudioWindow);
                if (revealing && launch && !started)
                {
                    try { Launch(0); }
                    catch(Exception error) { e.Cancel=true; Finish(); ShowError(error.Message); }
                }
            };
            heartbeat.Tick += Tick;
            poll.Tick += delegate { RefreshWeather(); };
            KeyDown += delegate(object sender,KeyEventArgs e) {
                if (panel.Error!=null)
                {
                    if (e.Key==Key.Escape || e.Key==Key.Enter) { e.Handled=true; Choose("dismiss"); }
                    return;
                }
                if(e.Key==Key.Escape)
                {
                    e.Handled=true;
                    if (e.IsRepeat) return;
                    if (revealing) Finish();
                    else if (panel.Page==PanelView.CityPage) Go(PanelView.WeatherPage);
                    else if (Picker(panel.Page)) Go(pickerReturn);
                    else Close();
                }
                if(e.Key==Key.Enter && !Picker(panel.Page) && !revealing && !(Keyboard.FocusedElement is Button))
                    Choose(panel.Page<2?"next":panel.Page==2?"finish":"close");
            };
            MouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                if (!revealing && e.LeftButton==MouseButtonState.Pressed && !(e.Source is Button) && !(e.Source is TextBox) && !panel.Search.IsMouseOver) DragMove();
            };
        }

        void Existing()
        {
            if (Notice.Ask(new WindowInteropHelper(this).Handle,
                "Sakura "+Install.Version,Ui.Upgrade,Ui.UpdateAction))
            {
                try
                {
                    string studio=Path.Combine(Install.Home,"Sakura.Studio.exe");
                    string previous=File.Exists(studio) ? FileVersionInfo.GetVersionInfo(studio).ProductVersion : null;
                    Install.Upgrade();
                    Install.Run(Install.Home,"Sakura.Studio.exe",previous==Install.Version?"--settings":"--updated");
                }
                catch(Exception e) { ShowError(e.Message); return; }
            }
            Close();
        }

        void SyncPlayback()
        {
            int pid=Install.WallpaperId(folder);
            panel.Active=pid!=0;
            panel.Frozen=Playback.Paused(pid,false);
        }

        void ShowError(string message,string title=null)
        {
            panel.ErrorTitle=title ?? Ui.ErrorTitle;
            panel.Error=message;
            panel.LayoutControls();
        }

        void SaveChanges(Preferences previous)
        {
            try
            {
                Install.Update(folder,panel.Options);
                panel.Notice=null;
            }
            catch (Exception error)
            {
                panel.Options=previous;
                Ui.LanguageTag=previous.Language;
                RefreshUpdate();
                RefreshDisplays();
                ShowError(error.Message,Ui.SaveFailed);
            }
        }

        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        void RefreshDisplays()
        {
            // Match the per-monitor coordinates used by the desktop windows.
            var previous=SetThreadDpiAwarenessContext((IntPtr)(-4));
            try
            {
                var screens=Forms.Screen.AllScreens;
                if (screens.Length==0) return;
                displays=screens;
                var bounds=Array.ConvertAll(displays,s=>s.Bounds);
                panel.SetDisplays(bounds,Math.Max(0,Array.FindIndex(displays,s=>s.Primary)));
            }
            finally { if (previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
        }

        void DisplaysChanged(object sender,EventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (!IsLoaded) return;
                RefreshDisplays();
                if (panel.Page==PanelView.DisplaysPage) PreparePanorama();
                curtain.Slice=panel.Slice(panel.Display);
                panel.LayoutControls();
                Place(revealing);
            }));
        }

        void Place(bool full)
        {
            var hwnd=new WindowInteropHelper(this).Handle;
            var screen=displays[panel.Display];
            var b=full?screen.Bounds:screen.WorkingArea;
            double scale=Math.Min(Math.Min((b.Width-30)/900.0,(b.Height-30)/560.0),
                Math.Max(GetDpiForWindow(hwnd)/96.0, Math.Min(b.Width/1840.0,b.Height/1130.0)));
            int w=full?b.Width:(int)(900*scale), h=full?b.Height:(int)(560*scale);
            var previous=SetThreadDpiAwarenessContext((IntPtr)(-4));
            try { SetWindowPos(hwnd,IntPtr.Zero,b.Left+(b.Width-w)/2,b.Top+(b.Height-h)/2,w,h,0x14); }
            finally { if (previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
        }

        ImageSource Picture(bool live)
        {
            DateTime time=live?panel.Options.SkyTime(DateTime.UtcNow):Program.Moonlight;
            var scene=new Valley(Program.Root,panel.Options,time);
            scene.Update(-3);
            return scene.Image;
        }

        int pictureGeneration;
        async void RefreshPicture()
        {
            // Coalesce rapid switches. The desktop receives every committed
            // setting immediately and never waits for the Studio thumbnail.
            int request=++pictureGeneration;
            await System.Threading.Tasks.Task.Delay(80);
            if (request!=pictureGeneration || !IsLoaded || revealing) return;
            var options=panel.Options.Copy();
            try
            {
                var image=await System.Threading.Tasks.Task.Run(() =>
                    Thumbnail(options,options.SkyTime(DateTime.UtcNow),1));
                if (request==pictureGeneration && IsLoaded && !revealing)
                {
                    panel.Landscape=image;
                    panel.InvalidateVisual();
                }
            }
            catch (Exception e) { if (request==pictureGeneration && IsLoaded) ShowError(e.Message); }
        }

        static ImageSource Thumbnail(Preferences options,DateTime time,double stretch)
        {
            var scene=new Valley(Program.Root,options,time,stretch);
            scene.Update(-3);
            scene.Image.Freeze();
            return scene.Image;
        }

        int previewGeneration;
        async void PreparePanorama()
        {
            int request=++previewGeneration;
            panel.Panorama=null;
            double stretch=panel.Stretch;
            if (stretch==1) return;
            // Prepare the thumbnail independently of the desktop renderer.
            var options=panel.Options.Copy();
            options.Eco=true;
            DateTime time=pickerReturn==3 ? options.SkyTime(DateTime.UtcNow) : Program.Moonlight;
            try
            {
                var image=await System.Threading.Tasks.Task.Run(() => Thumbnail(options,time,stretch));
                if (request==previewGeneration && panel.Page==PanelView.DisplaysPage && IsLoaded)
                {
                    panel.Panorama=image;
                    panel.InvalidateVisual();
                }
            }
            catch (Exception e) { Trace.WriteLine(e); }
        }

        readonly WeatherFeed weather = new WeatherFeed();
        int locationRequest;
        readonly DispatcherTimer poll = new DispatcherTimer { Interval=TimeSpan.FromSeconds(1) };

        void RefreshWeather()
        {
            if (testing || panel.Demo) return;
            var p = panel.Options;
            var sample = weather.Poll(p, DateTime.UtcNow);
            if (p.Current != sample)
            {
                p.Current = sample;
                RefreshPicture();
            }
            panel.Fetching = weather.Loading;
            panel.InvalidateVisual();
            if (p.Weather == WeatherMode.Live) poll.Start(); else poll.Stop();
        }

        readonly Lazy<System.Threading.Tasks.Task<CityCatalog>> places =
            new Lazy<System.Threading.Tasks.Task<CityCatalog>>(() => System.Threading.Tasks.Task.Run(() => new CityCatalog()));

        async void OpenCities()
        {
            panel.Search.Clear();
            panel.SetResults(new int[0]);
            Go(PanelView.CityPage);
            panel.Search.Focus();
            try
            {
                panel.Catalog = await places.Value;
                if (IsLoaded && panel.Page==PanelView.CityPage) panel.Query();
            }
            catch (Exception error)
            {
                if (IsLoaded && panel.Page==PanelView.CityPage) ShowError(error.Message);
            }
        }

        // A v0.7 preference has only the rounded cell. Resolve its label when
        // Weather is opened without requesting a new Windows fix or saving it.
        async void ResolvePrevious()
        {
            var previous=panel.Options.Region;
            if (previous==null || previous.City.Length>0) return;
            int request=locationRequest;
            try
            {
                var catalog=await places.Value;
                var area=catalog.Nearest(previous.North*.1,previous.East*.1);
                if (request!=locationRequest || !IsLoaded || panel.Options.Region!=previous) return;
                panel.Options.Region=area;
                panel.InvalidateVisual();
            }
            catch (Exception e) { Trace.WriteLine(e); }
        }

        static WeatherRegion Locate(CityCatalog catalog)
        {
            // The watcher lives for one explicit request. Nothing outside this
            // method sees the original fix, and denied access has no IP fallback.
            using (var watcher = new System.Device.Location.GeoCoordinateWatcher())
            {
                if (!watcher.TryStart(false, TimeSpan.FromSeconds(12))) return null;
                for (int i = 0; i < 30; i++)
                {
                    if (watcher.Permission == System.Device.Location.GeoPositionPermission.Denied) break;
                    var position = watcher.Position;
                    var fix = position.Location;
                    if (fix != null && !fix.IsUnknown && position.Timestamp >= DateTimeOffset.UtcNow.AddHours(-1))
                        return catalog.Nearest(fix.Latitude,fix.Longitude);
                    System.Threading.Thread.Sleep(200);
                }
                return null;
            }
        }

        async void UseLocation()
        {
            if (panel.Finding || testing) return;
            int request = ++locationRequest;
            panel.Finding = true;
            panel.LocationError = null;
            panel.InvalidateVisual();
            WeatherRegion area = null;
            try
            {
                var catalog=await places.Value;
                if (request!=locationRequest || !IsLoaded) return;
                area = await System.Threading.Tasks.Task.Run(() => Locate(catalog));
            }
            catch (Exception) { }
            if (request != locationRequest || !IsLoaded) return;
            panel.Finding = false;
            if (area == null)
            {
                panel.LocationError = Ui.LocationUnavailable;
                panel.InvalidateVisual();
                return;
            }
            ApplyWeather(panel.Options.Weather, area);
        }

        void ApplyWeather(WeatherMode mode, WeatherRegion area)
        {
            var previous = panel.Options.Copy();
            panel.LocationError = null;
            panel.Options.Region = area;
            panel.Options.Weather = mode;
            if (!panel.Demo) SaveChanges(previous);
            RefreshWeather();
            panel.InvalidateVisual();
            RefreshPicture();
        }

        static bool Picker(int page)
        {
            return page==PanelView.NewsPage || page==PanelView.LanguagesPage || page==PanelView.DisplaysPage || page==PanelView.SeasonsPage || page==PanelView.WeatherPage || page==PanelView.CityPage;
        }

        void Go(int page)
        {
            // A picker is part of the current panel. Never replay the startup
            // opacity or slide when opening it, picking an item or going back.
            bool stable=Picker(page) || Picker(panel.Page);
            if (page != PanelView.WeatherPage)
            {
                locationRequest++;
                panel.Finding = false;
                panel.LocationError = null;
            }
            panel.Page=page;
            if (page==PanelView.WeatherPage) ResolvePrevious();
            box.Opacity=page==3 && !stable ? 0 : 1;
            MarkSettings();
            CheckUpdates(false);
            panel.Notice=null;
            panel.Enter=stable?1:0;
            entered=clock.Elapsed.TotalSeconds-(stable?.36:0);
            panel.LayoutControls();
            heartbeat.Start();
        }

        void Choose(string id)
        {
            if (revealing || panel.Busy) return;
            if (panel.Error!=null)
            {
                if (id=="dismiss") { panel.Error=null; panel.LayoutControls(); }
                return;
            }
            var p = panel.Options;
            var previous=p.Copy();
            try
            {
                if (panel.Page==PanelView.CityPage && id.StartsWith("city-"))
                {
                    if (id=="city-back") { Go(PanelView.WeatherPage); return; }
                    if (id=="city-prev" || id=="city-next")
                    {
                        panel.MoveSelection(id=="city-prev" ? -5 : 5);
                        panel.Search.Focus();
                        return;
                    }
                    int row;
                    if (!int.TryParse(id.Substring(5),out row)) return;
                    var selected=panel.Selection(row);
                    if (selected!=null)
                    {
                        ApplyWeather(p.Weather,selected);
                        if (panel.Error==null) Go(PanelView.WeatherPage);
                    }
                    return;
                }
                if (panel.Page==PanelView.WeatherPage && id.StartsWith("weather-"))
                {
                    ApplyWeather((WeatherMode)int.Parse(id.Substring(8)), p.Region);
                    return;
                }
                if (panel.Page==PanelView.SeasonsPage && id.StartsWith("season-"))
                {
                    p.Season=(Season)int.Parse(id.Substring(7));
                    if (!panel.Demo) SaveChanges(previous);
                    panel.InvalidateVisual();
                    RefreshPicture();
                    return;
                }
                if (id.StartsWith("lang-"))
                {
                    p.Language=Ui.LanguageTag=Ui.Normalize(id.Substring(5));
                    RefreshUpdate();
                    Go(pickerReturn);
                    if (panel.Page==3 && !panel.Demo) SaveChanges(previous);
                    return;
                }
                if (panel.Page==PanelView.DisplaysPage && (id.StartsWith("display-") || id.StartsWith("mode-")))
                {
                    if (id.StartsWith("display-"))
                        panel.SelectDisplay(DisplayMode.Single,int.Parse(id.Substring(8)));
                    else panel.SelectDisplay((DisplayMode)int.Parse(id.Substring(5)),panel.Display);
                    if (pickerReturn==3 && !panel.Demo) SaveChanges(previous);
                    return;
                }
                switch (id)
                {
                    case "close": Close(); return;
                    case "weather": pickerReturn=panel.Page; Go(PanelView.WeatherPage); RefreshWeather(); return;
                    case "cities": OpenCities(); return;
                    case "geonames": Process.Start("https://www.geonames.org/"); return;
                    case "locate": UseLocation(); return;
                    case "reset-place":
                        locationRequest++;
                        panel.Finding=false;
                        ApplyWeather(p.Weather,null);
                        if (panel.Error==null) Go(PanelView.WeatherPage);
                        return;
                    case "open-meteo": Process.Start("https://open-meteo.com/"); return;
                    case "data-license": Process.Start("https://creativecommons.org/licenses/by/4.0/"); return;
                    case "seasons": pickerReturn=panel.Page; Go(PanelView.SeasonsPage); return;
                    case "languages": pickerReturn=panel.Page; Go(PanelView.LanguagesPage); return;
                    case "return": Go(pickerReturn); return;
                    case "storm-preview": Install.Run(folder,"Sakura.exe","--after-storm"); return;
                    case "contemplate": Contemplate(); return;
                    case "news": pickerReturn=3; Go(PanelView.NewsPage); return;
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
                        RefreshDisplays();
                        pickerReturn=panel.Page;
                        Go(PanelView.DisplaysPage);
                        PreparePanorama();
                        return;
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
                        panel.InvalidateVisual();
                        return;
                    case "apply":
                        if (panel.Demo && panel.Setup) { Go(2); return; }
                        if (panel.Active && !panel.Demo)
                        {
                            int pid=Install.WallpaperId(folder);
                            panel.Active=pid!=0;
                            if (panel.Active) panel.Frozen=Playback.Paused(pid,true);
                        }
                        else
                        {
                            p.Save(folder);
                            Install.Start(folder,0);
                            panel.Active=true;
                            panel.Frozen=false;
                            panel.Demo=false;
                            MarkSettings();
                        }
                        panel.LayoutControls();
                        return;
                    default:
                        if(id.StartsWith("fps")) p.Fps=int.Parse(id.Substring(3));
                        break;
                }
                if (panel.Page==3 && !panel.Demo) SaveChanges(previous);
                if (id=="night" || id=="detail" || id=="eco" || id=="stars" || id=="flies" || id=="petals")
                    RefreshPicture();
                panel.InvalidateVisual();
            }
            catch(Exception e) { ShowError(e.Message); }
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
                ShowError(e.Message);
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
            curtain.Scene=new Valley(folder,panel.Options,panel.Options.SkyTime(now),
                panel.Mode==DisplayMode.Span ? panel.Stretch : 1);
            curtain.Scene.Update(-3);
            curtain.Slice=panel.Slice(panel.Display);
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
                catch(Exception e) { ShowError(e.Message); }
            }
            if (curtain.Scene!=null && panel.Mode!=DisplayMode.Span) panel.Landscape=curtain.Scene.Image;
            curtain.Scene=null;
            Go(3);
            if (testing)
            {
                Choose("languages"); Choose("lang-fr");
                if (panel.Page!=3 || panel.Enter!=1 || box.Opacity!=1 || Ui.LanguageTag!="fr")
                    throw new Exception("Settings language transition failed.");
                Choose("petals"); Choose("touch"); Choose("fps24");
                if(panel.Options.Petals || panel.Options.Touch || panel.Options.Fps!=24)
                    System.Windows.Application.Current.Shutdown(3);
                else CheckLiveSettings();
            }
        }

        void CheckLiveSettings()
        {
            folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Sakura-"+Guid.NewGuid().ToString("N"))).FullName;
            string ini=Path.Combine(folder,"Sakura.ini");
            try
            {
                panel.Demo=false;
                Choose("news");
                if (panel.Page!=PanelView.NewsPage || box.Opacity!=1) throw new Exception("Release notes failed.");
                Choose("return");
                if (panel.Page!=3) throw new Exception("Release notes did not return to settings.");
                Choose("seasons"); Choose("season-3"); Choose("return");
                if (panel.Page!=3 || Preferences.Load(folder).Season!=Season.Autumn || box.Opacity!=1)
                    throw new Exception("Season selection failed.");
                Choose("weather"); Choose("weather-4"); Choose("return");
                if (panel.Page!=3 || Preferences.Load(folder).Weather!=WeatherMode.Storm || box.Opacity!=1)
                    throw new Exception("Weather selection failed.");
                var placesDb=places.Value.GetAwaiter().GetResult();
                var fix=placesDb.Nearest(-23.5505,-46.6333);
                if (fix.City!="São Paulo" || fix.Manual || fix.North!=-236 || placesDb.Nearest(0,0).City!="")
                    throw new Exception("Estimated city lookup failed.");
                var filtered=placesDb.Search("sao paulo, SP");
                if (filtered.Length==0 || placesDb.Name(filtered[0])!="São Paulo" ||
                    placesDb.Search("Santa Maria, RS").Length==0 || placesDb.Search("zzzznone").Length!=0)
                    throw new Exception("Offline city search failed.");
                Choose("weather"); Choose("cities");
                panel.Search.Text="Springfield";
                panel.SetResults(placesDb.Search(panel.Search.Text));
                Choose("city-next");
                if (panel.Selection(0)==null || panel.Selection(0).City!="Springfield")
                    throw new Exception("Pagination failed.");
                panel.Search.Text="Tokyo";
                panel.SetResults(placesDb.Search(panel.Search.Text));
                Choose("city-0");
                var city=Preferences.Load(folder);
                if (panel.Page!=PanelView.WeatherPage || city.Region==null || !city.Region.Manual ||
                    city.Region.ZoneId!="Tokyo Standard Time" || city.Weather!=WeatherMode.Storm)
                    throw new Exception("Manual city selection failed.");
                Choose("cities"); Choose("city-back");
                if (panel.Page!=PanelView.WeatherPage || panel.Options.Region==null)
                    throw new Exception("Back lost the selected city.");
                Choose("cities"); Choose("reset-place"); Choose("return");
                if (panel.Page!=3 || Preferences.Load(folder).Region!=null)
                    throw new Exception("City reset failed.");
                Choose("fps30");
                if (Preferences.Load(folder).Fps!=30) throw new Exception("Automatic save failed.");
                using (File.Open(ini,FileMode.Open,FileAccess.Read,FileShare.Read)) Choose("fps15");
                if (panel.Error==null || panel.Options.Fps!=30 || Preferences.Load(folder).Fps!=30)
                    throw new Exception("Settings rollback failed.");
                Choose("dismiss"); Choose("fps15");
                if (panel.Error!=null || Preferences.Load(folder).Fps!=15) throw new Exception("Save recovery failed.");
                Close();
            }
            finally { File.Delete(ini); Directory.Delete(folder); }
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
                        ShowError(ex.Message);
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
            if(panel.Page==3 || Picker(panel.Page))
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
            public Rect Slice;
            protected override void OnRender(DrawingContext g)
            {
                if (Scene!=null) Reveal.Paint(g,Scene,Seconds,ActualWidth,ActualHeight,Slice);
            }
        }
    }
}
