using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sakura.Application;
using Sakura.Rendering;

namespace Sakura.Studio
{
    static class Art
    {
        public const uint Pink = 0xffaac7, White = 0xfff5f7, Mist = 0xc2c8db;
        public static double Sat(double x) { return Math.Max(0, Math.Min(1, x)); }
        public static double Ease(double v) { v = Sat(v); return v * v * (3 - 2 * v); }
        public static Color ColorOf(uint c, double a = 1)
        {
            return Color.FromArgb((byte)(255 * Sat(a)), (byte)(c >> 16), (byte)(c >> 8), (byte)c);
        }
        public static SolidColorBrush Ink(uint c, double a = 1)
        {
            var b = new SolidColorBrush(ColorOf(c, a));
            b.Freeze();
            return b;
        }
        public static void Glow(DrawingContext g, double x, double y, double w, double h, uint color, double a)
        {
            var b = new RadialGradientBrush(ColorOf(color, a), ColorOf(color, 0));
            g.DrawEllipse(b, null, new Point(x, y), w, h);
        }
        public static void Line(DrawingContext g, double x, double y, double u, double v, uint c, double opacity = 1, double width = 1)
        {
            var pen = new Pen(Ink(c, opacity), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            g.DrawLine(pen, new Point(x,y), new Point(u,v));
        }
        public static void Text(DrawingContext g, string s, double x, double y, double size, uint color,
            string font = "Segoe UI", bool bold = false, bool center = false, double opacity = 1, double maxWidth = double.PositiveInfinity)
        {
            var face = new Typeface(new FontFamily(font), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Ink(color,opacity), 1.0);
            if (t.Width>maxWidth) t.SetFontSize(size*maxWidth/t.Width);
            if (center) x -= t.Width / 2;
            g.DrawText(t, new Point(x, y - t.Height / 2));
        }

        // The five petals are filled on a character lattice. A shallow cleft at
        // each tip and a dark vein keep the blossom legible at small sizes.
        static BitmapSource blossom;
        public static void Logo(DrawingContext g, double x, double y, double size)
        {
            if (blossom == null)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.PushTransform(new TranslateTransform(420,420));
                    dc.PushTransform(new ScaleTransform(2,2));
                    const string alphabet = ".,:i+o*x#@";
                    var rng = new Random(88);
                    for (int j = -23; j <= 23; j++)
                    for (int i = -34; i <= 34; i++)
                    {
                        double u = i / 33.0, v = j / 23.0;
                        double a = Math.Atan2(u, -v) - .13;
                        double theta = a - Math.Round(a * 5 / (2 * Math.PI)) * 2 * Math.PI / 5;
                        double r = Math.Sqrt(u*u + v*v);
                        double h = Math.Cos(theta) * r, w = Math.Sin(theta) * r;
                        if (h < .105 || h > 1) continue;
                        double half = .355 * Math.Pow(Math.Sin(Math.PI * (h - .1) / .9), .46) * (.38 + .84 * h);
                        if (Math.Abs(w) > half || h > 1 - Math.Max(0, .145 - Math.Abs(w) * 1.24)) continue;
                        double intensity = .12 + .65 * h + .28 * rng.NextDouble() - .42 * Math.Exp(-600*w*w);
                        int ch = (int)(Sat(intensity) * 9);
                        Text(dc, alphabet[ch].ToString(), u * 200, v * 200, 15,
                            h > .82 ? 0xffe0e5u : (h > .48 ? 0xffabc8u : 0xff538cu), "Consolas", true, true);
                    }
                    for (int n = 0; n < 17; n++)
                    {
                        double a = n * 2.4, r = 8 + n * 2.3;
                        Text(dc, n % 2 == 0 ? "*" : "+", Math.Cos(a)*r, Math.Sin(a)*r, 18, 0xffe4ad, "Consolas", true, true);
                    }
                    dc.Pop(); dc.Pop();
                }
                var bitmap = new RenderTargetBitmap(840,840,96,96,PixelFormats.Pbgra32);
                bitmap.Render(visual);
                blossom = bitmap;
                blossom.Freeze();
            }
            g.DrawImage(blossom, new Rect(x-size/2,y-size/2,size,size));
        }

        // Project a cupped, bifurcated petal across its curling axis. Each strip
        // receives its own light as it rolls and exposes the underside.
        static Point Project(double u, double s, double roll, double r)
        {
            double w = .68 * Math.Pow(Math.Max(0, Math.Sin(Math.PI * u)), .54) * (.55 + .62*u);
            double x = s*w, z = .34*s*s*w + .24*Math.Sin(Math.PI*u) - .07*u;
            double y = 1 - 2*u + .26*Math.Pow(u, 6)*Math.Exp(-14*s*s);
            double k = r * 3.7 / (3.7 + x*Math.Sin(roll) + z*Math.Cos(roll));
            return new Point(k*(x*Math.Cos(roll) - z*Math.Sin(roll)), k*y);
        }

