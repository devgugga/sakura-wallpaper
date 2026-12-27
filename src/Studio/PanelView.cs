using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using Sakura.Application;
using Bounds = System.Drawing.Rectangle;

namespace Sakura.Studio
{
    sealed partial class PanelView : Canvas
    {
        public int Page;
        public double Time, Growth, Enter = 1;
        public ImageSource Landscape, Panorama;
        public double Stretch { get; private set; }
        public Preferences Options;
        public bool Setup, Startup, Active, Busy, Demo, Installed;
        public string Notice, Error, ErrorTitle;
        public bool Frozen;
        public string UpdateLabel = Ui.Check;
        public bool UpdateAvailable;
        public Action<string> Chosen;
        public const int LanguagesPage = 5, DisplaysPage = 6, SeasonsPage = 7, WeatherPage = 8;
        public bool Finding, Fetching;
        public string LocationError;
        public int Display { get; private set; }
        Bounds[] screens;
        int[] order, edges;
        int primary;

        // Keep Windows numbering for labels, but always place previews and
        // landscape slices in physical order, including negative coordinates.
        public void SetDisplays(Bounds[] bounds,int main)
        {
            screens=bounds;
            primary=Display=main;
            order=new int[bounds.Length];
            var areas=new DisplayArea[bounds.Length];
            for (int i=0;i<bounds.Length;i++)
            {
                order[i]=i;
                if(bounds[i].Contains(Options.X,Options.Y)) Display=i;
            }
            Array.Sort(order,delegate(int a,int b) {
                int x=bounds[a].X.CompareTo(bounds[b].X);
                return x!=0 ? x : bounds[a].Y.CompareTo(bounds[b].Y);
            });
            for (int i=0;i<order.Length;i++)
            {
                var b=bounds[order[i]];
                areas[i]=new DisplayArea(b.X,b.Y,b.Width,b.Height);
            }
            edges=bounds.Length>1 && DisplayLayout.Horizontal(areas) ? DisplayLayout.Edges(areas) : null;
            Stretch=edges==null ? 1 : DisplayLayout.Stretch(areas);
        }

        public DisplayMode Mode
        {
            get
            {
                if (screens.Length<2 || (Options.Mode==DisplayMode.Span && edges==null))
                    return DisplayMode.Single;
                return Options.Mode;
            }
        }

        public void SelectDisplay(DisplayMode mode,int display)
        {
            if (display<0 || display>=screens.Length || (mode==DisplayMode.Span && edges==null)
                || (mode==DisplayMode.Duplicate && screens.Length<2)) return;
            Display=display;
            Options.Mode=mode;
            Options.X=screens[display].X;
            Options.Y=screens[display].Y;
            InvalidateVisual();
        }

        public Rect Slice(int display)
        {
            if (Mode!=DisplayMode.Span) return new Rect(0,0,1,1);
            int i=Array.IndexOf(order,display);
            double width=edges[edges.Length-1];
            return new Rect(edges[i]/width,0,(edges[i+1]-edges[i])/width,1);
        }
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

