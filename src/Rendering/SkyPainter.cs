using System;
using Sakura.Domain;

namespace Sakura.Rendering
{
    // The distant light field is cached. Only particles, petals and water need a
    // new frame at display cadence. Celestial paths are staged for this valley.
    internal sealed class SkyPainter
    {
        const int Step = 8, Columns = World.Width / Step + 1, Rows = World.Shore / Step + 2;
        internal readonly Landscape art;
        readonly int[] field = new int[Columns * Rows];
        readonly double[] vapor = new double[Rows * Columns];
        readonly int[] blendRow = new int[Columns];
        readonly int scale, width, density;
        // Most eight-unit spans see one ridge layer (or only sky). Classify
        // them once from the sampled columns, retaining pixel tests at edges.
        readonly short[] firstRidge = new short[4 * Columns], lastRidge = new short[4 * Columns];
        readonly short[] covered = new short[Columns];
        readonly byte[] canopy = new byte[Columns * Rows];
        readonly Seasons seasons;
        public int LightX, WaterColor, Glint;
        public double Night, Strength, Cloud;
        // Compensate the sky disks for the final horizontal expansion.
        readonly double Stretch;
        int top, middle, bottom, light, haze;
        internal double sunY, sunX, Altitude, Dawn;
        double warm, day, morning, moon;
        const int MoonX = 771, MoonY = 335;
        const string Alphabet = ".:-~+i=x*%#@8Aa/{}01&";
        public bool OnMoon(int x,int y){
            double dx = (x - MoonX) * Stretch;
            return dx * dx + (y-MoonY)*(y-MoonY)<144*144;
        }

        public SkyPainter(Landscape art,Seasons seasons)
        {
            this.seasons=seasons;
            this.art = art;
            Stretch = art.Stretch;
            scale = art.Scale;
            width = art.Width;
            density = art.Density;
            int span = Step * density;
            for (int cell = 0; cell < Columns - 1; cell++)
            {
                covered[cell] = World.Shore;
                for (int layer = 0; layer < 4; layer++)
                {
                    int start = layer * art.Columns + cell * span;
                    short low = art.Ridges[start], high = low;
                    for (int i = scale; i < span; i += scale)
                    {
                        short y = art.Ridges[start + i];
                        if (y < low) low = y;
                        if (y > high) high = y;
                    }
                    firstRidge[layer * Columns + cell] = low;
                    lastRidge[layer * Columns + cell] = high;
                    if (high < covered[cell]) covered[cell] = high;
                }
            }
            // Build one low-resolution light mask in projected canopy space.
            // Horizontal distance is measured after final display scaling.
            foreach (var point in art.Anchors)
            {
                int x=(int)Math.Round(point.X/Step), y=(int)Math.Round(point.Y/Step);
                int reach=(int)(11/Stretch);
                for (int j=Math.Max(0,y-11); j<=Math.Min(Rows-1,y+11); j++)
                    for (int i=Math.Max(0,x-reach); i<=Math.Min(Columns-1,x+reach); i++)
                    {
                        double dx=(i-x)*Stretch;
                        double w=1-(dx*dx+(j-y)*(j-y))/121;
                        if (w>0) field[j*Columns+i]+=(int)(w*w*w*32);
                    }
            }
            for (int k=0;k<field.Length;k++)
                canopy[k]=(byte)(255*(1-Math.Exp(-field[k]/(1800*Stretch))));
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < Columns; i++)
                {
                    double u = i * density / 33.0, v = (j + i * density * .092) / 5.0;
                    double n = Noise(u, v) + .48 * Noise(2.1 * u, 2.9 * v) + .24 * Noise(5.7 * u, 5.1 * v);
                    vapor[j * Columns + i] = Smooth(.03, .62, n) * Smooth(2, 26, j);
                }
        }

        static double Smooth(double start, double end, double value)
        {
            double f = Math.Max(0, Math.Min(1, (value - start) / (end - start)));
            return f * f * (3 - 2 * f);
        }

        static double Hash(int i)
        {
            uint n = unchecked((uint)i * 747796405u + 2891336453u);
            n = unchecked(((n >> ((int)(n >> 28) + 4)) ^ n) * 277803737u);
            return ((n >> 22) ^ n) / 4294967296.0;
        }

        internal static double Noise(double x, double y)
        {
            int i = (int)x + 619 * (int)y;
            double u = Smooth(0, 1, x - (int)x), v = Smooth(0, 1, y - (int)y);
            return (1 - v) * (Hash(i) * (1 - u) + Hash(i + 1) * u) + v * (Hash(i + 619) * (1 - u) + Hash(i + 620) * u) - .5;
        }

