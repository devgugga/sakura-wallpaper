using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sakura.Application;

namespace Sakura.Studio
{
    // Deterministic review renders. No desktop pixels are read.
    static class Proof
    {
        static void Save(string name,int w,int h,Action<DrawingContext> draw)
        {
            var bitmap = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var g = visual.RenderOpen()) draw(g);
            bitmap.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var f=File.Create(Path.Combine(Program.Root,name+".png"))) png.Save(f);
        }
        public static void Run(bool film)
        {
            Ui.LanguageTag="en";
            var options = new Preferences { Language="en", Season=Season.Spring };
            var valley = new Valley(Program.Root,options,Program.Moonlight);
            valley.Update(-3);
            var p = new PanelView { Landscape = valley.Image, Options=options, Setup=true };
            // Fixed side-by-side example keeps documentation independent of
            // the build machine, including headless single-display runners.
            p.SetDisplays(new[] { new System.Drawing.Rectangle(0,0,3840,2160),
                new System.Drawing.Rectangle(-1920,772,1920,1080) },0);
            for(int i=0;i<4;i++)
            {
                p.Page=i; p.Installed=i==3; p.Active=i==3;
                p.LayoutControls();
                Save("ui"+i,900,560,p.Draw);
            }
            if (!film)
            {
                using (var notice=new Notice.Card("Sakura "+Install.Version,Ui.Upgrade,Ui.UpdateAction))
                using (var image=new System.Drawing.Bitmap(notice.Width,notice.Height))
                {
                    notice.Opacity=0;
                    notice.Show();
                    notice.DrawToBitmap(image,notice.ClientRectangle);
                    notice.Close();
                    image.Save(Path.Combine(Program.Root,"ui-update.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                Ui.LanguageTag="pt-BR";
                using (var notice=new Notice.Card("Sakura v"+Install.Version,Ui.Confirm,Ui.UpdateAction))
                using (var image=new System.Drawing.Bitmap(notice.Width,notice.Height))
                {
                    notice.Opacity=0;
                    notice.Show();
                    notice.DrawToBitmap(image,notice.ClientRectangle);
                    notice.Close();
                    image.Save(Path.Combine(Program.Root,"ui-update-pt.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                Ui.LanguageTag="en";
                p.Frozen=true;
                p.LayoutControls();
                Save("ui-paused",900,560,p.Draw);
                p.ErrorTitle=Ui.SaveFailed;
                p.Error="The file is being used by another process.";
                p.LayoutControls();
                Save("ui-error",900,560,p.Draw);
                p.Frozen=false;
                p.Error=null;
            }
            var panorama = new Valley(Program.Root,options,Program.Moonlight,p.Stretch);
            panorama.Update(-3);
            p.Panorama=panorama.Image;
            if (!film)
            {
                p.Page=PanelView.DisplaysPage;
                p.SelectDisplay(DisplayMode.Span,0);
                p.LayoutControls();
                Save("ui-displays",900,560,p.Draw);
                Save("panorama",2048,576,dc=>dc.DrawImage(panorama.Image,new Rect(0,0,2048,576)));
                p.SelectDisplay(DisplayMode.Single,0);
                foreach (string tag in Ui.Tags)
                {
                    Ui.LanguageTag=tag;
                    p.UpdateLabel=Ui.Check;
                    foreach (int page in new[]{0,1,2,3,PanelView.LanguagesPage,PanelView.DisplaysPage,PanelView.SeasonsPage,PanelView.WeatherPage,PanelView.NewsPage})
                    {
                        p.Page=page;
                        p.LayoutControls();
                        Save("ui-"+tag+"-"+page,900,560,p.Draw);
                    }
                }
                p.Catalog=new CityCatalog();
                foreach (var language in new[]{"pt-BR","en"})
                {
                    Ui.LanguageTag=language;
                    options.Region=p.Catalog.Nearest(-22.90556,-47.06083);
                    p.Page=PanelView.WeatherPage;
                    p.LayoutControls();
                    Save("ui-"+language+"-location",900,560,p.Draw);
                    p.Page=PanelView.CityPage;
                    p.Search.Text=language=="pt-BR" ? "Santa Maria" : "Springfield";
                    p.SetResults(p.Catalog.Search(p.Search.Text));
                    p.LayoutControls();
                    Save("ui-"+language+"-cities",900,560,p.Draw);
                }
                options.Region=null;
                Ui.LanguageTag="en";
            }
            p.Page=4; p.Growth=1.86; p.LayoutControls();
            Save("tree",900,560,p.Draw);
            Save("blossom",640,640,delegate(DrawingContext g){ Art.Logo(g,320,320,640); });
            if (film) { Movie(p,valley); return; }
            int n=0;
            foreach(double t in new[]{.58,2.12,3.44,3.92,4.38,5.91,7.45})
            {
                Save("fx"+n++,960,540,delegate(DrawingContext g){
                    g.DrawRectangle(Art.Ink(0x141726),null,new Rect(0,0,960,540));
                    Reveal.Paint(g,valley,t,960,540);
                });
            }
        }
        // Keep the celestial lighting fixed so the calendar can advance
        // a year in sixteen seconds without flashing through lunar phases.
        public static void Year()
        {
            var art=new Rendering.Landscape(Path.Combine(Program.Root,"Sakura.bin"),false);
            var scene=new Rendering.CpuRenderer(art,Arrival.Seed);
            var world=new Arrival(art.Anchors).World;
            var output=Console.OpenStandardOutput();
            var bytes=new byte[art.Width*art.Height*4];
            var start=new DateTime(2026,10,16,15,0,0,DateTimeKind.Utc);
            for (int frame=0;frame<480;frame++)
            {
                scene.SetTime(Program.Moonlight,true,start.AddDays(365.0*frame/480));
                scene.Configure(world);
                world.Step();
                scene.Draw(world);
                Buffer.BlockCopy(scene.Pixels,0,bytes,0,bytes.Length);
                output.Write(bytes,0,bytes.Length);
            }
        }

        // Script ordinary pointer events into four settled scenes. No desktop capture.
        public static void Ecosystem()
        {
            var art = new Rendering.Landscape(Path.Combine(Program.Root, "Sakura.bin"), false);
            var scene = new Rendering.CpuRenderer(art, Arrival.Seed);
            var output = Console.OpenStandardOutput();
            var bytes = new byte[art.Width * art.Height * 4];
            foreach (Season season in new[] { Season.Spring, Season.Summer, Season.Autumn, Season.Winter })
            {
                scene.Options.Season = season;
                scene.SetTime(Program.Moonlight, true);
                var world = new Arrival(art.Anchors).World;
                var app = new Wallpaper(world, scene);
                scene.Configure(world);
                for (int i = 0; i < 870; i++) world.Step();
                for (int frame = 0; frame < 180; frame++)
                {
                    int t = frame - 52;
                    if (t >= 0 && t < 26)
                    {
                        if (season == Season.Summer) app.MovePointer(1090 + 16*t, 1238, 16, 2);
                        if (season == Season.Autumn) app.MovePointer(390 + 21*t, 1240, 21, 6);
                        if (season == Season.Winter) app.MovePointer(1270 + 28*t, 487 - 8*t, 28, -8);
                    }
                    app.Frame(Domain.World.StepSeconds);
                    Buffer.BlockCopy(scene.Pixels, 0, bytes, 0, bytes.Length);
                    output.Write(bytes, 0, bytes.Length);
                }
            }
        }

        public static void AfterStorm()
        {
            var art = new Rendering.Landscape(Path.Combine(Program.Root,"Sakura.bin"),false);
            var scene = new Rendering.CpuRenderer(art,Arrival.Seed);
            var world = new Arrival(art.Anchors).World;
            var time = StormTour.Morning;
            StormTour.Start(scene.Options,world);
            scene.SetTime(time,true);
            scene.Configure(world);
            var output = Console.OpenStandardOutput();
            var bytes = new byte[art.Width*art.Height*4];
            for (int f=0; f<660; f++)
            {
                if (f==StormTour.BreakFrame)
                {
                    scene.Options.Weather = WeatherMode.Clear;
                    scene.SetTime(time,true);
                    scene.Configure(world);
                }
                world.Step();
                scene.Draw(world);
                Buffer.BlockCopy(scene.Pixels,0,bytes,0,bytes.Length);
                output.Write(bytes,0,bytes.Length);
            }
        }

        public static void Weather()
        {
            var art = new Rendering.Landscape(Path.Combine(Program.Root,"Sakura.bin"),false);
            var scene = new Rendering.CpuRenderer(art,Arrival.Seed);
            var output = Console.OpenStandardOutput();
            var bytes = new byte[art.Width*art.Height*4];
            foreach (Season season in new[]{ Season.Autumn, Season.Summer })
            {
                scene.Options.Season = season;
                scene.Options.Weather = WeatherMode.Clear;
                scene.SetTime(Program.Moonlight,true);
                var world = new Arrival(art.Anchors).World;
                scene.Configure(world);
                for (int i=0; i<112; i++) world.Step();
                for (int f=0; f<330; f++)
                {
                    if (f==76 || f==235)
                    {
                        scene.Options.Weather = f==76 ? WeatherMode.Storm : WeatherMode.Drizzle;
                        scene.SetTime(Program.Moonlight,true);
                        scene.Configure(world);
                    }
                    world.Step();
                    scene.Draw(world);
                    Buffer.BlockCopy(scene.Pixels,0,bytes,0,bytes.Length);
                    output.Write(bytes,0,bytes.Length);
                }
            }
        }

        static void Movie(PanelView p, Valley valley)
        {
            const int width = 1600, height = 900;
            var target = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            byte[] data = new byte[width*height*4];
            var glow = new LinearGradientBrush(Art.ColorOf(0x0b0f1d),Art.ColorOf(0x231f38),47);
            var poster = valley.Image.Clone();
            p.Landscape=poster;
            p.Installed=false;
            p.Page=0;
            p.LayoutControls();
            var output = Console.OpenStandardOutput();
            for (int f=0;f<735;f++)
            {
                double t=f/30.0;
                int page=t<2.8?0:t<5?1:t<7.1?2:t<9.88?4:t<20?3:PanelView.DisplaysPage;
                if (f==600) p.SelectDisplay(DisplayMode.Duplicate,0);
                if (f==660) p.SelectDisplay(DisplayMode.Span,0);
                double age=t-9.36;
                p.Growth=Math.Max(0,t-7.1);
                if (p.Page!=page)
                {
                    p.Page=page;
                    p.Installed=p.Active=page==3 || page==PanelView.DisplaysPage;
                    p.LayoutControls();
                }
                var visual = new DrawingVisual();
                using(var g=visual.RenderOpen())
                {
                    g.DrawRectangle(glow,null,new Rect(0,0,width,height));
                    Art.Glow(g,1340,60,980,680,0x145b8f,.35);
                    Art.Glow(g,118,759,970,650,0x9e3b59,.23);
                    if (age>=0) Reveal.Paint(g,valley,age,width,height);
                    double appear=p.Installed? Art.Ease((age-8.26)/.54) : 1-Art.Ease(age/.47);
                    if (appear>0)
                    {
                        p.Time=t;
                        p.Enter=page==1?Art.Ease((t-2.8)/.33):page==2?Art.Ease((t-5)/.33):1;
                        if (page==3) p.Landscape=valley.Image;
                        g.PushOpacity(appear);
                        g.PushTransform(new TranslateTransform(260,114+(1-appear)*26));
                        g.PushTransform(new ScaleTransform(1.2,1.2));
                        for(int i=0;i<16;i++)
                            g.DrawRoundedRectangle(Art.Ink(0x000005,.045),null,new Rect(-i*2,12-i*1.6,900+4*i,560+3.2*i),22+i*2,22+i*2);
                        p.Draw(g);
                        g.Pop();g.Pop();g.Pop();
                    }
                }
                target.Render(visual);
                target.CopyPixels(data,width*4,0);
                output.Write(data,0,data.Length);
            }
        }
    }
}