        bool Hit(string id, string name, double x, double y, double w, double h, bool enabled=true)
        {
            if (Error!=null && id!="dismiss") return false;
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
            button.IsEnabled=enabled;
            AutomationProperties.SetName(button,name);
            if (button.IsKeyboardFocused && id!="updates")
                g.DrawRoundedRectangle(null,new Pen(Art.Ink(White),1.6),new Rect(x-3,y-3,w+6,h+6),12,12);
            return enabled && (over == id || button.IsKeyboardFocused);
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
            Art.Text(g,text,x+20,y+23,16,Dark,"Segoe UI",true,false,1,width-65);
            Arrow(x+width-(hot ? 23:27),y+24,1,Dark);
        }
        void Play(double x,double y,bool storm=false)
        {
            string label = storm ? Ui.Preview : Ui.Watch;
            bool hot = Hit(storm ? "storm-preview" : "play",label,x,y,168,44);
            uint c=hot ? Pink : White;
            g.DrawEllipse(null,new Pen(Art.Ink(c,.78),1.3),new Point(x+14,y+22),10,10);
            g.PushTransform(new TranslateTransform(x+12,y+18));
            g.DrawGeometry(Art.Ink(c),null,Geometry.Parse("M0,0 L6,4 0,8 Z"));
            g.Pop();
            Art.Text(g,label,x+35,y+21,14,c,"Segoe UI",true,false,1,137);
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
            bool hot = Hit(id,s+", "+(on?Ui.On:Ui.Off),x,y-17,w,34);
            Label(s,x,y,15,hot?Pink:White);
            g.DrawRoundedRectangle(Art.Ink(on?Pink:0x454c61u),null,new Rect(x+w-36,y-9,36,20),10,10);
            g.DrawEllipse(Art.Ink(on?Dark:White),null,new Point(x+w-(on?10:26),y+1),7,7);
        }
        void Monitor(double x,double y,double w)
        {
            var s=screens[Display];
            string name=Mode==DisplayMode.Single ? DisplayName(Display) :
                Mode==DisplayMode.Duplicate ? Ui.Duplicate : Ui.Span;
            bool hot=Hit("screen",Ui.Change+". "+name,x,y,w,44);
            g.DrawRoundedRectangle(Art.Ink(0x191f32,.95),new Pen(Art.Ink(White,hot?.48:.16),1),
                new Rect(x,y,w,44),10,10);
            g.DrawRoundedRectangle(null,new Pen(Art.Ink(Mist),1.3),new Rect(x+16,y+14,19,13),2,2);
            Art.Line(g,x+25.5,y+27,x+25.5,y+30,Mist);
            Art.Line(g,x+21,y+30,x+30,y+30,Mist);
            Art.Text(g,name,x+48,y+21,14,White,"Segoe UI",true,false,1,w-185);
            string detail=Mode==DisplayMode.Single ? s.Width+" × "+s.Height : Ui.Displays+"  ·  "+screens.Length;
            Art.Text(g,detail,x+w-131,y+21,13,Mist,"Segoe UI",false,false,1,90);
            Art.Line(g,x+w-26,y+17,x+w-21,y+22,Pink,1,1.6);
            Art.Line(g,x+w-21,y+22,x+w-26,y+27,Pink,1,1.6);
        }
        string DisplayName(int i)
        {
            return Ui.Monitor+" "+(i+1)+(i==primary ? "  ·  "+Ui.Main : "");
        }
        void Quality(double x,double y,double w)
        {
            Segment("detail",Ui.Detail,x,y,w/2-5,!Options.Eco);
            Segment("eco",Ui.Eco,x+w/2+5,y,w/2-5,Options.Eco);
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

        void LanguageButton(double x,double y)
        {
            string label=Ui.Names[Array.IndexOf(Ui.Tags,Ui.LanguageTag)];
            bool hot=Hit("languages",Ui.Language+" · "+label,x,y,167,38);
            uint color=hot?Pink:White;
            g.DrawRoundedRectangle(Art.Ink(Dark,hot?.96:.78),new Pen(Art.Ink(color,hot?.54:.19),1),
                new Rect(x,y,167,38),10,10);
            var pen=new Pen(Art.Ink(color,.9),1);
            var center=new Point(x+20,y+19);
            g.DrawEllipse(null,pen,center,8,8);
            g.DrawEllipse(null,pen,center,3.6,8);
            Art.Line(g,x+12,y+19,x+28,y+19,color,.85);
            Art.Text(g,label,x+37,y+18,13,color,"Segoe UI",true,false,1,105);
            Art.Line(g,x+144,y+17,x+148,y+21,color);
            Art.Line(g,x+148,y+21,x+152,y+17,color);
        }

        void Languages()
        {
            Cover();
            bool back=Hit("return",Ui.Back,43,25,116,40);
            Arrow(64,45,-1,back?Pink:Mist);
            Label(Ui.Back,84,44,14,back?Pink:Mist);
            Title(Ui.Language,57,111,40);
            for (int i=0;i<Ui.Tags.Length;i++)
            {
                double y=164+51*i;
                bool current=Ui.Tags[i]==Ui.LanguageTag;
                bool hot=Hit("lang-"+Ui.Tags[i],Ui.Names[i],60,y,310,43);
                g.DrawRoundedRectangle(Art.Ink(current?0x48243du:0x1c2539u,hot?1:.88),
                    new Pen(Art.Ink(current?Pink:White,current?.65:hot?.44:.12),1),
                    new Rect(60,y,310,43),10,10);
                Label(Ui.Names[i],78,y+21,15,current||hot?Pink:White,true);
                if (current)
                {
                    Art.Line(g,332,y+22,337,y+27,Pink,1,1.6);
                    Art.Line(g,337,y+27,348,y+16,Pink,1,1.6);
                }
            }
        }

        void DisplayPreview(int id,double x,double width,double height)
        {
            var screen=screens[id];
            bool lit=Mode!=DisplayMode.Single || Display==id;
            double middle=x+width/2;
            string resolution=screen.Width+" × "+screen.Height;
            bool hot=Hit("display-"+id,Ui.Single+" · "+DisplayName(id)+" · "+resolution,
                x,290-height,width,height+79);
            var color=hot || (lit && Mode==DisplayMode.Single) ? Pink : Mist;
            var frame=new Rect(x,290-height,width,height);
            g.DrawRoundedRectangle(Art.Ink(0x151c2b),new Pen(Art.Ink(color,hot?1:.52),1.4),frame,9,9);
            if (lit)
            {
                var slice=Slice(id);
                double imageWidth=(width-8)/slice.Width;
                g.PushClip(new RectangleGeometry(new Rect(x+4,294-height,width-8,height-8),6,6));
                g.DrawImage(Mode==DisplayMode.Span && Panorama!=null ? Panorama : Landscape,new Rect(x+4-slice.X*imageWidth,294-height,imageWidth,height-8));
                g.Pop();
            }
            else Art.Text(g,(id+1).ToString(),middle,290-height/2,26,Mist,"Segoe UI",true,true,.55,width-8);
            double foot=Math.Min(23,width*.16);
            Art.Line(g,middle,291,middle,301,color,.62,3);
            Art.Line(g,middle-foot,302,middle+foot,302,color,.62,2);
            Art.Text(g,DisplayName(id),middle,328,15,hot?Pink:White,"Segoe UI",true,true,1,width);
            Art.Text(g,resolution,middle,350,13,Mist,"Segoe UI",false,true,1,width);
        }

        void ModeButton(DisplayMode mode,string name,string description,double x,bool enabled)
        {
            bool selected=Mode==mode;
            bool hot=Hit("mode-"+(int)mode,name+". "+description,x,388,250,56,enabled);
            uint ink=selected || hot ? Pink : White;
            if (!enabled) g.PushOpacity(.36);
            g.DrawRoundedRectangle(Art.Ink(selected ? 0x45233bu : 0x1c2539u,hot?1:.80),
                new Pen(Art.Ink(ink,selected?.85:hot?.52:.16),1),new Rect(x,388,250,56),12,12);
            var pen=new Pen(Art.Ink(ink),1.4);
            if (mode==DisplayMode.Single)
            {
                g.DrawRoundedRectangle(null,pen,new Rect(x+23,407,23,15),2,2);
                Art.Line(g,x+30,426,x+39,426,ink,1,1.4);
            }
            else if (mode==DisplayMode.Duplicate)
            {
                g.DrawRoundedRectangle(null,pen,new Rect(x+21,406,19,13),2,2);
                g.DrawRoundedRectangle(Art.Ink(selected?0x45233bu:0x1c2539u),pen,new Rect(x+28,412,19,13),2,2);
            }
            else
            {
                g.DrawRoundedRectangle(null,pen,new Rect(x+18,409,14,14),2,2);
                g.DrawRoundedRectangle(null,pen,new Rect(x+36,409,14,14),2,2);
                Art.Line(g,x+26,416,x+42,416,ink,1,1.4);
            }
            Art.Text(g,name,x+64,415,16,ink,"Segoe UI",true,false,1,145);
            if (selected)
            {
                Art.Line(g,x+216,416,x+220,420,Pink,1,1.6);
                Art.Line(g,x+220,420,x+229,411,Pink,1,1.6);
            }
            if (!enabled) g.Pop();
        }

        void DisplayPicker()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            Art.Glow(g,267,216,456,278,0x21436b,.42);
            Art.Glow(g,675,208,391,248,0x712348,.30);
            bool back=Hit("return",Ui.Back,43,25,116,40);
            Arrow(64,45,-1,back?Pink:Mist);
            Label(Ui.Back,84,44,14,back?Pink:Mist);
            Art.Text(g,Ui.Displays,450,53,35,White,"Georgia",false,true,1,450);

            // Preview the same normalized screen heights as the desktop. A 4K
            // and a 1080p panel of equal aspect get equal landscape slices.
            double total=0, gap=Math.Min(19,110.0/order.Length);
            foreach (var b in screens) total+=b.Width/(double)b.Height;
            double height=Math.Min(188,(780-gap*(order.Length-1))/total);
            double x=(900-height*total-gap*(order.Length-1))/2;
            foreach (int id in order)
            {
                var b=screens[id];
                double w=height*b.Width/b.Height;
                DisplayPreview(id,x,w,height);
                x+=w+gap;
            }

            string spanHelp=screens.Length<2 ? Ui.ConnectHelp : edges==null ? Ui.HorizontalHelp : Ui.SpanHelp;
            ModeButton(DisplayMode.Single,Ui.Single,Ui.SingleHelp,60,true);
            ModeButton(DisplayMode.Duplicate,Ui.Duplicate,screens.Length<2?Ui.ConnectHelp:Ui.DuplicateHelp,325,screens.Length>1);
            ModeButton(DisplayMode.Span,Ui.Span,spanHelp,590,edges!=null);
            string message=Mode==DisplayMode.Single ? Ui.SingleHelp : Mode==DisplayMode.Duplicate ?
                Ui.DuplicateHelp : Ui.SpanHelp;
            Art.Text(g,message,450,480,16,White,"Segoe UI",false,true,1,780);
            if (edges==null)
                Art.Text(g,spanHelp,450,508,14,Mist,"Segoe UI",false,true,1,780);
        }

