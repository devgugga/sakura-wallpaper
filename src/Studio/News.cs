using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Sakura.Application;

namespace Sakura.Studio
{
    sealed partial class PanelView
    {
        public const int NewsPage = 10;

        void News()
        {
            g.DrawRectangle(Art.Ink(Dark),null,new Rect(0,0,900,560));
            g.DrawImage(Landscape,new Rect(-48,0,996,560));
            var fade=new LinearGradientBrush { EndPoint=new Point(1,0) };
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.99),0));
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.94),.46));
            fade.GradientStops.Add(new GradientStop(Art.ColorOf(Dark,.12),.77));
            g.DrawRectangle(fade,null,new Rect(0,0,900,560));

            Art.Logo(g,72,45,48);
            Art.Text(g,"Sakura   ·   v"+Ui.NotesVersion+"   ·   "+Ui.WhatsNew,106,45,15,Pink,"Segoe UI",true);
            Art.Text(g,Ui.ReleaseName,51,95,37,White,"Georgia",false,false,1,470);
            Art.Line(g,64,151,64,397,Mist,.27);
            Feature(151,Pink,Ui.WeatherTitle,Ui.WeatherBody);
            Feature(233,0x82e7cf,Ui.SkyTitle,Ui.SkyBody);
            Feature(315,0xffd89d,Ui.ViewTitle,Ui.ViewBody);
            Feature(397,0xaac6ff,Ui.PerformanceTitle,Ui.PerformanceBody);
            Primary("return",Ui.Scene,54,487,244);
            if (!Demo) Play(320,489,true);
        }

        void Feature(double y,uint accent,string title,string body)
        {
            g.DrawEllipse(Art.Ink(Dark),new Pen(Art.Ink(accent,.55),1),new Point(64,y),7,7);
            g.DrawEllipse(Art.Ink(accent),null,new Point(64,y),3,3);
            Art.Text(g,title,90,y,17,White,"Segoe UI",true,false,1,385);
            var text=new FormattedText(body,CultureInfo.GetCultureInfo(Ui.LanguageTag),
                FlowDirection.LeftToRight,new Typeface("Segoe UI"),14,Art.Ink(Mist),1.0)
                { MaxTextWidth=398, LineHeight=18 };
            g.DrawText(text,new Point(90,y+15));
        }
    }
}