        static int Mix(int a, int b, double f)
        {
            return Lerp(a, b, Math.Min(256, Math.Max(0, (int)(256 * f))));
        }

        internal static int Lerp(int a, int b, int f)
        {
            int rb = unchecked((a & 0xff00ff) * (256 - f) + (b & 0xff00ff) * f);
            return (rb >> 8 & 0xff00ff) | (((a & 0xff00) * (256 - f) + (b & 0xff00) * f) >> 8 & 0xff00);
        }

        void Palette(Ephemeris sky)
        {
            double h = sky.Altitude + .833;
            Night = 1 - Smooth(-11, -1, h);
            day = Smooth(3, 27, h);
            warm = Smooth(-10, 1, h) * (1 - Smooth(3, 23, h));
            morning = 1 - Smooth(-22, 22, sky.HourAngle);
            Altitude = sky.Altitude;
            Dawn = morning * Smooth(-9, 0, h) * (1 - Smooth(2, 18, h));
            moon = sky.Illuminated;
            // Keep both crossings framed by the two ridges.
            sunX = 832 + Math.Sin(sky.HourAngle * Math.PI / 180) * 111;
            sunY = 178 + 695 * Math.Exp(-Math.Max(-5, h) * .061);
            top = Mix(0x020617, Mix(Mix(0x301d55, 0x193267, morning), 0x104474, day), 1 - Night);
            middle = Mix(0x10223e, Mix(Mix(0xc44170, 0xb87597, morning), 0x348da9, day), 1 - Night);
            bottom = Mix(0x16374d, Mix(Mix(0xff7233, 0xffc573, morning), 0xa8e4ce, day), Smooth(-12, -1, h));
            light = Mix(Mix(0xff6821, 0xffaf50, morning), 0xfff6c7, day);
            haze = Mix(Mix(0xf36753, 0xffaf8b, morning), 0x99e8ef, day);
            LightX = (int)(sunX * (1 - Night) + MoonX * Night);
            WaterColor = Mix(0x020813, Mix(0x190d25, 0x08263a, day), 1 - Night);
            Glint = Mix(Mix(0xff8540, 0xffcd7c, morning), 0x81c7e6, Math.Max(Night, day));
            top=Mix(top,seasons.Zenith,.82*Night);
            middle=Mix(middle,seasons.Mist,.16+.18*Night);
            bottom=Mix(bottom,seasons.Mist,.30+.31*Night);
            bottom=Rgb.Add(bottom,Rgb.Color(0xff6814,.35*seasons.Autumn*Night));
            WaterColor=Mix(WaterColor,seasons.Lake,.30+.56*Night);
            Glint=Mix(Glint,seasons.Edge,.44*seasons.Autumn+.3*seasons.Summer);
            WaterColor = Mix(WaterColor, 0x0d1d30, Cloud * .49);
            Strength = Night * (.15 + .85 * moon) + (1 - Night) * (1 + .42 * warm);
        }

        void Atmosphere()
        {
            for (int j = 0; j < Rows; j++)
            {
                int y = j * Step;
                int baseColor = Mix(top, middle, Smooth(-70, 502, y));
                baseColor = Mix(baseColor, bottom, Smooth(310, 748, y));
                for (int i = 0; i < Columns; i++)
                {
                    int x = i * Step, k = j * Columns + i;
                    double dx = (x - sunX) * Stretch, dy = y - sunY;
                    double distance = dx * dx + dy * dy;
                    double mx = (x - MoonX) * Stretch, my = y - MoonY;
                    double lunar = mx * mx + my * my;
                    double glow = Night * (.12 + .88 * moon) * (.53 * Math.Exp(-lunar / 236000) + .7 * Math.Exp(-lunar / 45300));
                    int col = Rgb.Add(baseColor, Rgb.Color(0x4087ad, glow));
                    double a = Math.Atan2(dx, dy);
                    double shaft = .82 + .052 * Math.Sin(a * 21 + .18) + .031 * Math.Cos(a * 46 + 2.4) + .048 * Math.Sin(a * 13);
                    double halo = (1 - Night) * (.43 * Math.Exp(-distance / 220000) + .57 * Math.Exp(-distance / 29000));
                    col = Rgb.Add(col, Rgb.Color(light, halo * shaft * (1.03 - .34 * day)));
                    col = Rgb.Add(col, Rgb.Color(0xffad50, warm * .40 * Math.Exp(-distance / 150000)));
                    // A curtain of light only in the winter night sky. Break
                    // the arcs into fine vertical shafts on the ASCII lattice.
                    if (seasons.Winter*Night>.01)
                    {
                        double ribbon=241+97*Math.Sin(.0038*x-.8)+38*Math.Cos(.012*x);
                        double v=ribbon-y;
                        double beam=.52+.13*Hash(i*993)+.30*Math.Cos(i*.42+v*.013);
                        double strength=seasons.Winter*Night*beam*Smooth(-47,8,v)*
                            Smooth(306,0,v)*Smooth(0,100,y)*Smooth(190,850,Math.Abs(mx));
                        col=Rgb.Add(col,Rgb.Color(Mix(0x20bda4,0x9541cd,Smooth(5,190,v)),strength));
                    }
                    double clouds = vapor[k];
                    col = Mix(col, Mix(0x433765, 0xffdbad, Math.Max(day, Smooth(0, 613, y))), clouds * (1 - Night) * .46);
                    if (Cloud > 0)
                    {
                        double billow = .54 * clouds + .46 * Smooth(-.42,.51,Noise(i*.043,j*.13));
                        int veil = Mix(0x0d1428,0x537a99,(.32 + .68 * billow) *
                            (.44 + .56 * day) * Smooth(-190,530,y));
                        col = Mix(col, veil, Cloud * (.52 + .47 * billow));
                    }
                    double vignette = (.42 + .58 * Smooth(-60, 650, x)) * (1 - .60 * Smooth(1000, 2530, x));
                    field[k]=Rgb.Color(col,vignette * (.91 + .09 * Smooth(0, 310, y)));
                }
            }
        }

