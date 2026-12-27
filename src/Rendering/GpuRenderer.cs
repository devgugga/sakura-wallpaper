using System;
using System.Resources;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class GpuRenderer : SceneRenderer, IDisposable
    {
        readonly D3D11 gpu = new D3D11();
        readonly D3D11.Image terrain, background, scene, strip, waves, rows, atlas, sprites, canopy, motion;
        readonly float[] offsets = new float[Canopy.NodeCount * 4];
        int blossomCount;
        bool canopyDirty;
        readonly IntPtr canopyVS, spriteVS, spritePS, screenVS, backgroundPS, flashPS, shorePS, lakePS;
        readonly float[] scanlines = new float[(World.Height - Shore) * 8 + 8];
        readonly float[] instances;
        const int BandRows = 32;
        readonly int[] slots = new int[128 * 16];
        int radius;
        readonly int[] band;
        readonly System.Collections.BitArray land;
        int count;

        public GpuRenderer(Landscape landscape, int seed, IntPtr window)
            : this(landscape, seed, new[] { window }, null) {}

        // Windows are ordered left to right. Edges use world coordinates so
        // Detailed and Eco assign exactly the same scenery to each display.
        public GpuRenderer(Landscape landscape, int seed, IntPtr[] windows, int[] edges) : base(landscape, seed)
        {
            if (windows == null || windows.Length == 0 || Array.IndexOf(windows, IntPtr.Zero) >= 0)
                throw new ArgumentException("At least one valid window is required.", "windows");
            int[] pixels = null;
            if (edges != null)
            {
                if (edges.Length != windows.Length + 1 || edges[0] != 0 || edges[windows.Length] != World.Width)
                    throw new ArgumentException("Display edges must span the full scene.", "edges");
                pixels = new int[edges.Length];
                for (int i = 1; i < edges.Length; i++)
                {
                    if (edges[i] <= edges[i - 1] || (edges[i] & 1) != 0)
                        throw new ArgumentException("Display edges must increase and align to Eco pixels.", "edges");
                    pixels[i] = edges[i] * density / scale;
                }
            }
            try
            {
                gpu.Open(windows, width, heightPixels, pixels);
                string variant = scale + (density == 2 ? "Wide" : "");
                var shaders = new ResourceManager("Scene", typeof(GpuRenderer).Assembly);
                try
                {
                    canopyVS = gpu.Shader((byte[])shaders.GetObject("CanopyVS" + variant), true);
                    spriteVS = gpu.Shader((byte[])shaders.GetObject("SpriteVS" + variant), true);
                    spritePS = gpu.Shader((byte[])shaders.GetObject("SpritePS" + variant), false);
                    screenVS = gpu.Shader((byte[])shaders.GetObject("ScreenVS" + variant), true);
                    backgroundPS = gpu.Shader((byte[])shaders.GetObject("BackgroundPS" + variant), false);
                    flashPS = gpu.Shader((byte[])shaders.GetObject("FlashPS" + variant), false);
                    shorePS = gpu.Shader((byte[])shaders.GetObject("ShorePS" + variant), false);
                    lakePS = gpu.Shader((byte[])shaders.GetObject("LakePS" + variant), false);
                }
                finally { shaders.ReleaseAllResources(); }
                terrain = gpu.Texture(width, Ground / scale);
                background = gpu.Texture(width, Ground / scale, D3D11.Bgra, true);
                scene = gpu.Texture(width, Ground / scale, D3D11.Bgra, true);
                strip = gpu.Texture(width, Ground / scale - Shore / scale, D3D11.Bgra, true);
                waves = gpu.Texture(stride, Surface.Rows, D3D11.Float, dynamic: true);
                // A single row avoids padding each pair of scanline texels to the GPU row pitch.
                rows = gpu.Texture(2 * (World.Height - Shore) + 2, 1, D3D11.Float4, dynamic: true);
                band = new int[width * BandRows];
                land = new System.Collections.BitArray((Ground / scale - Shore / scale) * width);
                landscape.ReadTerrain(band, UploadTerrain);
                atlas = UploadGlyphs();
                SetTime(DateTime.UtcNow);

                // One batch holds either stars + canopy or petals + fireflies.
                int lines = (Math.Max(flowers.Length + 247 + 105, 220 * 2 + 92 + Landscape.Credit.Length * 320) + 127) / 128;
                sprites = gpu.Texture(256, lines, D3D11.Float4, dynamic: true);
                instances = new float[lines * 128 * 8];
                canopy = gpu.Texture(256, lines, D3D11.Float4);
                motion = gpu.Texture(Canopy.NodeCount, 1, D3D11.Float4, dynamic: true);
            }
            catch
            {
                gpu.Dispose();
                throw;
            }
        }

        void UploadTerrain(int first, int rows)
        {
            gpu.UploadRows(terrain, band, first, rows);
            int shore = Shore / scale;
            for (int y = Math.Max(first, shore); y < first + rows; y++)
                for (int x = 0; x < width; x++)
                    land[(y - shore) * width + x] = y * scale < Shore || band[(y - first) * width + x] != 0;
        }

        public override bool IsWater(int x, int y)
        {
            return y >= Ground || (y >= Shore && !land[(y / scale - Shore / scale) * width + x * density / scale]);
        }

        Ephemeris skyTime;
        int nextRow;

        internal override void PaintSky(Ephemeris time, bool gradual)
        {
            canopyDirty = true;
            painter.Begin(time);
            skyTime = time;
            nextRow = 0;
            if (!gradual) PaintBands(Ground / scale);
        }

        // Reuse the previous scene as staging space. Only replace the rows
        // refreshed this frame. Explicit user changes still paint immediately.
        void PaintBands(int budget)
        {
            int first = nextRow;
            int end = Math.Min(Ground / scale, first + budget);
            while (nextRow < end)
            {
                int rows = Math.Min(BandRows, end - nextRow);
                painter.Paint(band, skyTime, nextRow, rows, null);
                gpu.UploadRows(scene, band, nextRow, rows);
                nextRow += rows;
            }
            gpu.Target(background.Target, end - first, first);
            gpu.Resource(2, scene);
            gpu.Resource(3, terrain);
            gpu.Draw(screenVS, backgroundPS, 1, false);
            gpu.Resource(2, null);
            gpu.Resource(3, null);
            gpu.Target(gpu.Output, heightPixels);
        }

        // Store only rotations present on this tree. Derive the tile size from
        // the furthest covered pixel, so a different font never gets clipped.
        System.Collections.Generic.IEnumerable<Landscape.Stamp> AtlasStamps()
        {
            foreach (var stamp in flowers) yield return stamp;
            foreach (var stamp in symbols)
                if (stamp.Dots != null) yield return stamp;
        }

        internal override void DrawGlyph(int x, int y, Landscape.Stamp stamp, int color)
        {
            Sprite(x, y, color, slots[stamp.Slot] - 1);
        }

        D3D11.Image UploadGlyphs()
        {
            int used = 0;
            foreach (var stamp in AtlasStamps())
            {
                if (slots[stamp.Slot] != 0) continue;
                slots[stamp.Slot] = ++used;
                foreach (var p in stamp.Dots)
                {
                    int y = (int)Math.Round(p.Offset / (double)width);
                    radius = Math.Max(radius, Math.Max(Math.Abs(y), Math.Abs(p.Offset - y * width)));
                }
            }
            int side = radius * 2 + 1;
            int pitch = 64 * side, height = Math.Max(1, (used + 63) / 64) * side;
            var data = new byte[pitch * height];
            var image = gpu.Texture(pitch, height, D3D11.R8UInt);
            var seen = new bool[used];
            foreach (var stamp in AtlasStamps())
            {
                int slot = slots[stamp.Slot] - 1;
                if (seen[slot]) continue;
                seen[slot] = true;
                int origin = (slot / 64 * side + radius) * pitch + slot % 64 * side + radius;
                foreach (var p in stamp.Dots)
                {
                    int y = (int)Math.Round(p.Offset / (double)width);
                    // Zero denotes blank space. Nonzero coverage starts above 1/256.
                    data[origin + y * pitch + p.Offset - y * width] = checked((byte)(p.Alpha - 1));
                }
            }
            gpu.Upload(image, data);
            return image;
        }

        // Each instance occupies two float4 texels. A negative slot denotes a
        // procedural sprite with that radius. The second texel holds petal shape.
        int Sprite(int x, int y, float color, int slot)
        {
            if (count==instances.Length/8) Flush();
            int i = count++ * 8;
            instances[i] = x;
            instances[i + 1] = y;
            instances[i + 2] = color;
            instances[i + 3] = slot;
            instances[i + 4] = radius;
            instances[i + 6] = 0;
            return i + 4;
        }

        internal override void DrawSpark(int x, int y, int c, int radius, int extent)
        {
            int i = Sprite(x, y, c, -radius);
            instances[i] = extent;
        }

        internal override void DrawRain(int x, int y, int length, int tilt, int ink)
        {
            int i = Sprite(x, y, ink, -length);
            instances[i] = tilt;
            instances[i + 2] = -length;
        }

        internal override void DrawPetal(int x, int y, int r, double cs, double sn,
            double length, double thick, double alpha, bool pale)
        {
            int i = Sprite(x, y, (float)alpha, -r);
            instances[i] = (float)cs;
            instances[i + 1] = (float)sn;
            instances[i + 2] = (float)length;
            instances[i + 3] = (float)(pale ? -thick : thick);
        }

        void Flush()
        {
            if (count == 0) return;
            gpu.Stream(sprites, instances, count * 8);
            gpu.Resource(0, sprites, true);
            gpu.Resource(1, atlas);
            gpu.Draw(spriteVS, spritePS, count, true);
            gpu.Resource(0, null, true);
            count = 0;
        }

        void PrepareLake(World state)
        {
            for (int j = 0; j < World.Height - Shore; j += (j < Ground - Shore ? scale : 2))
            {
                int dx, ySky, yTree, level, shine;
                ReflectionRow(j, state.Time, out dx, out ySky, out yTree, out level, out shine);
                int i = j * 8;
                scanlines[i] = dx;
                scanlines[i + 1] = ySky;
                scanlines[i + 2] = yTree;
                scanlines[i + 3] = level;
                scanlines[i + 4] = shine;
                scanlines[i + 5] = painter.LightX;
                scanlines[i + 6] = painter.WaterColor;
                scanlines[i + 7] = painter.Glint;
            }

            // Share the palette and lightning parameters across all passes.
            int palette=scanlines.Length-8;
            scanlines[palette+4]=flash;
            scanlines[palette+5]=strike;
            scanlines[palette]=seasons.Edge;
            scanlines[palette+1]=seasons.Pale;
            scanlines[palette+2]=seasons.Petal;
            gpu.Stream(waves, state.Lake.Heights, state.Lake.Heights.Length);
            gpu.Stream(rows, scanlines, scanlines.Length);
            // Grounded leaves also need the palette before the reflection pass.
            gpu.Resource(5, rows);
        }

        void Lake()
        {
            gpu.Target(strip.Target, Ground / scale - Shore / scale);
            gpu.Resource(2, scene);
            gpu.Resource(3, background);
            gpu.Resource(4, waves);
            gpu.Draw(screenVS, shorePS, 1, false);
            gpu.Target(gpu.Output, heightPixels);
            gpu.Resource(6, strip);
            gpu.Draw(screenVS, lakePS, 1, false);
            gpu.Resource(6, null);
            gpu.Resource(2, null);
            gpu.Resource(3, null);
        }

        void CacheBlossoms(Canopy tree)
        {
            count = 0;
            for (int n = 0; n < flowers.Length; n++)
            {
                int ink = seasons.Ink[n];
                if (ink == 0) continue;
                var b = tree.Flowers[n];
                int i = Sprite(0, 0, ink, slots[flowers[n].Slot] - 1);
                instances[i-4] = b.X;
                instances[i-3] = b.Y;
                instances[i+1] = b.Node;
                instances[i+2] = n % 7 - 3;
                instances[i+3] = 1 + .16f * (n % 5 - 2);
            }
            blossomCount = count;
            gpu.Upload(canopy, instances);
            count = 0;
            canopyDirty = false;
        }

        public override void Draw(World state)
        {
            if (nextRow < Ground / scale) PaintBands(BandRows);
            if (canopyDirty) CacheBlossoms(state.Tree);
            PrepareFlash(state);
            PrepareLake(state);
            if (flash == 0) gpu.CopyImage(scene, background);
            else
            {
                gpu.Target(scene.Target, Ground / scale);
                gpu.Resource(2, background);
                gpu.Draw(screenVS, flashPS, 1, false);
                gpu.Resource(2, null);
            }
            gpu.Target(scene.Target, heightPixels);
            if (Options.Stars && painter.Night > .01) Stars(state.Time);
            StormLight(state);
            if (flash == 0)
            {
                Flush();
                state.Tree.CopyMotion(offsets);
                gpu.Stream(motion, offsets, offsets.Length);
                gpu.Resource(0, canopy, true);
                gpu.Resource(7, motion, true);
                gpu.Resource(1, atlas);
                gpu.Draw(canopyVS, spritePS, blossomCount, true);
                gpu.Resource(7, null, true);
                gpu.Resource(0, null, true);
            }
            else for (int n = 0; n < flowers.Length; n++)
            {
                double x, y;
                if (seasons.Ink[n]==0) continue;
                state.Tree.Position(n, out x, out y);
                int ink = seasons.Ink[n];
                ink = BlossomInk(ink, x, y);
                Sprite((int)(x * density / scale + .5), (int)(y / scale + .5), ink, slots[flowers[n].Slot] - 1);
            }
            Branches(state);
            Flush();
            Lake();
            Petals(state);
            Flush();
        }

        public bool Present() { return gpu.Present(); }
        public int[] ReadBack() { return gpu.ReadBack(); }
        public int[] ReadDisplay(int index) { return gpu.ReadDisplay(index); }
        public void Dispose() { gpu.Dispose(); }
    }
}
