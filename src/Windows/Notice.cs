using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Sakura.Application;

namespace Sakura
{
    // Shared by the bootstrapper, Studio and the two fatal desktop error paths.
    // The wallpaper loads this form only if it needs to report an error.
    internal static class Notice
    {
        sealed class Owner : IWin32Window
        {
            public IntPtr Handle { get; set; }
        }

        public static bool Ask(IntPtr owner,string title,string message,string action)
        {
            using (var panel=new Card(title,message,action))
                return (owner==IntPtr.Zero ? panel.ShowDialog() : panel.ShowDialog(new Owner { Handle=owner }))==DialogResult.OK;
        }

        public static void Error(string message) { Ask(IntPtr.Zero,Ui.ErrorTitle,message,null); }

        static readonly Color Ink=Color.FromArgb(16,21,35), Pink=Color.FromArgb(255,170,199),
            Mist=Color.FromArgb(194,200,219), White=Color.FromArgb(255,245,247);

        static GraphicsPath Round(Rectangle r,int diameter)
        {
            var path=new GraphicsPath();
            path.AddArc(r.X,r.Y,diameter,diameter,180,90);
            path.AddArc(r.Right-diameter,r.Y,diameter,diameter,270,90);
            path.AddArc(r.Right-diameter,r.Bottom-diameter,diameter,diameter,0,90);
            path.AddArc(r.X,r.Bottom-diameter,diameter,diameter,90,90);
            path.CloseFigure();
            return path;
        }

        sealed class Choice : Button
        {
            bool hover;
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                bool main=DialogResult==DialogResult.OK;
                var g=e.Graphics;
                g.Clear(Ink);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using (var edge=Round(new Rectangle(1,1,Width-3,Height-3),Height/2))
                using (var brush=new SolidBrush(main ? (hover ? Color.MistyRose : Pink) :
                    (hover ? Color.FromArgb(48,55,77) : Color.FromArgb(29,36,55))))
                {
                    g.FillPath(brush,edge);
                    using (var rim = new Pen(Focused && ShowFocusCues ? White :
                        main ? brush.Color : Color.FromArgb(62,71,92), Math.Max(1, Height / 48f)))
                        g.DrawPath(rim, edge);
                }
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,main?Ink:White,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
            }
        }

        static Bitmap Flower()
        {
            var image = new Bitmap(840,840);
            using (var g = Graphics.FromImage(image))
            using (var small = new Font("Consolas",30,FontStyle.Bold,GraphicsUnit.Pixel))
            using (var large = new Font("Consolas",36,FontStyle.Bold,GraphicsUnit.Pixel))
            using (var format = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                BlossomMark.Draw((ch,x,y,points,color) =>
                {
                    using (var brush = new SolidBrush(Color.FromArgb(unchecked((int)(color | 0xff000000)))))
                        g.DrawString(ch,points == 15 ? small : large,brush,420+(float)x*2,420+(float)y*2,format);
                });
            }
            return image;
        }

        internal sealed class Card : Form
        {
            readonly Bitmap flower = Flower();
            protected override void Dispose(bool disposing)
            {
                if (disposing) flower.Dispose();
                base.Dispose(disposing);
            }
            readonly float unit;
            readonly string message;
            readonly int textHeight;
            int Px(int v) { return (int)Math.Round(unit*v); }
            public Card(string title,string text,string action)
            {
                AutoScaleMode=AutoScaleMode.None;
                FormBorderStyle=FormBorderStyle.None;
                BackColor=Ink;
                StartPosition=FormStartPosition.CenterParent;
                ShowInTaskbar=false;
                DoubleBuffered=true;
                Text=title;
                message=text;
                AccessibleDescription=text;
                using(var g=CreateGraphics()) unit=g.DpiX/96f;
                Font=new Font("Segoe UI",Px(15),FontStyle.Regular,GraphicsUnit.Pixel);
                textHeight=Math.Max(Px(54),TextRenderer.MeasureText(text,Font,new Size(Px(450),0),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height);
                ClientSize=new Size(Px(520),Px(180)+textHeight);
                using(var frame=Round(ClientRectangle,Px(36))) Region=new Region(frame);
                var ok=AddButton(action??Ui.Close,328,DialogResult.OK);
                CancelButton=action==null ? ok : AddButton(Ui.Cancel,160,DialogResult.Cancel);
                if (action==null) AcceptButton=ok;
                ActiveControl=(Control)CancelButton;
            }

            Choice AddButton(string label,int x,DialogResult result)
            {
                var button=new Choice { Text=label, DialogResult=result,
                    Bounds=new Rectangle(Px(x),Height-Px(76),Px(160),Px(48)),
                    BackColor=Ink, FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand };
                Controls.Add(button);
                return button;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using (var shape=Round(new Rectangle(1,1,Width-3,Height-3),Px(36)))
                using (var rim=new Pen(Color.FromArgb(68,74,96),unit))
                    g.DrawPath(rim,shape);
                using (var glow = new GraphicsPath())
                {
                    glow.AddEllipse(-Px(82),-Px(60),Px(292),Px(224));
                    using (var brush = new PathGradientBrush(glow))
                    {
                        brush.CenterColor = Color.FromArgb(28, 230, 77, 143);
                        brush.SurroundColors = new[] { Color.Transparent };
                        g.FillPath(brush,glow);
                    }
                }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(flower, new Rectangle(Px(30),Px(24),Px(48),Px(48)));
                using (var title=new Font("Georgia",Px(24),GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,Text,title,new Rectangle(Px(88),Px(23),Px(402),Px(50)),White,
                        TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g,message,Font,new Rectangle(Px(32),Px(86),Px(450),textHeight),Mist,
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
            }
        }
    }
}
