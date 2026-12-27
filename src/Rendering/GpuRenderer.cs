using System;
using System.Resources;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class GpuRenderer : SceneRenderer, IDisposable
    {
        readonly D3D11 gpu = new D3D11();
        readonly D3D11.Image terrain, background, scene, strip, reflection, waves, rows, atlas, sprites, canopy, motion;
        readonly float[] offsets = new float[Canopy.NodeCount * 4];
        readonly IntPtr airPS;
        bool airActive;
        D3D11.Image sunField, fogField;
        int blossomCount;
        bool canopyDirty;
        readonly IntPtr canopyVS, spriteVS, spritePS, screenVS, backgroundPS, flashPS, reflectionPS, shorePS, lakePS;
        readonly float[] scanlines = new float[(World.Height - Shore) * 8 + 12];
        readonly float[] instances;
        const int BandRows = 32;
        readonly int[] slots = new int[128 * 16];
        int radius;
        const int WavePitch = 512;
        readonly int[] band;
        readonly System.Collections.BitArray land;
        int count;
        bool foreground;
        int canopyLeft, canopyRight, dirtyLeft, dirtyRight;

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
                    airPS = gpu.Shader((byte[])shaders.GetObject("AirPS" + variant), false);
                    canopyVS = gpu.Shader((byte[])shaders.GetObject("CanopyVS" + variant), true);
                    spriteVS = gpu.Shader((byte[])shaders.GetObject("SpriteVS" + variant), true);
                    spritePS = gpu.Shader((byte[])shaders.GetObject("SpritePS" + variant), false);
                    screenVS = gpu.Shader((byte[])shaders.GetObject("ScreenVS" + variant), true);
                    backgroundPS = gpu.Shader((byte[])shaders.GetObject("BackgroundPS" + variant), false);
                    flashPS = gpu.Shader((byte[])shaders.GetObject("FlashPS" + variant), false);
                    reflectionPS = gpu.Shader((byte[])shaders.GetObject("ReflectionPS" + variant), false);
                    shorePS = gpu.Shader((byte[])shaders.GetObject("ShorePS" + variant), false);
                    lakePS = gpu.Shader((byte[])shaders.GetObject("LakePS" + variant), false);
                }
                finally { shaders.ReleaseAllResources(); }
                terrain = gpu.Texture(width, Ground / scale);
                background = gpu.Texture(width, Ground / scale, D3D11.Bgra, true);
                scene = gpu.Texture(width, Ground / scale, D3D11.Bgra, true);
                strip = gpu.Texture(width, Ground / scale - Shore / scale, D3D11.Bgra, true);
                reflection = gpu.Texture(World.Width / 8, ReflectionRows, D3D11.UInt2, true);
                waves = gpu.Texture(WavePitch, (stride * Surface.Rows + WavePitch - 1) / WavePitch,
                    D3D11.Float, dynamic: true);
                // A single row avoids padding each pair of scanline texels to the GPU row pitch.
                rows = gpu.Texture(2 * (World.Height - Shore) + 3, 1, D3D11.Float4, dynamic: true);
                band = new int[width * BandRows];
                land = new System.Collections.BitArray((Ground / scale - Shore / scale) * width);
                landscape.ReadTerrain(band, UploadTerrain);
                atlas = UploadGlyphs();
                gpu.Resource(1, atlas);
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
            // Repainting borrows scene as staging space, invalidating its cache.
            dirtyLeft = 0;
            dirtyRight = width;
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
            gpu.FirstOutput();
        }

        // Store only rotations present on this tree. Derive the tile size from
        // the furthest covered pixel, so a different font never gets clipped.
        System.Collections.Generic.IEnumerable<Landscape.Stamp> AtlasStamps()
        {
            foreach (var stamp in flowers) yield return stamp;
            foreach (var stamp in feathers) yield return stamp;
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
                // Pack the non-transparent half-extents with the slot in one
                // exactly representable float. Atlas addressing keeps its full pitch.
                int halfX = 0, halfY = 0;
                foreach (var p in stamp.Dots)
                {
                    int y = (int)Math.Round(p.Offset / (double)width);
                    halfX = Math.Max(halfX, Math.Abs(p.Offset - y * width));
                    halfY = Math.Max(halfY, Math.Abs(y));
                }
                radius = Math.Max(radius, Math.Max(halfX, halfY));
                slots[stamp.Slot] = 1 + (used++ | halfX << 11 | halfY << 15);
            }
            int side = radius * 2 + 1;
            int pitch = 64 * side, height = Math.Max(1, (used + 63) / 64) * side;
            var data = new byte[pitch * height];
            var image = gpu.Texture(pitch, height, D3D11.R8UInt);
            var seen = new bool[used];
            foreach (var stamp in AtlasStamps())
            {
                int slot = (slots[stamp.Slot] - 1) & 2047;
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
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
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

        internal override void DrawAir(int[] field, bool upload, int top, int offset, int gain, int tint)
        {
            bool mist = top != 0;
            if (mist && fogField == null) fogField = gpu.Texture(Pitch, LakeRows);
            if (!mist && sunField == null) sunField = gpu.Texture(Pitch, SunRows);
            var image = mist ? fogField : sunField;
            if (upload) gpu.Upload(image, field);
            int start = scanlines.Length - 4 + (mist ? 2 : 0);
            scanlines[start] = tint;
            scanlines[start + 1] = mist ? offset : gain;
            airActive = true;
        }

        void Flush()
        {
            if (count == 0) return;
            gpu.Stream(sprites, instances, count * 8);
            gpu.Resource(0, sprites, true);
            if (foreground) gpu.DrawOutputs(spriteVS, spritePS, count, true);
            else
            {
                // Stars, buds and banked leaves can reach beyond the canopy.
                // Include their actual screen bounds before reusing the batch.
                for (int i = 0; i < count * 8; i += 8)
                {
                    int x = (int)instances[i];
                    int r = instances[i + 3] < 0 && instances[i + 6] != 0
                        ? -(int)instances[i + 3] : (int)instances[i + 4];
                    if (x - r < dirtyLeft) dirtyLeft = x - r;
                    if (x + r >= dirtyRight) dirtyRight = x + r + 1;
                }
                gpu.Draw(spriteVS, spritePS, count, true);
            }
            gpu.Resource(0, null, true);
            count = 0;
        }

        void PrepareLake(World state)
        {
            SetLakeClock(state.Time);
            for (int j = 0; j < World.Height - Shore; j += (j < Ground - Shore ? scale : 2))
            {
                int dx, ySky, yTree, level, shine;
                ReflectionRow(j, out dx, out ySky, out yTree, out level, out shine);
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
            int palette=scanlines.Length-12;
            airActive = false;
            Array.Clear(scanlines, palette + 8, 4);
            AtmosphereLayers(state);
            scanlines[palette+4]=flash;
            scanlines[palette+5]=strike;
            scanlines[palette+6]=(float)stretch;
            scanlines[palette+7]=cloudBlend;
            scanlines[palette]=seasons.Edge;
            scanlines[palette+1]=seasons.Pale;
            scanlines[palette+2]=seasons.Petal;
            gpu.Stream(waves, state.Lake.Heights, state.Lake.Heights.Length);
            gpu.Stream(rows, scanlines, scanlines.Length);
            // Grounded leaves also need the palette before the reflection pass.
            gpu.Resource(5, rows);
        }

        // Scanlines below the island come in pairs even on the detailed grid.
        int ReflectionRows { get { return Ground / scale - Shore / scale + (World.Height - Ground) / 2; } }

        void Lake()
        {
            gpu.Target(reflection.Target, ReflectionRows);
            gpu.Resource(4, waves);
            gpu.Draw(screenVS, reflectionPS, 1, false);
            gpu.Target(strip.Target, Ground / scale - Shore / scale);
            gpu.Resource(2, scene);
            gpu.Resource(3, background);
            gpu.Resource(9, reflection);
            gpu.Draw(screenVS, shorePS, 1, false);
            gpu.FirstOutput();
            gpu.Resource(6, strip);
            if (airActive)
            {
                gpu.Resource(3, sunField);
                gpu.Resource(8, fogField);
                gpu.DrawOutputs(screenVS, airPS, 1, false);
                gpu.Resource(8, null);
            }
            else gpu.DrawOutputs(screenVS, lakePS, 1, false);
            gpu.Resource(9, null);
            gpu.Resource(6, null);
            gpu.Resource(2, null);
            gpu.Resource(3, null);
        }

        void CacheBlossoms(Canopy tree)
        {
            count = 0;
            canopyLeft = World.Width;
            canopyRight = 0;
            for (int n = 0; n < flowers.Length; n++)
            {
                int ink = seasons.Ink[n];
                if (ink == 0) continue;
                var b = tree.Flowers[n];
                canopyLeft = Math.Min(canopyLeft, (int)b.X);
                canopyRight = Math.Max(canopyRight, (int)b.X + 1);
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

        D3D11.Image oldSky;
        int cloudBlend;
        internal override void RememberSky()
        {
            if (oldSky == null) oldSky = gpu.Texture(width, Ground / scale);
            gpu.Restore(oldSky, background, 0, width);
        }

        public override void Draw(World state)
        {
            if (nextRow < Ground / scale) PaintBands(BandRows);
            if (canopyDirty) CacheBlossoms(state.Tree);
            PrepareFlash(state);
            cloudBlend = CloudBlend(state);
            if (oldSky != null && cloudBlend == 0)
            {
                gpu.ReleaseSnapshot(oldSky);
                oldSky = null;
            }
            PrepareLake(state);
            // Restore only the columns changed by the previous frame. The
            // lake, rain and flying petals are drawn on separate surfaces.
            if (flash == 0 && cloudBlend == 0)
            {
                gpu.Restore(scene, background, dirtyLeft, dirtyRight);
                dirtyLeft = width;
                dirtyRight = 0;
            }
            else
            {
                dirtyLeft = 0;
                dirtyRight = width;
                gpu.Target(scene.Target, Ground / scale);
                gpu.Resource(2, background);
                if (cloudBlend != 0) gpu.Resource(3, oldSky);
                gpu.Draw(screenVS, flashPS, 1, false);
                if (cloudBlend != 0) gpu.Resource(3, null);
                gpu.Resource(2, null);
            }
            gpu.Target(scene.Target, heightPixels);
            if (Options.Stars && painter.Night > .01) Stars(state.Time);
            StormLight(state);
            Flush();
            int reach = state.Tree.CopyMotion(offsets);
            dirtyLeft = Math.Min(dirtyLeft, (canopyLeft - reach) * density / scale - radius - 1);
            dirtyRight = Math.Max(dirtyRight, (canopyRight + reach) * density / scale + radius + 1);
            gpu.Stream(motion, offsets, offsets.Length);
            gpu.Resource(0, canopy, true);
            gpu.Resource(7, motion, true);
            gpu.Resource(5, rows, true);
            gpu.Draw(canopyVS, spritePS, blossomCount, true);
            gpu.Resource(5, null, true);
            gpu.Resource(7, null, true);
            gpu.Resource(0, null, true);
            Branches(state);
            Flush();
            Lake();
            foreground = true;
            Petals(state);
            Flush();
            foreground = false;
        }

        public bool Present() { return gpu.Present(); }
        public int[] ReadBack() { return gpu.ReadBack(); }
        public int[] ReadDisplay(int index) { return gpu.ReadDisplay(index); }
        public void Dispose() { gpu.Dispose(); }
    }
}
