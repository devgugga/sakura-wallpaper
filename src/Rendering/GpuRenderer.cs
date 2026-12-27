using System;
using System.Resources;
using Sakura.Domain;

namespace Sakura.Rendering
{
    public sealed class GpuRenderer : SceneRenderer, IDisposable
    {
        readonly D3D11 gpu = new D3D11();
        readonly D3D11.Image background, scene, strip, waves, rows, atlas, sprites;
        readonly IntPtr spriteVS, spritePS, screenVS, shorePS, lakePS;
        readonly float[] scanlines = new float[(World.Height - Shore) * 8];
        readonly float[] instances;
        int count;

        public GpuRenderer(Landscape landscape, int seed, IntPtr window) : base(landscape, seed)
        {
            try
            {
                gpu.Open(window, width, heightPixels);
                var shaders = new ResourceManager("Scene", typeof(GpuRenderer).Assembly);
                try
                {
                    spriteVS = gpu.Shader((byte[])shaders.GetObject("SpriteVS" + scale), true);
                    spritePS = gpu.Shader((byte[])shaders.GetObject("SpritePS" + scale), false);
                    screenVS = gpu.Shader((byte[])shaders.GetObject("ScreenVS" + scale), true);
                    shorePS = gpu.Shader((byte[])shaders.GetObject("ShorePS" + scale), false);
                    lakePS = gpu.Shader((byte[])shaders.GetObject("LakePS" + scale), false);
                }
                finally { shaders.ReleaseAllResources(); }
                background = gpu.Texture(width, Ground / scale);
                scene = gpu.Texture(width, Ground / scale, D3D11.Bgra, true);
                strip = gpu.Texture(width, Ground / scale - Shore / scale, D3D11.Bgra, true);
                waves = gpu.Texture(stride, Surface.Rows, D3D11.Float);
                rows = gpu.Texture(2, World.Height - Shore, D3D11.Float4);
                atlas = gpu.Texture(64 * 25, 32 * 25, D3D11.R8UInt);
                UploadGlyphs();

                // One batch holds either stars + canopy or petals + fireflies.
                int lines = (Math.Max(flowers.Length + 247 + 105, 220 * 2 + 92) + 127) / 128;
                sprites = gpu.Texture(256, lines, D3D11.Float4);
                instances = new float[lines * 128 * 8];
            }
            catch
            {
                gpu.Dispose();
                throw;
            }
        }

        void UploadGlyphs()
        {
            var data = new byte[64 * 25 * 32 * 25];
            var seen = new bool[64 * 32];
            foreach (var stamp in flowers)
            {
                int slot = stamp.Slot;
                if (seen[slot]) continue;
                seen[slot] = true;
                int origin = (slot / 64 * 25 + 12) * 1600 + slot % 64 * 25 + 12;
                foreach (var p in stamp.Dots)
                {
                    int y = (int)Math.Round(p.Offset / (double)width);
                    // Zero denotes blank space. Nonzero coverage starts above 1/256.
                    data[origin + y * 1600 + p.Offset - y * width] = checked((byte)(p.Alpha - 1));
                }
            }
            gpu.Upload(atlas, data);
        }

        // Each instance occupies two float4 texels. A negative slot denotes a
        // procedural sprite with that radius. The second texel holds petal shape.
        int Sprite(int x, int y, float color, int slot)
        {
            int i = count++ * 8;
            instances[i] = x;
            instances[i + 1] = y;
            instances[i + 2] = color;
            instances[i + 3] = slot;
            instances[i + 6] = 0;
            return i + 4;
        }

        internal override void DrawSpark(int x, int y, int c, int radius)
        {
            Sprite(x, y, c, -radius);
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
            gpu.Upload(sprites, instances);
            gpu.Resource(0, sprites, true);
            gpu.Resource(1, atlas);
            gpu.Draw(spriteVS, spritePS, count, true);
            gpu.Resource(0, null, true);
            count = 0;
        }

        void Lake(World state)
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

            gpu.Upload(waves, state.Lake.Heights);
            gpu.Upload(rows, scanlines);
            gpu.Target(strip.Target, Ground / scale - Shore / scale);
            gpu.Resource(2, scene);
            gpu.Resource(3, background);
            gpu.Resource(4, waves);
            gpu.Resource(5, rows);
            gpu.Draw(screenVS, shorePS, 1, false);
            gpu.Target(gpu.Output, heightPixels);
            gpu.Resource(6, strip);
            gpu.Draw(screenVS, lakePS, 1, false);
            gpu.Resource(6, null);
            gpu.Resource(2, null);
            gpu.Resource(3, null);
        }

        public override void Draw(World state)
        {
            if (skyChanged)
            {
                gpu.Upload(background, sky);
                skyChanged = false;
            }
            gpu.CopyImage(scene, background);
            gpu.Target(scene.Target, heightPixels);
            if (painter.Night > .01) Stars(state.Time);
            for (int n = 0; n < flowers.Length; n++)
            {
                double x, y;
                state.Tree.Position(n, out x, out y);
                Sprite((int)(x / scale + .5), (int)(y / scale + .5), flowers[n].Ink, flowers[n].Slot);
            }
            Flush();
            Lake(state);
            Petals(state.Petals, state.Time);
            Flush();
        }

        public void Present() { gpu.Present(); }
        public int[] ReadBack() { return gpu.ReadBack(); }
        public void Dispose() { gpu.Dispose(); }
    }
}
