using System;
using System.Windows;
using System.Windows.Media;
using Sakura.Application;

namespace Sakura.Studio
{
    // Render directly on an alpha window. The first three seconds leave the
    // user's desktop visible through every empty pixel around the blossom.
    static class Reveal
    {
        public const double Impact = 3.65, Duration = 8.65;
        public static void Paint(DrawingContext g, Valley scene, double t, double width, double height,
            Rect slice = default(Rect))
        {
            g.PushTransform(new ScaleTransform(width / 1600, height / 900));
            g.PushClip(new RectangleGeometry(new Rect(0,0,1600,900)));
            double age = t - Impact;
            // Once the water covers the desktop, pan continuously into this
            // display's slice. All ripples and particles use the same transform.
            bool span = slice.Width>0 && slice.Width<1 && age>1.15;
            if (span)
            {
                double progress=Art.Ease((age-1.15)/3.28);
                double stretch=1/(1-progress*(1-slice.Width));
                g.PushTransform(new MatrixTransform(stretch,0,0,1,-1600*slice.X*progress*stretch,0));
            }
            double fly = Art.Sat((t - 1.05)/(Impact - 1.05));
            double pull = Art.Ease((age - .48)/3.95);
            double zoom = Math.Exp(Math.Log(3.85)*(1-pull));
            double endX = Arrival.X * .625, endY = Arrival.Y * .625;
            double cx = 766 + (endX - 766)*pull, cy = 617 + (endY - 617)*pull;
            if (age > -.88)
            {
                scene.Update(age);
                double open = Art.Ease((age+.88)/1.96);
                double rx = 4 + 1500 * Math.Pow(open,1.62);
                double ry = rx*(.24+.78*open);
                var mask = new RadialGradientBrush {
                    MappingMode = BrushMappingMode.Absolute, Center = new Point(cx,cy),
                    GradientOrigin = new Point(cx,cy), RadiusX = rx, RadiusY = ry
                };
                mask.GradientStops.Add(new GradientStop(Colors.White,0));
                mask.GradientStops.Add(new GradientStop(Colors.White,.64));
                mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
                if (open < 1) g.PushOpacityMask(mask);
                g.DrawImage(scene.Image, new Rect(cx-endX*zoom,cy-endY*zoom,1600*zoom,900*zoom));
                if (open < 1) g.Pop();
            }
            if (age >= 0)
            {
                // The world supplies the displaced reflection. These transient
                // highlights sit on the front of the outgoing capillary waves.
                for (int n=0;n<5;n++)
                {
                    double a = age - .112*n;
                    if (a < 0 || a > 3.35) continue;
                    double r = (2 + 68*Math.Pow(a,.72))*zoom;
                    double light = Math.Exp(-a*1.18)*(1-n*.13)*Art.Sat(a*22);
                    var c = n%2==0 ? 0xffc5ddu : 0x91deffu;
                    for (int k=0;k<3;k++)
                    {
                        double radius = r + k*1.3;
                        g.DrawEllipse(null, new Pen(Art.Ink(c,light*(k==0?.8:.19)),(k==0?.65:2.6)*zoom),
                            new Point(cx,cy),radius,radius*.236);
                    }
                }
                Art.Glow(g,cx,cy,185*zoom,34*zoom,0xff80ae,.37*Math.Exp(-3*age));
                for (int i=0;i<60;i++)
                {
                    double v = 36 + (i*29)%92;
                    double lift = v*age - 172*age*age;
                    if (lift<=0) continue;
                    double angle = i*2.4;
                    double r = (11+age*(40+i%9*6))*zoom;
                    g.DrawEllipse(Art.Ink(i%3==0 ? 0xffb1cbu : 0xd0f6ffu,.8*Art.Sat(lift/9)),null,
                        new Point(cx+Math.Cos(angle)*r,cy+Math.Sin(angle)*r*.26-lift*zoom),
                        .46*zoom,.83*zoom);
                }
                if (age < 2.6)
                {
                    g.PushOpacity(1-Art.Ease((age-1.1)/1.5));
                    g.PushTransform(new ScaleTransform(1,.38,cx,cy));
                    Art.Petal(g,cx+age*zoom*3,cy+Math.Sin(12*age)*zoom*1.2,7*zoom,68+age*17,.52);
                    g.Pop(); g.Pop();
                }
            }
            else
            {
                double dissolve = Art.Ease((t-.66)/.81);
                if (t < 1.6)
                {
                    g.PushOpacity(Art.Ease(t/.43)*(1-dissolve));
                    Art.Glow(g,800,450,178,156,0xe74480,.29);
                    Art.Logo(g,800,450,128+16*dissolve);
                    g.Pop();
                    for(int i=0;i<86;i++)
                    {
                        double a=i*2.4, r=(i%48)+dissolve*(48+i%26*4);
                        Art.Text(g, ".+*x:"[i%5].ToString(), 800+r*Math.Cos(a)+dissolve*35,
                            450+r*Math.Sin(a)-dissolve*38, 9,Art.Pink,"Consolas",true,true,
                            Math.Sin(Math.PI*dissolve));
                    }
                }
                double w = Math.Sin(Math.PI*fly);
                double x = 800 - 34*fly + w*(116*Math.Sin(6.55*fly) + 26);
                double y = 450 + 167*(.25*fly+.75*fly*fly) - 13*Math.Sin(3*Math.PI*fly);
                double angle2 = -20 + fly*88 + w*68*Math.Sin(8*fly);
                double roll = .52 + w*1.85*Math.Sin(10*fly);
                double size = 20 + 7*fly + 10*w;
                g.PushOpacity(Art.Ease((t-.68)/.55));
                if (age > -.65)
                {
                    g.PushOpacity(.39*Art.Ease((age+.65)/.6));
                    g.PushTransform(new ScaleTransform(1,-.48,766,617));
                    Art.Petal(g,x,y,size,angle2,roll);
                    g.Pop(); g.Pop();
                }
                for(int j=1;j<=14;j++)
                {
                    double m = fly - j*.007;
                    if (m < 0) break;
                    double hx = 800-34*m+Math.Sin(Math.PI*m)*(116*Math.Sin(6.55*m)+26);
                    double hy = 450+167*(.25*m+.75*m*m)-13*Math.Sin(3*Math.PI*m);
                    g.DrawEllipse(Art.Ink(0xffb5d8,.49*(1-j/15.0)),null,
                        new Point(hx+Math.Sin(j*9)*9,hy-j*.7),1,1);
                }
                Art.Petal(g,x,y,size,angle2,roll);
                g.Pop();
            }
            if (span) g.Pop();
            g.Pop(); g.Pop();
        }
    }
}
