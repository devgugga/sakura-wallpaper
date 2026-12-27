using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using Sakura.Application;
using Forms = System.Windows.Forms;

namespace Sakura.Studio
{
    sealed class PanelView : Canvas
    {
        public int Page;
        public double Time, Growth, Enter = 1;
        public ImageSource Landscape;
        public Preferences Options;
        public bool Setup, Startup, Active, Busy, Demo, Installed;
        public string Notice;
        public Action<string> Chosen;
        public Forms.Screen[] Displays = Forms.Screen.AllScreens;
        public int Display;
        const uint White = Art.White, Mist = Art.Mist, Pink = Art.Pink, Dark = 0x0b0f1a;
        string over;
        DrawingContext g;
        int index;
        readonly List<Button> buttons = new List<Button>();

        public PanelView()
        {
            Width=900; Height=560;
            Clip = new RectangleGeometry(new Rect(0,0,900,560),22,22);
            SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        }

        public void Reset()
        {
            over = null;
            Children.Clear();
            buttons.Clear();
            InvalidateVisual();
        }

        bool Hit(string id, string name, double x, double y, double w, double h)
        {
            if (index == buttons.Count)
            {
                var b = new Button { Width=w, Height=h, Opacity=0, Cursor=Cursors.Hand, Tag=id };
                SetLeft(b,x); SetTop(b,y);
                b.MouseEnter += delegate { over=id; InvalidateVisual(); };
                b.MouseLeave += delegate { if (over==id) over=null; InvalidateVisual(); };
                b.GotKeyboardFocus += delegate { InvalidateVisual(); };
                b.LostKeyboardFocus += delegate { InvalidateVisual(); };
                b.Click += delegate { if (!Busy && Chosen!=null) Chosen(id); };
                buttons.Add(b);
                Children.Add(b);
            }
            var button = buttons[index++];
            AutomationProperties.SetName(button,name);
            if (button.IsKeyboardFocused)
                g.DrawRoundedRectangle(null,new Pen(Art.Ink(White),1.6),new Rect(x-3,y-3,w+6,h+6),12,12);
            return over == id || button.IsKeyboardFocused;
        }
        void Label(string s, double x, double y, double size=15, uint color=White, bool bold=false)
        {
            Art.Text(g,s,x,y,size,color,"Segoe UI",bold);
        }
        void Title(string s, double x, double y, double size)
        {
            Art.Text(g,s,x,y,size,White,"Georgia");
        }
        void Arrow(double x,double y,int sign,uint color)
        {
            Art.Line(g,x-sign*8,y,x+sign*8,y,color,1,1.6);
            Art.Line(g,x+sign*2,y-6,x+sign*8,y,color,1,1.6);
            Art.Line(g,x+sign*2,y+6,x+sign*8,y,color,1,1.6);
        }
        void Primary(string id,string text,double x,double y,double width)
        {
            bool hot = Hit(id,text,x,y,width,48);
            g.DrawRoundedRectangle(Art.Ink(hot ? 0xffd6e6u : Pink),null,new Rect(x,y,width,48),12,12);
            Label(text,x+22,y+23,16,Dark,true);
            Arrow(x+width-(hot ? 23:27),y+24,1,Dark);
        }
        void Play(double x,double y)
        {
            bool hot = Hit("play","Ver a transição",x,y,168,44);
            uint c=hot ? Pink : White;
            g.DrawEllipse(null,new Pen(Art.Ink(c,.78),1.3),new Point(x+14,y+22),10,10);
            g.PushTransform(new TranslateTransform(x+12,y+18));
            g.DrawGeometry(Art.Ink(c),null,Geometry.Parse("M0,0 L6,4 0,8 Z"));
            g.Pop();
            Label("Ver a transição",x+35,y+21,14,c,true);
        }
        void Segment(string id,string text,double x,double y,double w,bool selected)
        {
            bool hot = Hit(id,text,x,y,w,38);
            g.DrawRoundedRectangle(Art.Ink(selected ? 0x44253du : 0x1c2539u,hot||selected?1:.7),
                new Pen(Art.Ink(selected?Pink:White,selected?.72:hot?.45:.13),1),
                new Rect(x,y,w,38),9,9);
            Art.Text(g,text,x+w/2,y+18,14,selected?Pink:White,"Segoe UI",true,true);
        }
        void Switch(string id,string s,double x,double y,double w,bool on)
        {
            bool hot = Hit(id,s+(on?", ativado":", desativado"),x,y-17,w,34);
            Label(s,x,y,15,hot?Pink:White);
            g.DrawRoundedRectangle(Art.Ink(on?Pink:0x454c61u),null,new Rect(x+w-36,y-9,36,20),10,10);
            g.DrawEllipse(Art.Ink(on?Dark:White),null,new Point(x+w-(on?10:26),y+1),7,7);
        }
        void Monitor(double x,double y,double w)
        {
            var s=Displays[Display];
            string name="Monitor "+(Display+1)+(s.Primary ? "  ·  Principal":"");
            bool hot=Hit("screen","Trocar monitor. "+name,x,y,w,44);
            g.DrawRoundedRectangle(Art.Ink(0x191f32,.95),new Pen(Art.Ink(White,hot?.48:.16),1),
                new Rect(x,y,w,44),10,10);
            g.DrawRoundedRectangle(null,new Pen(Art.Ink(Mist),1.3),new Rect(x+16,y+14,19,13),2,2);
            Art.Line(g,x+25.5,y+27,x+25.5,y+30,Mist);
            Art.Line(g,x+21,y+30,x+30,y+30,Mist);
            Label(name,x+48,y+21,14,White,true);
            Label(s.Bounds.Width+" × "+s.Bounds.Height,x+w-131,y+21,13,Mist);
            if (Displays.Length>1)
            {
                Art.Line(g,x+w-27,y+20,x+w-22,y+25,Pink,1,1.6);
                Art.Line(g,x+w-22,y+25,x+w-17,y+20,Pink,1,1.6);
            }
        }
        void Quality(double x,double y,double w)
        {
            Segment("detail","Detalhado",x,y,w/2-5,!Options.Eco);
            Segment("eco","Econômico",x+w/2+5,y,w/2-5,Options.Eco);
        }