        // Blend a coarse continuous sky at native resolution. The terrain is a
        // second pass so a rising disk slips behind the actual jagged ridgeline.
        int firstRow, endRow;
        public void Begin(Ephemeris sky)
        {
            Palette(sky);
            Atmosphere();
            for (int i = 0; i < Columns; i++)
                valley[i] = .19 + .56 * Math.Exp(-Math.Pow((i * Step + 4 - sunX) * Stretch / 643, 2));
        }

        // All coordinates stay in world space until indexing the current band.
        // On Direct3D the static layer is added by the background shader.
        public void Paint(int[] target, Ephemeris sky, int first, int count, int[] original)
        {
            firstRow = first;
            endRow = first + count;
            int horizon = (World.Shore + scale - 1) / scale;
            if (endRow > horizon)
            {
                int start = Math.Max(first, horizon);
                int length = (endRow - start) * width;
                if (original == null)
                    Array.Clear(target, (start - first) * width, length);
                else
                    for (int i = 0; i < length; i++)
                        target[(start - first) * width + i] = original[start * width + i] & 0xffffff;
            }
            if (first >= horizon) return;
            int span = Step * density / scale;
            int increment = 256 / span;
            for (int y = first * scale; y < Math.Min(endRow, horizon) * scale; y += scale)
            {
                int line = (y / scale - first) * width, k = y / Step * Columns;
                int f = (y % Step) * 256 / Step;
                for (int c = 0; c < Columns; c++)
                    blendRow[c] = Lerp(field[k + c], field[k + c + Columns], f);
                for (int c = 0; c < Columns - 1; c++)
                {
                    if (y >= covered[c]) { line += span; continue; }
                    int left = blendRow[c], right = blendRow[c + 1];
                    for (int a = 0; a < span; a++)
                        target[line++] = Lerp(left, right, a * increment);
                }
            }

            Dust(target);
            if (Night > .001)
                Disk(target, sky, true);
            if (Night < .999)
                Disk(target, sky, false);
            Terrain(target, original);
            Ridgelines(target);
            // The crown stands in front of the ridges. A distant mountain
            // must never cut a hard silhouette across its light.
            for (int y=first*scale;y<Math.Min(endRow,horizon)*scale;y+=scale)
            {
                int line=(y/scale-first)*width, row=y/Step*Columns;
                int f=y%Step;
                for (int i=0;i<Columns-1;i++)
                {
                    int k=row+i;
                    int a=canopy[k]*(Step-f)+canopy[k+Columns]*f;
                    int b=canopy[k+1]*(Step-f)+canopy[k+Columns+1]*f;
                    if ((a|b)==0) continue;
                    for (int j=0;j<span;j++)
                    {
                        int dest=line+i*span+j;
                        int power=(a*(span-j)+b*j)/(Step*span*2);
                        target[dest]=Rgb.Add(target[dest],Rgb.Mul(seasons.Halo,power));
                    }
                }
            }
        }