        public static void Petal(DrawingContext g, double x, double y, double r, double angle, double roll)
        {
            g.PushTransform(new TranslateTransform(x,y));
            g.PushTransform(new RotateTransform(angle));
            Glow(g, 0, 0, r*2.6, r*2.6, 0xff508e, .14);
            for (int side = 0; side < 2; side++)
            {
                int sign = side == 0 ? -1 : 1;
                var surface = new StreamGeometry();
                using (var ctx = surface.Open())
                {
                    ctx.BeginFigure(Project(0, 0, roll, r), true, true);
                    for (int i=1;i<=28;i++) ctx.LineTo(Project(i/28.0,sign,roll,r),true,true);
                    for (int i=9;i>=0;i--) ctx.LineTo(Project(1,i*.1*sign,roll,r),true,true);
                    for (int i=27;i>=0;i--) ctx.LineTo(Project(i/28.0,0,roll,r),true,true);
                }
                bool lit = Math.Cos(roll + .55) * sign > 0;
                var brush = new LinearGradientBrush(ColorOf(lit ? 0xfffbefu : 0xffc6d7u),
                    ColorOf(lit ? 0xff6a9fu : 0xdd2369u), 80);
                g.DrawGeometry(brush, new Pen(Ink(0xffdfdf,.65),Math.Max(.45,r*.012)),surface);
                if (r > 14)
                    for (int i=0;i<17;i++)
                    {
                        double u = .22 + .68 * ((i*7)%17)/17.0;
                        Point p = Project(u,sign*(.12 + .8*((i*3)%17)/17.0),roll,r);
                        Text(g, ".:+*"[i%4].ToString(),p.X,p.Y,r*.155,0x801039,"Consolas",true,true,.58);
                    }
            }
            g.Pop(); g.Pop();
        }

        // A small, deterministic tree grows along its branches before the
        // installer dissolves. The same seed keeps every twig in place.
        public static void Sapling(DrawingContext g, double seconds)
        {
            Glow(g,450,256,218,161,0x732649,.20);
            Glow(g,450,359,161,10,0x56d8ce,.26);
            for(int i=0;i<12;i++)
            {
                double w=18+i*5.6;
                g.DrawEllipse(null,new Pen(Ink(0x86dbf8,.25-i*.017),.72),new Point(450,360),w,w*.108);
            }
            Twig(g, new Random(211), 450, 356, -.1, 72, 0, seconds);
            Text(g,Ui.Petal,450,419,24,White,"Georgia",false,true,Ease((seconds-.74)/.58));
        }

        static void Twig(DrawingContext g,Random rng,double x,double y,double a,double length,int depth,double t)
        {
            int n=(int)(length/5)+1;
            for(int j=0;j<n;j++)
            {
                if (t>depth*.133+.133*j/n)
                {
                    if (depth<2) Text(g, "+",x-(2-depth)*1.85,y+1,10,0x459d94,"Consolas",true,true);
                    Text(g, depth<3 ? (a<-.25?"\\":a>.25?"/":"|") : "+",x,y,depth==0?17:11,
                        depth<4 ? 0x7ee1cfu : 0xfba2bcu,"Consolas",true,true);
                }
                x+=Math.Sin(a)*5; y-=Math.Cos(a)*5;
                a+=.074*Math.Cos(j*.65+depth);
            }
            if(depth>=6)
            {
                for(int k=0;k<17;k++)
                {
                    double dx=45*(rng.NextDouble()-.5),dy=34*(rng.NextDouble()-.5);
                    double fade=Ease((t-.78-.49*rng.NextDouble())/.31);
                    if(fade>0) Text(g,"*+x@#:"[k%6].ToString(),x+dx,y+dy,10,
                        k%3==0 ? 0xff578eu : 0xffc4dcu,"Consolas",true,true,fade);
                }
                return;
            }
            Twig(g,rng,x,y,a*.67-.37-.49*rng.NextDouble(),length*.78,depth+1,t);
            Twig(g,rng,x,y,a*.66+.43+.58*rng.NextDouble(),length*.80,depth+1,t);
        }

        public static void Dust(DrawingContext g, double t)
        {
            for (int i=0;i<25;i++)
            {
                double phase = 4.1*i + t*(.33+i%3*.11);
                double x = 518 + i*177%428 + 34*Math.Cos(phase*.66);
                double y = (i*263 + 12*t*(1+i%3*.32))%605-20;
                g.PushOpacity(.36+i%5*.14);
                Petal(g,x,y,2.1+i%5*.56,58*Math.Sin(phase),phase);
                g.Pop();
            }
        }
    }

    sealed class Valley
    {
        public readonly WriteableBitmap Image;
        public readonly Arrival Simulation;
        readonly CpuRenderer renderer;
        int last = -1;
        public Valley(string dir, Preferences options, DateTime time, double stretch = 1)
        {
            var art = new Landscape(System.IO.Path.Combine(dir, "Sakura.bin"), options.Eco, stretch);
            Simulation = new Arrival(art.Anchors);
            renderer = new CpuRenderer(art, Arrival.Seed) { Options = options };
            renderer.SetTime(time, true);
            renderer.Configure(Simulation.World);
            Image = new WriteableBitmap(art.Width,art.Height,96,96,PixelFormats.Bgr32,null);
        }
        public void Update(double sinceImpact)
        {
            int frame = Math.Max(0,(int)((sinceImpact+3)*30));
            if (last == frame) return;
            last = frame;
            Simulation.Advance(sinceImpact);
            renderer.Draw(Simulation.World);
            Image.WritePixels(new Int32Rect(0,0,Image.PixelWidth,Image.PixelHeight), renderer.Pixels, Image.PixelWidth*4,0);
        }
    }
}