        void Cover()
        {
            g.DrawRectangle(Art.Ink(0x080c18),null,new Rect(0,0,900,560));
            g.DrawImage(Landscape,new Rect(61,-1,1000,562.5));
            var fade = new LinearGradientBrush { StartPoint=new Point(0,0), EndPoint=new Point(1,0) };
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(0x0a0d19),0));
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(0x0a0d19,.98),.19));
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(0x0a0d19,Page==0?.14:.97),.4));
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(0x0a0d19,0),Page==0?.6:.78));
            g.DrawRectangle(fade,null,new Rect(0,0,900,560));
            if (Options.Petals) Art.Dust(g,Time);
            Art.Glow(g,68,131,219,220,0x70254d,.14);
            var random=new Random(11);
            for(int i=0;i<100;i++)
            {
                double x=random.NextDouble()*443, y=random.NextDouble()*560;
                double a=.24+.18*Math.Sin(i*33+Time*.8);
                g.DrawEllipse(Art.Ink(0xffc8da,a),null,new Point(x,y),.75,.75);
            }
        }

        void Welcome()
        {
            Art.Logo(g,114,126,116);
            Title("Sakura",60,235,78);
            Label("Um mundo vivo, escrito em código.",64,307,18,White);
            Label("Mova o mouse entre as flores.",64,351,16,Mist);
            Label("Veja as pétalas alcançarem o lago.",64,375,16,Mist);
            Primary("next","Começar",64,442,154);
            Play(239,444);
        }

        void Step()
        {
            bool back=Hit("back","Voltar",43,27,103,40);
            Arrow(64,47,-1,back?Pink:Mist);
            Label("Voltar",84,46,14,back?Pink:Mist);
            if (Page==1)
            {
                Title("Seu cenário",57,124,43);
                Label("Onde o Sakura vai florescer?",60,171,16,Mist);
                Monitor(60,201,336);
                Label("Qualidade",60,284,15,White,true);
                Quality(60,309,336);
                Label(Options.Eco?"720p com economia em repouso":"1440p com movimento contínuo",60,378,14,Mist);
                Switch("night","Manter o céu noturno",60,418,336,Options.Night);
                Primary("next","Continuar",60,467,170);
            }
            else
            {
                Title(Setup?"Tudo pronto":"Quase lá",57,122,42);
                Label(Setup?"Instalação só para sua conta do Windows.":"A prévia não instala arquivos no Windows.",60,169,15,Mist);
                Monitor(60,204,336);
                Label(Options.Eco ? "Econômico  ·  1280 × 720" : "Detalhado  ·  2560 × 1440",60,279,15);
                Label(Options.Night ? "Céu noturno" : "Ciclo solar e lunar de São Paulo",60,307,15,Mist);
                if (Setup) Switch("startup","Iniciar com o Windows",60,357,336,Startup);
                Switch("motion","Pular animação de abertura",60,399,336,Options.Reduced);
                if (Setup) Label(@"%LocalAppData%\Programs\Sakura",60,441,13,Mist);
                Primary("finish",Busy?"Preparando…":Setup?"Instalar Sakura":"Abrir prévia",60,469,203);
            }
            for (int i=0;i<3;i++)
                g.DrawRoundedRectangle(Art.Ink(i==Page?Pink:Mist,i==Page?1:.5),null,
                    new Rect(793+i*24,512,18,3),1.5,1.5);
        }

        void Settings()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.PushClip(new RectangleGeometry(new Rect(0,0,357,560)));
            g.DrawImage(Landscape,new Rect(-437,0,996,560));
            var fade = new LinearGradientBrush(Art.ColorOf(Dark,0),Art.ColorOf(Dark,.99),90);
            g.DrawRectangle(fade,null,new Rect(0,230,357,330));
            g.Pop();
            Art.Logo(g,63,322,61);
            Title("Sakura",35,384,43);
            Label(Demo ? "Prévia local" : Active ? "Ativo no desktop" : "Em pausa",39,429,15,Mist);
            Play(35,474);
            Title("Seu cenário",404,57,33);
            Monitor(407,99,440);
            Quality(407,157,440);
            Label("Quadros por segundo",407,228,15);
            for(int i=0;i<3;i++)
            {
                int fps=new[]{15,24,30}[i];
                Segment("fps"+fps,fps.ToString(),646+i*69,209,62,Options.Fps==fps);
            }
            Art.Line(g,407,264,847,264,Mist,.17);
            Switch("night","Manter o céu noturno",407,291,440,Options.Night);
            Switch("touch","Interação com o mouse",407,327,440,Options.Touch);
            Switch("petals","Pétalas ao vento",407,363,440,Options.Petals);
            Switch("flies","Vaga-lumes",407,399,440,Options.Fireflies);
            Switch("stars","Brilho das estrelas e meteoros",407,435,440,Options.Stars);
            if (Installed) Switch("startup","Iniciar com o Windows",407,471,440,Startup);
            if (!string.IsNullOrEmpty(Notice)) Label(Notice,407,517,13,Mist);
            else if (Demo)
            {
                bool hot=Hit("home","Voltar ao início",407,494,155,44);
                Label("Voltar ao início",407,517,14,hot?Pink:Mist,true);
            }
            else Label("Alterações salvas",407,517,14,Mist);
            Primary("apply",Demo&&Setup?"Instalar":Active&&!Demo?"Pausar":"Usar no desktop",641,492,206);
        }

        // Keep real native focusable buttons above the drawing. The artwork
        // handles hover and focus, while keyboard and automation use the buttons.
        public void LayoutControls()
        {
            Reset();
            using(var dc=new DrawingGroup().Open()) Draw(dc);
        }
        protected override void OnRender(DrawingContext context) { Draw(context); }
        public void Draw(DrawingContext context)
        {
            g = context;
            index = 0;
            g.PushClip(new RectangleGeometry(new Rect(0,0,900,560),22,22));
            if (Page==4)
            {
                Cover();
                g.DrawRectangle(Art.Ink(0x090c18,.91),null,new Rect(0,0,900,560));
                Art.Sapling(g,Growth);
            }
            else if (Page < 3)
            {
                Cover();
                g.PushOpacity(Enter);
                g.PushTransform(new TranslateTransform(0,12*(1-Enter)));
                if (Page==0) Welcome(); else Step();
                g.Pop();g.Pop();
            }
            else Settings();
            if (Page!=4) DrawClose();
            g.DrawRoundedRectangle(null,new Pen(Art.Ink(0xcad7ff,.21),1.5),new Rect(.5,.5,899,559),22,22);
            g.Pop();
            g = null;
        }

        void DrawClose()
        {
            bool hot = Hit("close","Fechar",842,15,42,42);
            g.DrawEllipse(Art.Ink(0x1e2436,hot?1:.74),null,new Point(863,36),16,16);
            Art.Line(g,858,31,868,41,White,.92,1.5);
            Art.Line(g,858,41,868,31,White,.92,1.5);
        }
    }
}
