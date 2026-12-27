using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract partial class SceneRenderer
    {
        // Season changes set the profile and color of each reed. Only the
        // bend varies per frame. Keep curvature in double precision so the
        // pixel rounding matches the original sampled stroke.
        struct Reed
        {
            public int Root, Start, End;
            public double Vigor, Lean;
        }

        struct Stroke
        {
            public double Curve;
            public SparkStyle Style;
        }

        readonly Reed[] reeds = new Reed[68];
        // The tallest possible summer reed is 15 + 126 + 100 pixels.
        const int MaxStrokes = (15 + 126 + 100) / 3 + 1;
        readonly Stroke[] strokes = new Stroke[68 * MaxStrokes];
        double bankPhase = -1;

        void PrepareBanks(double phase)
        {
            bankPhase = phase;
            int next = 0;
            for (int i = 1; i <= reeds.Length; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                double u = (i * 173 % 317) / 317.0;
                int distance = (int)((30 + 358 * u) / stretch);
                double vigor = (1 - u) * (.43 + .57 * (i * 347 % 109) / 109.0);
                double height = 15 + vigor * (126 + 100 * seasons.Summer + 54 * seasons.Autumn - 77 * seasons.Winter);
                int start = next;
                for (int j = 0; j <= (int)height; j += 3)
                {
                    double h = j / height;
                    strokes[next++] = new Stroke { Curve = h * h, Style = Glow(seasons.Grass, (.11 + .51 * h) * vigor, 3) };
                }
                reeds[i - 1] = new Reed { Start = start, End = next, Vigor = vigor,
                    Root = side == 1 ? distance : World.Width - 1 - distance, Lean = Math.Sin(i * 2.73) * 52 + side * 24 };
            }
        }

        void Banks(double t, double wind)
        {
            for (int i = 1; i <= reeds.Length; i++)
            {
                Reed reed = reeds[i - 1];
                double vigor = reed.Vigor;
                double bend = reed.Lean + wind * 25 + Math.Sin(t * 1.32 + i * .8) * 7;
                int x = reed.Root, y = World.Height - 1;
                for (int k = reed.Start; k < reed.End; k++)
                {
                    x = reed.Root + (int)(strokes[k].Curve * bend / stretch);
                    y = World.Height - 2 - 3 * (k - reed.Start);
                    PlaceSpark(x * density / scale, y / scale, strokes[k].Style);
                }
                if (i%3!=0) continue;
                if (seasons.Spring>.001)
                    for (int j=0;j<5;j++)
                    {
                        double a=j*1.2566+i;
                        Spark(x+(int)(5*Math.Cos(a)/stretch),y+(int)(5*Math.Sin(a)),
                            0xffb0cc,vigor*seasons.Spring,6);
                    }
                // Amber seed heads bend at the ends of the reeds.
                for (int j=0;j<7;j++)
                    Spark(x+(int)((j*bend*.017+2*(j%2))/stretch),y-3*j,0xffad53,
                        vigor*(seasons.Autumn+.26*seasons.Summer),5);
            }
        }

        void Snow(World world)
        {
            // Layered parallax without allocating or recycling snow particles.
            double t=world.Time;
            for (int i=1;i<=418;i++)
            {
                double z=(i*787%419)/419.0;
                double age=t*(.56+.87*z);
                int y=(int)((i*1031+age*(22+z*66))%1480)-20;
                int x=(int)((i*1973+age*27+34*Math.Sin(age+i)+18*world.Wind*z)%2700)-70;
                double power=seasons.Winter*Clamp(1-world.Weather.Rain/.3)*(.14+.68*z*z)*Clamp(y/44.0)*Clamp((1400-y)/150.0);
                Spark(x,y,0xbde4ff,power,2+(int)(z*7));
                if (z>.93)
                    for(int k=0;k<6;k++)
                    {
                        double a=k*Math.PI/3+age*.35;
                        Spark(x+(int)(4*Math.Cos(a)/stretch),y+(int)(4*Math.Sin(a)),0xe6faff,power*.54,3);
                    }
            }
        }

        // Autumn leaves open into lobes while spinning. Reuse the petal
        // primitive so gliding, contact with the lake and both backends agree.
        void Lobes(int x,int y,double cs,double sn,double length,double alpha,bool pale)
        {
            if (length<2) return;
            int radius=(int)length+1;
            if (x<radius*2 || y<radius*2 || x>=width-radius*2 || y>=heightPixels-radius*2) return;
            for (int side=-1;side<=1;side+=2)
            {
                double u=.65*cs-.76*sn*side, v=.65*sn+.76*cs*side;
                DrawPetal(x+(int)(u*length*.42),y+(int)(v*length*.42),radius,u,v,
                    length*.62,length*.23,alpha*.85,pale);
            }
        }

        // Floating flowers trail their own reflections. Wave height lifts
        // each rosette as a ripple reaches its position on the lake.
        void Blossoms(World world)
        {
            double amount=seasons.Summer+.66*seasons.Spring;
            if (amount<.02) return;
            for (int i=0;i<16;i++)
            {
                double t=world.Time;
                int x=(i%2==0 ? 104 : 2040)+(i*193+i*i*17)%398+(int)(12*Math.Sin(t*.32+i));
                int y=1138+(i*72+i*i*5)%229;
                int k=1+x/8+(1+(y-Shore)/3)*stride;
                y+=(int)Math.Round(1.8*Math.Sin(t*1.7+i)+world.Lake.Heights[k]*4);
                double depth=(y-1000)/345.0;
                double size=depth*(9+9*seasons.Summer);
                // A pad, a warm centre and five overlapping petals.
                for (int j=-12;j<=12;j++)
                {
                    double u=j/12.0;
                    Spark(x+(int)(size*u*1.8/stretch),y+(int)(3*u*u),0x36c797,
                        amount*depth*(1-u*u)*.55,5);
                }
                Spark(x,y-3,0xffdb87,amount*depth,13);
                if (x*density/scale<32 || x*density/scale>=width-32 || y/scale>=heightPixels-32) continue;
                for(int j=-2;j<=2;j++)
                {
                    double a=j*(.61+.1*Math.Sin(.68*t+i))+.08*Math.Sin(i+t);
                    double u=Math.Sin(a)/stretch,v=-Math.Cos(a);
                    DrawPetal((int)((x+u*size*.55)*density/scale),(int)((y+v*size*.54)/scale),
                        (int)(size/scale)+2,u*stretch,v,size*.54/scale,size*.18/scale,
                        amount*depth*.85,j%2==0);
                }
                for (int j=0;j<7;j++)
                    Spark(x+(int)(7*Math.Sin(j*4.1+i+t)),y+7+4*j,seasons.Pale,
                        amount*depth*(7-j)*.057,5);
            }
        }

        void SummerLights(World state)
        {
            double t = state.Time;
            double night=seasons.Summer*painter.Night*(1-state.Weather.Shelter);
            if (night<.01) return;
            // Low swarms move in arcs over the lake. Each light casts
            // a short, broken echo underneath its own flight path.
            for(int i=0;i<78;i++)
            {
                double phase=t*(.42+.09*(i%6))+i*1.54;
                int x=97+i*1673%2320+(int)(58*Math.Cos(phase*.61));
                int y=790+i*781%165+(int)(43*Math.Sin(phase));
                double power=night*Sq(.5+.5*Math.Sin(phase*2.4));
                Scatter(state.Life, ref x, ref y, ref power);
                Spark(x,y,0xffe674,power,20);
                Spark(x+1,y,0xffd25d,power*.72,10);
                for(int j=0;j<5;j++)
                {
                    int v=2*Shore-y+j*4;
                    if (x<0 || x>=World.Width || (v<Ground && !IsWater(x,v))) continue;
                    Spark(x+(int)(4*Math.Sin(j*3.1+t*2+i)),v,0xc6e564,power*(5-j)*.066,5);
                }
            }
        }
    }
}
