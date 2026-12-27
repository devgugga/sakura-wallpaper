using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Sakura.Rendering
{
    // Small x64 binding for the D3D11 interfaces used by Sakura. All calls and
    // releases happen on the window thread. Each acquired COM reference is owned once.
    internal sealed class D3D11 : IDisposable
    {
        internal const int Bgra = 87, R8UInt = 62;
        internal const int Float = 41, Float4 = 2;
        readonly List<IntPtr> owned = new List<IntPtr>();
        IntPtr chain, device, context, back, blend;
        int width, height;
        public IntPtr Output { get; private set; }

        [StructLayout(LayoutKind.Sequential)]
        struct SwapDesc
        {
            public int Width, Height, Hz, Divisor, Format, Scanline, Scaling;
            public int Samples, Quality, Usage, Count;
            public IntPtr Window;
            public int Windowed, Effect, Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TextureDesc
        {
            public int Width, Height, Mips, Layers, Format, Samples, Quality, Usage, Bind, Access, Misc;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Viewport
        {
            public float X, Y, Width, Height, MinDepth, MaxDepth;
        }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driver, IntPtr software,
            int flags, IntPtr levels, int levelCount, int sdk, ref SwapDesc desc, out IntPtr chain,
            out IntPtr device, out int level, out IntPtr context);

        delegate int GetBuffer(IntPtr self, int index, ref Guid iid, out IntPtr buffer);
        delegate int Swap(IntPtr self, int sync, int flags);
        delegate int CreateTexture(IntPtr self, ref TextureDesc desc, IntPtr data, out IntPtr texture);
        delegate int CreateView(IntPtr self, IntPtr texture, IntPtr desc, out IntPtr view);
        delegate int CreateBlend(IntPtr self, int[] desc, out IntPtr state);
        delegate int CreateShader(IntPtr self, IntPtr bytes, UIntPtr size, IntPtr linkage, out IntPtr shader);
        delegate void SetView(IntPtr self, int count, ref Viewport view);
        delegate void Topology(IntPtr self, int primitive);
        delegate void SetTarget(IntPtr self, int count, ref IntPtr target, IntPtr depth);
        delegate void SetBlend(IntPtr self, IntPtr state, IntPtr factor, uint mask);
        delegate void Bind(IntPtr self, int slot, int count, ref IntPtr view);
        delegate void SetShader(IntPtr self, IntPtr shader, IntPtr instances, int count);
        delegate void DrawInstanced(IntPtr self, int vertices, int instances, int start, int offset);
        delegate void Update(IntPtr self, IntPtr texture, int index, IntPtr box, IntPtr data, int pitch, int slice);
        delegate void Copy(IntPtr self, IntPtr dest, IntPtr source);

        Swap swap;
        SetView setView;
        SetTarget setTarget;
        SetBlend setBlend;
        Bind vsTexture, psTexture;
        SetShader vs, ps;
        DrawInstanced draw;
        Update update;
        Copy copy;

        // Slots from IDXGISwapChain, ID3D11Device and ID3D11DeviceContext.
        static T Method<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr address = Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        static void Check(int result)
        {
            if (result < 0)
                Marshal.ThrowExceptionForHR(result, new IntPtr(-1));
        }

        IntPtr Own(IntPtr resource)
        {
            owned.Add(resource);
            return resource;
        }

        public void Open(IntPtr window, int w, int h)
        {
            width = w;
            height = h;
            // Windowed discard presentation works on the layered Explorer child.
            var desc = new SwapDesc { Width = w, Height = h, Format = Bgra, Divisor = 1,
                Samples = 1, Usage = 0x20, Count = 1, Window = window, Windowed = 1 };
            int level;
            Check(D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7,
                ref desc, out chain, out device, out level, out context));
            Own(device);
            Own(chain);
            Own(context);
            if (level < 0xb000)
                throw new NotSupportedException("Direct3D feature level 11.0 required.");
            var iid = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            Check(Method<GetBuffer>(chain, 9)(chain, 0, ref iid, out back));
            Own(back);
            Output = View(back, true);
            swap = Method<Swap>(chain, 8);
            setView = Method<SetView>(context, 44);
            setTarget = Method<SetTarget>(context, 33);
            setBlend = Method<SetBlend>(context, 35);
            vsTexture = Method<Bind>(context, 25);
            psTexture = Method<Bind>(context, 8);
            vs = Method<SetShader>(context, 11);
            ps = Method<SetShader>(context, 9);
            draw = Method<DrawInstanced>(context, 21);
            update = Method<Update>(context, 48);
            copy = Method<Copy>(context, 47);
            Method<Topology>(context, 24)(context, 4); // Triangle list

            // D3D11_BLEND_DESC has two BOOLs followed by eight 32-byte target descriptors.
            // RGB = source + destination * (1 - source alpha). Preserve destination alpha.
            int[] factors = new int[2 + 8 * 8];
            int[] first = { 1, 2, 6, 1, 1, 2, 1, 15 };
            first.CopyTo(factors, 2);
            Check(Method<CreateBlend>(device, 20)(device, factors, out blend));
            Own(blend);
        }

        public IntPtr Shader(byte[] code, bool vertex)
        {
            GCHandle pin = GCHandle.Alloc(code, GCHandleType.Pinned);
            try
            {
                IntPtr shader;
                Check(Method<CreateShader>(device, vertex ? 12 : 15)(device,
                    pin.AddrOfPinnedObject(), (UIntPtr)code.Length, IntPtr.Zero, out shader));
                return Own(shader);
            }
            finally { pin.Free(); }
        }

        IntPtr View(IntPtr image, bool target)
        {
            IntPtr view;
            Check(Method<CreateView>(device, target ? 9 : 7)(device, image, IntPtr.Zero, out view));
            return Own(view);
        }

        internal sealed class Image
        {
            public IntPtr Texture, Resource, Target;
            public int Pitch, Bytes;
        }

        TextureDesc Describe(int w, int h, int format)
        {
            return new TextureDesc { Width = w, Height = h, Format = format, Samples = 1, Mips = 1, Layers = 1 };
        }

        public Image Texture(int w, int h, int format = Bgra, bool target = false)
        {
            TextureDesc desc = Describe(w, h, format);
            desc.Bind = target ? 0x28 : 8;
            int pitch = w * (format == Float4 ? 16 : format == R8UInt ? 1 : 4);
            var image = new Image { Pitch = pitch, Bytes = pitch * h };
            Check(Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out image.Texture));
            Own(image.Texture);
            image.Resource = View(image.Texture, false);
            if (target) image.Target = View(image.Texture, true);
            return image;
        }

        public void Upload(Image dest, Array data)
        {
            if (Buffer.ByteLength(data) != dest.Bytes) throw new ArgumentException("Unexpected texture size.");
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                update(context, dest.Texture, 0, IntPtr.Zero, pin.AddrOfPinnedObject(), dest.Pitch, 0);
            }
            finally { pin.Free(); }
        }

        public void CopyImage(Image dest, Image source)
        {
            copy(context, dest.Texture, source.Texture);
        }

        public void Target(IntPtr output, int rows)
        {
            var viewport = new Viewport { Width = width, Height = rows, MaxDepth = 1 };
            setView(context, 1, ref viewport);
            setTarget(context, 1, ref output, IntPtr.Zero);
        }

        public void Resource(int slot, Image image, bool vertex = false)
        {
            IntPtr handle = image == null ? IntPtr.Zero : image.Resource;
            (vertex ? vsTexture : psTexture)(context, slot, 1, ref handle);
        }

        public void Draw(IntPtr vertex, IntPtr pixel, int count, bool sprites)
        {
            setBlend(context, sprites ? blend : IntPtr.Zero, IntPtr.Zero, uint.MaxValue);
            vs(context, vertex, IntPtr.Zero, 0);
            ps(context, pixel, IntPtr.Zero, 0);
            draw(context, sprites ? 6 : 3, count, 0, 0);
        }

        public void Present()
        {
            Check(swap(chain, 0, 0));
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Mapped
        {
            public IntPtr Data;
            public int Pitch, Slice;
        }

        delegate int Map(IntPtr self, IntPtr image, int index, int mode, int flags, out Mapped mapped);
        delegate void Unmap(IntPtr self, IntPtr image, int index);

        // Explicit validation only. Live frames never make a round trip to system RAM.
        public int[] ReadBack()
        {
            TextureDesc desc = Describe(width, height, Bgra);
            desc.Usage = 3;
            desc.Access = 0x20000;
            IntPtr staging;
            Check(Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            try
            {
                copy(context, staging, back);
                Mapped mapped;
                Check(Method<Map>(context, 14)(context, staging, 0, 1, 0, out mapped));
                try
                {
                    var pixels = new int[width * height];
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(mapped.Data, y * mapped.Pitch), pixels, y * width, width);
                    return pixels;
                }
                finally { Method<Unmap>(context, 15)(context, staging, 0); }
            }
            finally { Marshal.Release(staging); }
        }

        public void Dispose()
        {
            for (int i = owned.Count - 1; i >= 0; i--)
                Marshal.Release(owned[i]);
            owned.Clear();
        }
    }
}
