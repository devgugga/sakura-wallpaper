using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public abstract partial class SceneRenderer
    {
        internal readonly Landscape.Stamp[] symbols = new Landscape.Stamp[128];
        internal abstract void DrawGlyph(int x, int y, Landscape.Stamp stamp, int color);

        public void Configure(World world)
        {
            world.Weather.Target = Options.Forecast;
            world.Weather.Reduced = Options.Reduced;
            world.Life.Night = painter.Night;
            world.Air.Stretch = stretch;
            world.Air.Migration = Clamp(seasons.Spring + seasons.Autumn);
            world.Air.Altitude = painter.Altitude;
            world.Air.Dawn = painter.Dawn * (.15 + .52 * seasons.Winter + .29 * seasons.Autumn);
            world.Life.Configure(seasons.Spring, seasons.Summer, seasons.Autumn, seasons.Winter,
                stretch, Options.Petals, Options.Touch);
        }

        void Glyph(double x, double y, char c, int color, double light)
        {
            int px = (int)(x * density / scale + .5), py = (int)(y / scale + .5);
            if (light < .035 || px < 12 || py < 12 || px >= width - 12 || py >= heightPixels - 12) return;
            DrawGlyph(px, py, symbols[c], Rgb.Color(color, light));
        }

        void Scatter(Ecosystem life, ref int x, ref int y, ref double light)
        {
            double force = life.Influence(x, y, 176);
            if (force <= 0) return;
            double dx = x - life.PointerX, dy = y - life.PointerY;
            x += (int)((dx - .42 * dy / stretch) * force);
            y += (int)((dy + .42 * dx * stretch) * force);
            light = Math.Min(1, light + .84 * force);
        }

        // Draw before reflection so flowers, resting butterflies and the autumn
        // carpet appear in the rippled silhouette of the tree.
        internal void Branches(World state)
        {
            var life = state.Life;
            double bloom = seasons.Spring, frost = Options.Petals ? seasons.Winter : 0;
            if (bloom > .01 || frost > .01)
                for (int i = 0; i < life.Buds.Length; i++)
                {
                    double x, y;
                    life.Site(i, out x, out y);
                    if (frost > .01)
                    {
                        double cover = life.Snow[i] * frost;
                        int count = (int)(cover * 6);
                        for (int j = -count; j <= count; j++)
                        {
                            double px = x + 4 * j / stretch, py = y - 9 * cover + j * j * .17;
                            Glyph(px, py, j % 3 == 0 ? '*' : '~', 0xc0f6ff, .87 * cover);
                            Spark((int)px, (int)py, 0xbbeaff, .62 * cover, 7);
                        }
                    }
                    if (bloom < .01) continue;
                    double age = life.Buds[i];
                    double open = Clamp((age - .12) * 3) * Clamp((1 - age) * 4);
                    double glow = bloom * open * open;
                    if (glow < .02) continue;
                    for (int j = 0; j < 5; j++)
                    {
                        double a = i + j * 1.25664;
                        int px = (int)(x + Math.Cos(a) * open * 9 / stretch);
                        int py = (int)(y + Math.Sin(a) * open * 8);
                        Glyph(px, py, "o*o*o"[j], 0xffb7df, glow);
                        Spark(px, py, 0xff619f, glow * .73, 10);
                    }
                    Spark((int)x, (int)y, 0xffdf85, glow, 12);
                }
            if (bloom > .01)
                for (int i = 0; i < life.Butterflies.Length; i++)
                    Butterfly(life.Butterflies[i], state.Time, i, 1 - state.Weather.Shelter);
            if (Options.Petals && seasons.Autumn > .01)
                foreach (var leaf in life.Bank)
                    if (leaf.Life > 0) Leaf(leaf, 1788 + leaf.X / stretch, seasons.Autumn, false);
        }

        void Butterfly(Insect b, double time, int i, double activity)
        {
            double phase = i + time * (b.Perched ? 3 : 18 + i * .5);
            double wing = .69 + .33 * Math.Sin(phase);
            double light = activity * seasons.Spring * (b.Perched ? .73 : 1);
            int color = i % 3 == 0 ? 0x7afcff : i % 3 == 1 ? 0xff9b65 : 0xffc1ed;
            int x = (int)b.X, y = (int)b.Y - 11;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int j = 1; j <= 5; j++)
                {
                    double dx = s * j * 4.4 * wing / stretch;
                    double dy = j * (1.2 + .83 * wing);
                    Spark(x + (int)dx, y - (int)dy, color, light * .97, 14);
                    Spark(x + (int)(dx * .73), y + j, color, light * .64, 7);
                }
                Glyph(x + s * 21 * wing / stretch, y - 10, '*', 0xfffcdc, light);
                Glyph(x + s * 14 * wing / stretch, y - 6, s < 0 ? '{' : '}', color, light);
                Glyph(x + s * 8 * wing / stretch, y + 4, 'o', 0xffedbd, light);
                Spark(x + (int)(s * 4 / stretch), y - 10, 0xffedcb, light, 4);
            }
            Glyph(x, y, '|', 0xfff7ca, light);
        }

        void Pond(World world)
        {
            var life = world.Life;
            if (seasons.Summer > .01)
            {
                for (int i = 0; i < life.School.Length; i++) Fish(life.School[i], i, 1 - .75 * world.Weather.Rain);
                for (int i = 0; i < life.Dragonflies.Length; i++)
                {
                    Insect d = life.Dragonflies[i];
                    int dir = d.Site % 398 < 199 ? -1 : 1;
                    double light = seasons.Summer * (1 - world.Weather.Shelter);
                    double flap = 9 + 6 * Math.Sin(world.Time * 29 + i);
                    for (int j = 0; j < 7; j++)
                        Spark((int)(d.X - dir * 4 * j / stretch), (int)d.Y + j / 3, 0x48ffda, light, 8 - j / 2);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Glyph(d.X - dir * 8 / stretch, d.Y + flap * s, s == dir ? '/' : '\\', 0xa9fbff, light);
                        Glyph(d.X + dir * 2 / stretch, d.Y + flap * s, s == dir ? '\\' : '/', 0x8aeeff, light);
                        Spark((int)d.X, (int)(d.Y + flap * s), 0x74dbee, light, 10);
                    }
                    Glyph(d.X + dir * 4 / stretch, d.Y, 'o', 0xfaffaa, light);
                }
            }
            if (!Options.Petals) return;
            foreach (var leaf in life.Water)
                if (leaf.Life > 0) Leaf(leaf, leaf.X, 1 - seasons.Winter, true);
            if (seasons.Winter <= .01) return;
            foreach (var p in life.Powder)
                if (p.Life > 0)
                    for (int j = 0; j < 8; j++)
                    {
                        double r = p.Size * (1 + (6 - p.Life) * .8);
                        double x = p.X + r * Math.Cos(j * 4.7 + p.Life) / stretch;
                        double y = p.Y - j * r * .7;
                        Spark((int)x, (int)y, 0xc3f2ff, seasons.Winter, 8);
                        if (j % 2 == 0) Glyph(x, y, '*', 0xe6ffff, seasons.Winter);
                    }
            for (int i = 0; i < life.Ice.Length; i++)
            {
                int y = life.IceY(i);
                double x = life.IceX(i), root = i < 48 ? 0 : World.Width - 1;
                double light = seasons.Winter * life.Ice[i];
                for (int j = 0; j < 17; j++)
                {
                    double u = j / 16.0;
                    int px = (int)(root + u * (x - root));
                    int py = y + (int)(u * Math.Sin(i * 2.6) * 8);
                    Spark(px, py, 0x71baff, light * (.13 + .18 * u), 9);
                    if ((i + j) % 3 == 0) Glyph(px, py, "/-+*"[j % 4], 0x90d3ff, light * .48);
                }
                Glyph(x, y, i % 2 == 0 ? '*' : '+', 0xddffff, light);
            }
        }

        void Leaf(Drift leaf, double px, double power, bool afloat)
        {
            double alpha = power * Clamp(leaf.Life * .34) * (afloat ? .69 : .95);
            int x = (int)(px * density / scale), y = (int)((leaf.Y + leaf.Lift) / scale);
            double length = (leaf.Size + 1.4) / scale;
            int r = (int)length + 2;
            if (alpha < .01 || x < r || y < r || x >= width - r || y >= heightPixels - r) return;
            double angle = afloat ? .32 * Math.Sin(leaf.Angle) : leaf.Angle;
            double cs = Math.Cos(angle), sn = Math.Sin(angle);
            if (seasons.Autumn > .01) Lobes(x, y, cs, sn, length, alpha * seasons.Autumn, leaf.Pale);
            DrawPetal(x, y, r, cs, sn, length, length * (afloat ? .21 : .43), alpha, leaf.Pale);
            if (afloat) Spark((int)px, y * scale + 5, seasons.Pale, alpha * .35, 6);
        }

        // A travelling bend increases towards the fork of the tail. Project
        // the swim plane at half height to match the foreshortened water.
        void Fish(Koi koi, int index, double visibility)
        {
            double heading = koi.Heading;
            double cs = Math.Cos(heading), sn = Math.Sin(heading);
            double size = 1 + .14 * (index % 4);
            double light = visibility * seasons.Summer * (.65 + .11 * Math.Sin(koi.Beat * .36));
            for (int j = 0; j < 16; j++)
            {
                double u = j / 15.0, along = (24 - 91 * u) * size;
                double bend = size * u * u * 17 * Math.Sin(koi.Beat - 5 * u);
                double radius = size * (u < .78 ? 16 * Math.Sqrt(1 - Sq((u - .33) / .46)) : 2 + 87 * (u - .78));
                for (int s = -2; s <= 2; s++)
                {
                    if ((j > 12 && s == 0) || (j == 15 && Math.Abs(s) < 2)) continue;
                    double cross = bend + s * radius * .5;
                    double x = koi.X + (along * cs - cross * sn) / stretch;
                    double y = koi.Y + (along * sn + cross * cs) * .54;
                    bool pearl = (j + index * 3 + (s + 2) / 2) % 9 < 4 || j > 11;
                    int ink = pearl ? 0xffebca : (index % 3 == 0 ? 0xff9e31 : 0xff4916);
                    double gain = light * (s == 0 ? 1 : .7);
                    if (j == 1 && Math.Abs(s) == 2) ink = 0x0a2233;
                    Spark((int)x, (int)y, ink, gain * .94, 12);
                    if (j % 2 == 0 || s == 0)
                        Glyph(x, y, j > 11 ? '~' : "o@%+"[(j + s + 2) % 4], ink, gain);
                    if (j == 4 && Math.Abs(s) == 2)
                        for (int f = 1; f <= 5; f++)
                        {
                            double finX = x - (cs * 3 + s * sn * 1.6) * f / stretch;
                            double finY = y + (s * cs * 1.6 - sn * 3) * f * .54;
                            Spark((int)finX, (int)finY, 0xffb76a, light * .76, 8);
                            if (f == 4) Glyph(finX, finY, '~', 0xffdfba, light);
                        }
                }
            }
        }
    }
}
