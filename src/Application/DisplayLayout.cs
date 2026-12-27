using System;
using Sakura.Domain;

namespace Sakura.Application
{
    public enum DisplayMode { Single, Duplicate, Span }

    public struct DisplayArea
    {
        public readonly int X, Y, Width, Height;
        public DisplayArea(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }

    // The source rectangles live in the same coordinate space as the simulation.
    // Align boundaries to pairs of pixels so Eco can reuse the exact same split.
    public static class DisplayLayout
    {
        public static bool Horizontal(DisplayArea[] displays)
        {
            if (displays == null || displays.Length < 2) return false;
            var row = (DisplayArea[])displays.Clone();
            Array.Sort(row, (a,b) => a.X.CompareTo(b.X));
            int top = int.MinValue, bottom = int.MaxValue;
            for (int i = 0; i < row.Length; i++)
            {
                var d = row[i];
                if (d.Height <= 0 || d.Width <= d.Height) return false;
                if (i > 0 && row[i-1].X + row[i-1].Width > d.X) return false;
                top = Math.Max(top, d.Y);
                bottom = Math.Min(bottom, d.Y + d.Height);
            }
            return top < bottom;
        }

        public static double Stretch(DisplayArea[] displays)
        {
            double aspect = 0;
            foreach (var area in displays) aspect += (double)area.Width / area.Height;
            return aspect * World.Height / World.Width;
        }

        // Weight by aspect ratio. A 4K screen beside a 1080p screen of the
        // same shape gets half the scene, regardless of the Windows DPI setting.
        public static int[] Edges(DisplayArea[] displays)
        {
            if (!Horizontal(displays)) throw new ArgumentException("Expected a horizontal row.");
            double total = 0, x = 0;
            foreach (var d in displays) total += (double)d.Width / d.Height;
            var edges = new int[displays.Length + 1];
            for (int i = 1; i < displays.Length; i++)
            {
                var prev = displays[i - 1];
                if (prev.X >= displays[i].X) throw new ArgumentException("Sort displays left to right.");
                x += (double)prev.Width / prev.Height;
                int limit = World.Width - 2 * (displays.Length - i);
                edges[i] = Math.Max(edges[i-1] + 2, Math.Min(limit, 2 * (int)Math.Round(x * World.Width / (2 * total))));
            }
            edges[displays.Length] = World.Width;
            return edges;
        }

        public static int MapX(int[] edges, int index, int clientX, int width)
        {
            if (edges == null) return clientX * World.Width / width;
            return edges[index] + clientX * (edges[index+1] - edges[index]) / width;
        }
    }
}