        void Mark(int[] data, int x, int y, int ch, int ink, double amount)
        {
            if (x < 24 || x >= art.Columns - 24 || y < 24 || y > World.Shore - 24 || amount < .02)
                return;
            int row = y / scale;
            if (row + 12 < firstRow || row - 12 >= endRow) return;
            int center = (row - firstRow) * width + x / scale;
            int color = Rgb.Color(ink, amount);
            foreach (var dot in art.Character(ch))
            {
                int k = center + dot.Offset;
                if ((uint)k >= (uint)data.Length) continue;
                data[k] = Rgb.Add(data[k], Rgb.Mul(color, dot.Alpha));
            }
        }

        void Dust(int[] target)
        {
            if (Night > 0)
            {
                for (int n = 1; n < 3500 * density; n++)
                {
                    int x = (int)(art.Columns * Hash(n * 21)), y = (int)(850 * Hash(n * 13 + 1));
                    if (y / scale + 12 < firstRow || y / scale - 12 >= endRow) continue;
                    double s = Hash(n * 15 + 3), b = Night * (1 - Cloud) * (.09 + .46 * s * s) * Smooth(0, 530, x);
                    int k = (y / scale - firstRow) * width + x / scale;
                    int ink = n % 8 == 0 ? 0xffcebe : 0xc0eaff;
                    if ((uint)k < (uint)target.Length)
                        target[k] = Rgb.Add(target[k], Rgb.Color(ink, b));
                    if (s > .96)
                        Mark(target, x, y, '+', ink, b * .67);
                }
            }

            if (Night < 1)
            {
                int start = Math.Max(3, (firstRow - 12) * scale / Step);
                int end = Math.Min(Rows - 2, (endRow + 12) * scale / Step + 1);
                for (int j = start; j < end; j++)
                    for (int i = 3; i < Columns - 3; i++)
                    {
                        int k = j * Columns + i;
                        double a = (1 - Night) * vapor[k] * (.1 + .47 * Hash(k));
                        Mark(target, i * Step * density, j * Step, Alphabet[(k * 47 + i) % Alphabet.Length], 0xffeaba, a);
                    }
            }
        }

        void Disk(int[] target, Ephemeris sky, bool lunar)
        {
            double r = lunar ? 141 : 131 - 34 * day;
            double cx = (lunar ? MoonX : sunX) * density, cy = lunar ? MoonY : sunY;
            if (cy + 160 < firstRow * scale || cy - 160 > endRow * scale) return;
            double visible = (lunar ? Night : 1 - Night) * (1 - .91 * Cloud);
            int edge = (int)Math.Ceiling(r + 2);
            int side = sky.Waxing != sky.Southern ? 1 : -1;
            double tilt = side * 2 * Math.Sqrt(moon * (1 - moon)), front = 2 * moon - 1;
            for (int j = -edge; j <= edge; j += scale)
            {
                int y = (int)cy + j;
                if (y < firstRow * scale || y >= endRow * scale || y >= World.Shore)
                    continue;
                for (int i = -edge; i <= edge; i += scale)
                {
                    double dx = i * Stretch / density;
                    double distance = Math.Sqrt(dx * dx + j * j);
                    if (distance > r + 1)
                        continue;
                    double x = dx / r, v = j / r, z = Math.Sqrt(Math.Max(0, 1 - x * x - v * v));
                    double lit = lunar ? Smooth(-.026, .026, tilt * (.966 * x - .259 * v) + front * z) : 1;
                    int color;
                    if (lunar)
                    {
                        double maria = .44 + .33 * Noise(7 + 4 * x, 6 + 4 * v) + .26 * Noise(12 + 11 * x, 14 + 11 * v) + .23 * Smooth(.7, 1, distance / r);
                        color = Mix(0x101f36, Mix(0x28577c, 0xace6ff, maria), lit);
                    }
                    else
                        color = Mix(Mix(0xff7c22, 0xffe082, Smooth(1, -1, v)), 0xfff1ae, day);
                    color = Mix(color, lunar ? 0xd5ffff : 0xfffee5, lit * Smooth(r - 3, r, distance));
                    int k = (y / scale - firstRow) * width + ((int)cx + i) / scale;
                    target[k] = Mix(target[k], color, visible * Smooth(r + 1, r - 1, distance));
                }
            }

            for (int j = -136; j <= 136; j += 8)
                for (int i = -138; i <= 138; i += 6)
                {
                    double x = i * Stretch / density / r, v = j / r;
                    if (x * x + v * v > .955)
                        continue;
                    double z = Math.Sqrt(1 - x * x - v * v);
                    double lit = lunar ? Smooth(-.025, .025, tilt * (.966 * x - .259 * v) + front * z) : 1;
                    int id = (j + 140) * 317 + i + 152;
                    Mark(target, (int)cx + i, (int)cy + j, Alphabet[(int)(Hash(id * 1753) * Alphabet.Length)], lunar ? 0xcbfaff : 0xfff6e8, visible * (lit * .74 + .04) * (.5 + .62 * Hash(id)));
                }
        }

