using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sakura.Application;

namespace Sakura.Studio
{
    sealed partial class PanelView
    {
        public const int CityPage = 9;
        const int PageSize = 5;
        public readonly TextBox Search = new TextBox {
            Width=381, Height=34, FontSize=16, FontFamily=new FontFamily("Segoe UI"),
            Background=Brushes.Transparent, Foreground=Art.Ink(White), CaretBrush=Art.Ink(Pink),
            BorderThickness=new Thickness(0), Padding=new Thickness(0), MaxLength=80,
            VerticalContentAlignment=VerticalAlignment.Center, FocusVisualStyle=null
        };
        public CityCatalog Catalog;
        int[] results = new int[0];
        int firstResult, cursor, generation;
        bool searching;

        void DrawPlace(double x, double y, double w)
        {
            var region=Options.Region;
            string source=region==null ? Ui.CityDefault : region.Manual ? Ui.CityManual : Ui.Estimated;
            string city=region==null ? "São Paulo" : region.City.Length==0 ? Ui.NearbyUnknown : region.City;
            string area=region==null ? "SP · São Paulo · BR" : region.Area;
            uint accent=region==null ? Mist : region.Manual ? Pink : 0x8cf0c2;
            g.DrawEllipse(Art.Ink(accent),null,new Point(x+4,y),3.5,3.5);
            Art.Text(g,source,x+17,y,13,accent,"Segoe UI",true,false,1,w-18);
            Art.Text(g,city,x,y+27,20,White,"Segoe UI",true,false,1,w);
            Art.Text(g,area,x,y+50,13,Mist,"Segoe UI",false,false,1,w);
        }

        void AttachSearch()
        {
            AutomationProperties.SetName(Search,Ui.CityHint);
            SetLeft(Search,94);
            SetTop(Search,127);
            Children.Add(Search);
        }

        public void BeginSearch()
        {
            Search.TextChanged += delegate { Query(); };
            Search.PreviewKeyDown += delegate(object sender,KeyEventArgs e)
            {
                if (e.Key==Key.Enter)
                {
                    if (cursor<results.Length) Chosen("city-"+(cursor-firstResult));
                }
                else if (e.Key==Key.Down) MoveSelection(1);
                else if (e.Key==Key.Up) MoveSelection(-1);
                else if (e.Key==Key.PageUp) MoveSelection(-PageSize);
                else if (e.Key==Key.PageDown) MoveSelection(PageSize);
                else return;
                e.Handled=true;
            };
            MouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                if (Page==CityPage && Error==null) MoveSelection(e.Delta>0 ? -PageSize : PageSize);
            };
        }

        public async void Query()
        {
            int request=++generation;
            string query=Search.Text.Trim();
            SetResults(new int[0]);
            searching=query.Length>0;
            if (!searching || Catalog==null || Page!=CityPage) return;
            await Task.Delay(130);
            if (generation!=request || Page!=CityPage) return;
            var items=await Task.Run(() => Catalog.Search(query));
            if (generation==request && Page==CityPage) SetResults(items);
        }

        public void SetResults(int[] items)
        {
            results=items;
            cursor=firstResult=0;
            searching=false;
            InvalidateVisual();
        }

        public void MoveSelection(int delta)
        {
            if (results.Length==0) return;
            cursor=Math.Max(0,Math.Min(results.Length-1,cursor+delta));
            firstResult=cursor/PageSize*PageSize;
            InvalidateVisual();
        }

        public WeatherRegion Selection(int row)
        {
            int i=firstResult+row;
            return row>=0 && row<PageSize && i<results.Length ? Catalog.Pick(results[i]) : null;
        }

        void Cities()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.DrawImage(Landscape,new Rect(-72,0,996,560));
            var fade=new LinearGradientBrush(Art.ColorOf(Dark),Art.ColorOf(Dark,.08),0);
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.98),.51));
            g.DrawRectangle(fade,null,new Rect(0,0,900,560));
            bool back=Hit("city-back",Ui.Back,38,17,142,35);
            Arrow(57,34,-1,back?Pink:Mist);
            Label(Ui.Back,77,34,14,back?Pink:Mist);
            Title(Ui.FindCity,45,82,32);
            Art.Text(g,Ui.CityLocal,409,83,13,Mist,"Segoe UI",true,true,1,130);

            var box=new Rect(46,120,444,48);
            g.DrawRoundedRectangle(Art.Ink(0x111829),new Pen(Art.Ink(Pink,.8),1),box,12,12);
            g.DrawEllipse(null,new Pen(Art.Ink(Pink),1.6),new Point(68,142),7,7);
            Art.Line(g,73,147,79,153,Pink,1,1.8);
            if (Search.Text.Length==0)
                Art.Text(g,Ui.CityHint,98,144,15,Mist,"Segoe UI",false,false,.8,369);
            else if (!IsVisible)
                Art.Text(g,Search.Text,96,144,16,White);

            // Keep button indices stable as results change. The native input
            // retains its focus, IME composition and selection across redraws.
            for (int i=0; i<PageSize; i++)
            {
                int k=firstResult+i, y=183+i*59;
                bool valid=k<results.Length;
                string name=valid ? Catalog.Name(results[k]) : "";
                string detail=valid ? Catalog.Details(results[k]) : "";
                bool hot=Hit("city-"+i,name+" "+detail,46,y,444,54,valid);
                if (!valid) continue;
                bool active=hot || (cursor==k && (Search.IsKeyboardFocused || !IsVisible));
                g.DrawRoundedRectangle(Art.Ink(active ? 0x412539u : 0x131a2bu,.96),
                    new Pen(Art.Ink(active?Pink:Mist,active?.64:.14),1),new Rect(46,y,444,54),10,10);
                Art.Text(g,name,64,y+17,16,active?Pink:White,"Segoe UI",true,false,1,368);
                Art.Text(g,detail,64,y+37,12,Mist,"Segoe UI",false,false,1,370);
                Arrow(463,y+27,1,active?Pink:Mist);
            }
            if (results.Length==0)
                Art.Text(g,Catalog==null || searching ? Ui.Checking :
                    string.IsNullOrWhiteSpace(Search.Text) ? Ui.CityTip : Ui.NoCity,
                    50,206,15,Mist,"Segoe UI",false,false,1,430);

            bool prev=Hit("city-prev",Ui.PreviousResults,390,482,44,38,firstResult>0);
            bool more=firstResult+PageSize<results.Length;
            bool next=Hit("city-next",Ui.NextResults,445,482,44,38,more);
            if (results.Length>PageSize)
            {
                Arrow(412,502,-1,firstResult==0?0x41485du:prev?Pink:White);
                Arrow(466,502,1,!more?0x41485du:next?Pink:White);
                Label((firstResult+1)+" – "+Math.Min(firstResult+PageSize,results.Length)+"  /  "+results.Length,50,502,13,Mist);
            }
            g.DrawRoundedRectangle(Art.Ink(0x0b1020,.94),new Pen(Art.Ink(Mist,.26),1),
                new Rect(535,308,316,162),16,16);
            DrawPlace(557,333,272);
            Segment("reset-place",Ui.ResetCity,557,411,272,false);
            bool attribution=Hit("geonames","GeoNames",536,482,164,38);
            Label("GeoNames  ↗",554,502,13,attribution?Pink:Mist);
            bool license=Hit("data-license","CC BY 4.0",712,482,139,38);
            Label("CC BY 4.0  ↗",744,502,13,license?Pink:Mist);
        }
    }
}