        void Welcome()
        {
            LanguageButton(61,21);
            Art.Logo(g,114,132,112);
            Title("Sakura",60,235,78);
            Art.Text(g,Ui.Tagline,64,307,18,White,"Segoe UI",false,false,1,365);
            Label(Ui.Brush,64,351,16,Mist);
            Label(Ui.Lake,64,375,16,Mist);
            Primary("next",Ui.Start,64,442,154);
            Play(239,444);
        }

        void Step()
        {
            bool back=Hit("back",Ui.Back,43,27,103,40);
            Arrow(64,47,-1,back?Pink:Mist);
            Label(Ui.Back,84,46,14,back?Pink:Mist);
            if (Page==1)
            {
                Title(Ui.Scene,57,124,43);
                Label(Ui.Where,60,171,16,Mist);
                Monitor(60,201,336);
                Label(Ui.Quality,60,284,15,White,true);
                Quality(60,309,336);
                Label(Options.Eco?Ui.Slow:Ui.Smooth,60,378,14,Mist);
                Switch("night",Ui.Night,60,418,336,Options.Night);
                Primary("next",Ui.Continue,60,467,170);
            }
            else
            {
                Title(Setup?Ui.Ready:Ui.Almost,57,122,42);
                Label(Setup?Ui.Account:Ui.NoInstall,60,169,15,Mist);
                Monitor(60,204,336);
                Label(Options.Eco ? Ui.Eco+"  ·  1280 × 720" : Ui.Detail+"  ·  2560 × 1440",60,279,15);
                Label(Options.Night ? Ui.NightSky : Ui.Cycle,60,307,15,Mist);
                if (Setup) Switch("startup",Ui.Startup,60,357,336,Startup);
                Switch("motion",Ui.Skip,60,399,336,Options.Reduced);
                if (Setup) Label(@"%LocalAppData%\Programs\Sakura",60,441,13,Mist);
                Primary("finish",Busy?Ui.Preparing:Setup?Ui.InstallApp:Ui.Preview,60,469,203);
            }
            for (int i=0;i<3;i++)
                g.DrawRoundedRectangle(Art.Ink(i==Page?Pink:Mist,i==Page?1:.5),null,
                    new Rect(793+i*24,512,18,3),1.5,1.5);
        }

