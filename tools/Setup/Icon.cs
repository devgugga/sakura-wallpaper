using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sakura.Studio;

static class IconBuilder
{
    static byte[] Draw(int pixels, bool tile)
    {
        var bitmap=new RenderTargetBitmap(pixels,pixels,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.Fant);
        using(var g=visual.RenderOpen())
        {
            double mid=pixels*.5;
            if (tile)
            {
                g.DrawRoundedRectangle(Art.Ink(0x0b0e1b),null,new Rect(0,0,pixels,pixels),pixels*.25,pixels*.25);
                Art.Glow(g,mid,mid,mid,mid,0x993856,.40);
                for(int i=0;i<5;i++)
                {
                    g.PushTransform(new RotateTransform(72*i+8,mid,mid));
                    g.PushTransform(new TranslateTransform(mid,mid));
                    g.PushTransform(new ScaleTransform(mid*.88,mid*.88));
                    g.DrawGeometry(Art.Ink(0xffaccb,pixels<=48?.92:.34),null,
                        Geometry.Parse("M0,-.07 C-.45,-.56 -.25,-1.12 -.06,-.96 L0,-.84 .06,-.96 C.25,-1.12 .45,-.56 0,-.07 Z"));
                    g.Pop();g.Pop();g.Pop();
                }
            }
            if (!tile || pixels>48) Art.Logo(g,mid,mid,pixels*(tile?.92:1));
        }
        bitmap.Render(visual);
        using(var stream=new MemoryStream())
        {
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            png.Save(stream);
            return stream.ToArray();
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        File.WriteAllBytes(Path.Combine(args[0],"Sakura-ASCII.png"),Draw(1024,false));
        var sizes = new[] {16,24,32,48,64,128,256};
        var entries = new byte[sizes.Length][];
        using(var w=new BinaryWriter(File.Create(Path.Combine(args[0],"Sakura.ico"))))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset=6+sizes.Length*16;
            for(int i=0;i<sizes.Length;i++)
            {
                int size=sizes[i];
                byte[] data=entries[i]=Draw(size,true);
                w.Write((byte)size); w.Write((byte)size); w.Write((short)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(data.Length); w.Write(offset);
                offset+=data.Length;
            }
            foreach(var data in entries) w.Write(data);
        }
    }
}