        // The distant forest follows the four actual ridge profiles. Snow
        // gathers on high peaks and breaks into wind-carved gullies lower down.
        void Ridgelines(int[] target)
        {
            int lo=firstRow*scale, hi=Math.Min(endRow*scale,World.Shore);
            double snow=seasons.Winter;
            for (int x=0;x<art.Columns;x+=scale)
            {
                int crest=World.Shore;
                for (int layer=3;layer>=0;layer--)
                {
                    int y=art.Ridges[layer*art.Columns+x], limit=crest;
                    crest=Math.Min(crest,y);
                    if (y>=limit || y>=hi+48 || y+256<lo) continue;
                    double height=Smooth(800,390,y);
                    double drift=.5+.28*Math.Sin(.059*x+layer)+.17*Math.Cos(.139*x-y*.05);
                    int depth=(int)(8+height*(26+105*drift));
                    int edge=Rgb.Color(seasons.Mist,.11+.13*height);
                    int ice=Rgb.Color(0xacdbff,snow*(.27+.36*height)*(1-.74*Smooth(0,96,canopy[(y/Step)*Columns+x/(Step*density)]))*(.36+.64*drift));
                    int start=Math.Max(firstRow,(y+scale-1)/scale);
                    int stop=Math.Min(hi,Math.Min(limit,y+depth));
                    for (int row=start;row*scale<stop;row++)
                    {
                        int k=(row-firstRow)*width+x/scale;
                        double f=1-(row*scale-y)/(double)depth;
                        int light=Rgb.Mul(edge,(int)(f*f*255));
                        if (snow>.001)
                            light=Rgb.Add(light,Rgb.Mul(ice,(int)(255*f*Smooth(.02,.47,f+drift*.24))));
                        target[k]=Rgb.Add(target[k],light);
                    }
                    if (x%8!=0) continue;
                    double seed=Hash(71*x+layer*1447);
                    int n=1+(int)(seed*(2+seasons.Summer*3));
                    for(int j=0;j<n;j++)
                    {
                        int ink=j==n-1 && snow>.4 ? 0xb7e5ff : seasons.Grass;
                        Mark(target,x,y+6-6*j,layer%2==0?'^':'/',ink,
                            (.055+.16*seed+.12*snow)*(1-.17*layer));
                    }
                    if (seed>.55)
                        Mark(target,x,y+(int)(depth*Hash(x+21)),snow>.5?'*':'+',seasons.Pale,.21*seed);
                }
            }
        }

        // Haze changes slowly across a slope. Evaluate it once per eight world
        // units and scan contiguous rows rather than walking a full column per pixel.
        readonly double[] valley = new double[Columns];
        void Terrain(int[] target, int[] original)
        {
            int stop = Math.Min(World.Shore, endRow * scale);
            int span = Step * density / scale;
            for (int y = firstRow * scale; y < stop; y += scale)
            {
                double elevation = (1 - Night) * (.75 + .25 * Smooth(360, 850, y));
                int line = (y / scale - firstRow) * width;
                int src = (y / scale) * width;
                for (int cell = 0; cell < Columns - 1; cell++)
                {
                    double amount = valley[cell] * elevation;
                    int front = 3;
                    while (front >= 0 && y < firstRidge[front * Columns + cell]) front--;
                    if (front < 0 && original == null) continue;
                    if (front >= 0 && y >= lastRidge[front * Columns + cell])
                    {
                        int flat = Rgb.Color(haze, (1 - front * .28) * amount);
                        int start = cell * span;
                        if (original == null)
                            for (int i = start; i < start + span; i++) target[line+i] = flat;
                        else
                            for (int i = start; i < start + span; i++)
                                target[line+i] = Rgb.Add(flat, original[src+i]);
                        continue;
                    }
                    int last = -2, tint = 0;
                    for (int i = cell * span; i < (cell + 1) * span; i++)
                    {
                        int layer = front;
                        while (layer >= 0 && y < art.Ridges[layer * art.Columns + i * scale]) layer--;
                        if (layer != last)
                        {
                            if (layer >= 0) tint = Rgb.Color(haze, (1 - layer * .28) * amount);
                            last = layer;
                        }
                        int color = layer < 0 ? target[line+i] : tint;
                        target[line+i] = original == null ? color : Rgb.Add(color, original[src+i]);
                    }
                }
            }
        }
    }
}