        static readonly uint[] Accents={0xffdaaa,Pink,0x78e6ac,0xff9f59,0x9cd3ff};
        static readonly uint[] SkyColors={0xffce94,0x8cf0c2,0xb0defd,0x75baff,0xc3aaff};
        void Climate()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.DrawImage(Landscape,new Rect(-48,0,996,560));
            var fog=new LinearGradientBrush(Art.ColorOf(Dark),Art.ColorOf(Dark,0),0);
            fog.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.97),.32));
            fog.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.12),.72));
            g.DrawRectangle(fog,null,new Rect(0,0,900,560));
            bool back=Hit("return",Ui.Back,43,25,116,40);
            Arrow(64,45,-1,back?Pink:Mist);
            Label(Ui.Back,84,44,14,back?Pink:Mist);
            Title(Ui.Weather,57,111,39);
            for (int i=0;i<5;i++)
            {
                int y=164+i*67;
                bool selected=i==(int)Options.Weather;
                string name=Ui.WeatherName(i);
                bool hot=Hit("weather-"+i,name,60,y,276,54);
                uint color=SkyColors[i];
                var rect=new Rect(60,y,276,54);
                g.DrawRoundedRectangle(Art.Ink(0x101628,.92),null,rect,12,12);
                g.DrawRoundedRectangle(Art.Ink(color,selected?.14:hot?.08:0),
                    new Pen(Art.Ink(selected?color:Mist,selected?.78:hot?.6:.17),1),rect,12,12);
                Art.Glow(g,84,y+27,15,15,color,.27);
                g.DrawEllipse(Art.Ink(color),null,new Point(84,y+27),4,4);
                Label(name,104,y+26,16,selected?color:White,true);
                if (!selected) continue;
                Art.Line(g,300,y+27,304,y+31,color,1,1.8);
                Art.Line(g,304,y+31,314,y+21,color,1,1.8);
            }
            var card=new Rect(379,235,471,251);
            g.DrawRoundedRectangle(Art.Ink(0x0b1020,.94),new Pen(Art.Ink(Mist,.26),1),card,16,16);
            DrawPlace(404,263,419);
            string status=LocationError;
            if (status==null && Options.Weather==WeatherMode.Live)
            {
                var sample=Options.Current;
                status=sample==null ? (Fetching ? Ui.Checking : Ui.Unavailable) :
                    string.Format("{0:HH:mm}   ·   {1:0.#} mm/h   ·   {2:0} km/h",Options.Calendar(sample.Utc),
                        sample.Millimeters,sample.Speed);
            }
            if (status==null) status=Ui.WeatherName((int)Options.Weather)+"   ·   Offline";
            Art.Text(g,status,404,336,13,LocationError==null?0xa1d9ffu:Pink,"Segoe UI",false,false,1,416);
            Art.Text(g,Ui.Privacy,404,367,13,Mist,"Segoe UI",false,false,1,419);
            Art.Text(g,Ui.PrivacyLive,404,388,13,Mist,"Segoe UI",false,false,1,419);
            Segment("locate",Finding?Ui.Checking:Ui.Locate,404,424,245,Options.Region!=null && !Options.Region.Manual);
            Segment("cities",Ui.FindCity,660,424,165,Options.Region!=null && Options.Region.Manual);
            bool source=Hit("open-meteo","Open-Meteo",399,492,152,35);
            Label("Open-Meteo  ↗",405,509,13,source?Pink:Mist,true);
            bool licence=Hit("data-license","CC BY 4.0",676,492,158,35);
            Label("CC BY 4.0  ↗",735,509,13,licence?Pink:Mist);
        }

        void Seasons()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.DrawImage(Landscape,new Rect(-48,0,996,560));
            var fog=new LinearGradientBrush(Art.ColorOf(Dark),Art.ColorOf(Dark,0),0);
            fog.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.96),.33));
            fog.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,0),.60));
            g.DrawRectangle(fog,null,new Rect(0,0,900,560));
            bool back=Hit("return",Ui.Back,43,25,116,40);
            Arrow(64,45,-1,back?Pink:Mist);
            Label(Ui.Back,84,44,14,back?Pink:Mist);
            Title(Ui.Seasons,57,111,39);
            for (int i=0;i<5;i++)
            {
                double y=166+i*61+(i==0?0:18);
                bool selected=i==(int)Options.Season;
                string text=Ui.SeasonName(i);
                bool hot=Hit("season-"+i,text,60,y,295,i==0?66:48);
                uint color=Accents[i];
                var rect=new Rect(60,y,295,i==0?66:48);
                g.DrawRoundedRectangle(Art.Ink(0x101628,.92),null,rect,12,12);
                g.DrawRoundedRectangle(Art.Ink(color,selected?.14:hot?.08:0),
                    new Pen(Art.Ink(selected?color:Mist,selected?.78:hot?.6:.17),1),rect,12,12);
                Art.Glow(g,84,y+24,15,15,color,.26);
                g.DrawEllipse(Art.Ink(color),null,new Point(84,y+24),4,4);
                Label(text,104,y+23,16,selected?color:White,true);
                if (i==0) Art.Text(g,Options.Region==null ? Ui.Calendar : Ui.LocalCalendar,104,y+44,12,Mist,"Segoe UI",false,false,1,234);
                if (!selected) continue;
                Art.Line(g,320,y+24,324,y+28,color,1,1.8);
                Art.Line(g,324,y+28,334,y+18,color,1,1.8);
            }
        }

        void SceneLink(string id,string name,uint accent,int y)
        {
            bool hot=Hit(id,name,39,y,276,44);
            g.DrawRoundedRectangle(Art.Ink(0x121627,.89),new Pen(Art.Ink(hot?Pink:Mist,hot?.8:.28),1),
                new Rect(39,y,276,44),11,11);
            g.DrawEllipse(Art.Ink(accent),null,new Point(60,y+22),4,4);
            Art.Text(g,name,76,y+21,14,White,"Segoe UI",true,false,1,199);
            Art.Line(g,289,y+17,294,y+22,Pink,1,1.5);
            Art.Line(g,294,y+22,289,y+27,Pink,1,1.5);
        }

        void Settings()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.PushClip(new RectangleGeometry(new Rect(0,0,357,560)));
            g.DrawImage(Landscape,new Rect(-437,0,996,560));
            var fade = new LinearGradientBrush(Art.ColorOf(Dark,0),Art.ColorOf(Dark,.99),90);
            g.DrawRectangle(fade,null,new Rect(0,230,357,330));
            g.Pop();
            Art.Logo(g,63,215,61);
            Title("Sakura",35,277,43);
            Label(Demo ? Ui.Local : Active && !Frozen ? Ui.Active : Ui.Paused,39,318,15,Mist);
            SceneLink("seasons",Ui.Seasons+"  ·  "+Ui.SeasonName((int)Options.Season),Accents[(int)Options.Season],350);
            SceneLink("weather",Ui.Weather+"  ·  "+Ui.WeatherName((int)Options.Weather),SkyColors[(int)Options.Weather],404);
            Play(35,456);
            if (Active && !Demo)
            {
                bool full=Hit("contemplate",Ui.Contemplate,207,456,110,44);
                uint ink=full?Pink:White;
                for (int i=-1;i<=1;i+=2)
                    for (int j=-1;j<=1;j+=2)
                    {
                        double x=221+i*8, y=478+j*8;
                        Art.Line(g,x,y,x-i*5,y,ink,.9,1.5);
                        Art.Line(g,x,y,x,y-j*5,ink,.9,1.5);
                    }
                Art.Text(g,Ui.Contemplate,239,477,14,ink,"Segoe UI",true,false,1,79);
            }
            string newsLabel=Ui.WhatsNew+"   ·   "+Ui.ReleaseName;
            bool news=Hit("news",newsLabel,35,501,282,38);
            uint accent=news?White:Pink;
            Art.Petal(g,49,520,news?12:11,news?48:36,.32);
            Art.Text(g,newsLabel,70,519,14,accent,"Segoe UI",true,false,1,246);
            Art.Text(g,Ui.Scene,404,57,33,White,"Georgia",false,false,1,224);
            LanguageButton(642,37);
            if (Installed && !Demo)
            {
                string status="v"+Install.Version+"   ·   "+UpdateLabel;
                const int badgeWidth=286;
                bool hot=Hit("updates",status,29,22,badgeWidth,38);
                g.DrawRoundedRectangle(Art.Ink(Dark,hot?.94:.78),hot?new Pen(Art.Ink(Pink,.9),1.2):null,
                    new Rect(29,22,badgeWidth,38),10,10);
                g.DrawEllipse(Art.Ink(UpdateAvailable||hot?Pink:Mist),null,new Point(46,41),3,3);
                Art.Text(g,status,58,40,13,hot||UpdateAvailable?Pink:White,"Segoe UI",true,false,1,badgeWidth-40);
            }
            Monitor(407,99,440);
            Quality(407,157,440);
            Label(Ui.Fps,407,228,15);
            for(int i=0;i<3;i++)
            {
                int fps=new[]{15,24,30}[i];
                Segment("fps"+fps,fps.ToString(),646+i*69,209,62,Options.Fps==fps);
            }
            Art.Line(g,407,264,847,264,Mist,.17);
            Switch("night",Ui.Night,407,291,440,Options.Night);
            Switch("touch",Ui.Touch,407,327,440,Options.Touch);
            Switch("petals",Ui.Petals,407,363,440,Options.Petals);
            Switch("flies",Ui.Flies,407,399,440,Options.Fireflies);
            Switch("stars",Ui.Stars,407,435,440,Options.Stars);
            if (Installed) Switch("startup",Ui.Startup,407,471,440,Startup);
            if (!string.IsNullOrEmpty(Notice)) Label(Notice,407,517,13,Mist);
            else if (Demo)
            {
                bool hot=Hit("home",Ui.Home,407,494,155,44);
                Label(Ui.Home,407,517,14,hot?Pink:Mist,true);
            }
            else
            {
                g.DrawEllipse(Art.Ink(Active && !Frozen ? Pink : Mist),null,new Point(412,517),3,3);
                Art.Text(g,Active && !Frozen ? Ui.AutoSave : Ui.Saved,424,516,13,Mist,"Segoe UI",false,false,1,203);
            }
            Primary("apply",Demo&&Setup?Ui.Install:Active&&!Demo?(Frozen?Ui.ContinueAnimation:Ui.Pause):Ui.Apply,641,492,206);
        }

        // Keep real native focusable buttons above the drawing. The artwork
        // handles hover and focus, while keyboard and automation use the buttons.
        public void LayoutControls()
        {
            Reset();
            if (Page==CityPage && Error==null) AttachSearch();
            using(var dc=new DrawingGroup().Open()) Draw(dc);
        }
        protected override void OnRender(DrawingContext context) { Draw(context); }
        public void Draw(DrawingContext context)
        {
            g = context;
            index = 0;
            g.PushClip(new RectangleGeometry(new Rect(0,0,900,560),22,22));
            if (Page==DisplaysPage) DisplayPicker();
            else if (Page==LanguagesPage) Languages();
            else if (Page==SeasonsPage) Seasons();
            else if (Page==WeatherPage) Climate();
            else if (Page==CityPage) Cities();
            else if (Page==NewsPage) News();
            else if (Page==4)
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
            if (Error!=null)
            {
                g.DrawRectangle(Art.Ink(0x050815,.76),null,new Rect(0,0,900,560));
                g.DrawRoundedRectangle(Art.Ink(0x111623),new Pen(Art.Ink(Mist,.26),1),new Rect(192,167,516,226),20,20);
                Art.Glow(g,253,222,150,95,0xb23b74,.12);
                Art.Logo(g,244,219,38);
                Art.Text(g,ErrorTitle,278,218,23,White,"Georgia",false,false,1,395);
                var description=new FormattedText(Error,System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,new Typeface("Segoe UI"),15,Art.Ink(Mist),1.0)
                    { MaxTextWidth=446, MaxTextHeight=64, Trimming=TextTrimming.CharacterEllipsis };
                g.DrawText(description,new Point(227,253));
                Primary("dismiss",Ui.Close,512,322,162);
                AutomationProperties.SetName(buttons[0],ErrorTitle+". "+Error+". "+Ui.Close);
            }
            g.DrawRoundedRectangle(null,new Pen(Art.Ink(0xcad7ff,.21),1.5),new Rect(.5,.5,899,559),22,22);
            g.Pop();
            g = null;
        }

        void DrawClose()
        {
            bool hot = Hit("close",Ui.Close,842,15,42,42);
            g.DrawEllipse(Art.Ink(0x1e2436,hot?1:.74),null,new Point(863,36),16,16);
            Art.Line(g,858,31,868,41,White,.92,1.5);
            Art.Line(g,858,41,868,31,White,.92,1.5);
        }
    }
}
