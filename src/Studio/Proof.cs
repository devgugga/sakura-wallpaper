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
            var options = new Preferences { Language="en" };
            var valley = new Valley(Program.Root,options,Program.Moonlight);
            valley.Update(-3);
            var p = new PanelView { Landscape = valley.Image, Options=options, Setup=true };
            for(int i=0;i<4;i++)
            {
                p.Page=i; p.Installed=i==3; p.Active=i==3;
                p.LayoutControls();
                Save("ui"+i,900,560,p.Draw);
            }
            if (!film)
            {
                foreach (string tag in Ui.Tags)
                {
                    Ui.LanguageTag=tag;
                    p.UpdateLabel=Ui.Check;
                    foreach (int page in new[]{0,1,2,3,5})
                    {
                        p.Page=page;
                        p.LayoutControls();
                        Save("ui-"+tag+"-"+page,900,560,p.Draw);
                    }
                }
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
            for (int f=0;f<608;f++)
            {
                double t=f/30.0;
                int page=t<2.8?0:t<5?1:t<7.1?2:t<9.88?4:3;
                double age=t-9.36;
                p.Growth=Math.Max(0,t-7.1);
                if (p.Page!=page)
                {
                    p.Page=page;
                    p.Installed=page==3;
                    p.Active=page==3;
                    p.LayoutControls();
                }
                var visual = new DrawingVisual();
                using(var g=visual.RenderOpen())
                {
                    g.DrawRectangle(glow,null,new Rect(0,0,width,height));
                    Art.Glow(g,1340,60,980,680,0x145b8f,.35);
                    Art.Glow(g,118,759,970,650,0x9e3b59,.23);
                    if (age>=0) Reveal.Paint(g,valley,age,width,height);
                    double appear=page==3? Art.Ease((age-8.26)/.54) : 1-Art.Ease(age/.47);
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
