using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Sakura.Rendering
{
    // Small x64 binding for the D3D11 interfaces used by Sakura. All calls and
    // releases happen on the window thread. Each acquired COM reference is owned once.
    internal sealed class D3D11 : IDisposable
    {
        internal const int Bgra = 87, R8UInt = 62, UInt2 = 17;
        internal const int Float = 41, Float4 = 2;
        readonly List<IntPtr> owned = new List<IntPtr>();
        IntPtr device, context, blend;
        Display[] displays;
        int width, height;
        int slices;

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

        delegate int GetAdapter(IntPtr self, out IntPtr adapter);
        delegate int GetParent(IntPtr self, ref Guid iid, out IntPtr parent);
        delegate int CreateSwapChain(IntPtr self, IntPtr device, ref SwapDesc desc, out IntPtr chain);
        delegate int GetBuffer(IntPtr self, int index, ref Guid iid, out IntPtr buffer);
        delegate int Swap(IntPtr self, int sync, int flags);
        delegate int CreateTexture(IntPtr self, ref TextureDesc desc, IntPtr data, out IntPtr texture);
        delegate int CreateView(IntPtr self, IntPtr texture, IntPtr desc, out IntPtr view);
        delegate int CreateState(IntPtr self, int[] desc, out IntPtr state);
        delegate int CreateShader(IntPtr self, IntPtr bytes, UIntPtr size, IntPtr linkage, out IntPtr shader);
        delegate void SetView(IntPtr self, int count, ref Viewport view);
        delegate void Topology(IntPtr self, int primitive);
        delegate void SetTarget(IntPtr self, int count, ref IntPtr target, IntPtr depth);
        delegate void SetBlend(IntPtr self, IntPtr state, IntPtr factor, uint mask);
        delegate void Bind(IntPtr self, int slot, int count, ref IntPtr view);
        delegate void SetShader(IntPtr self, IntPtr shader, IntPtr instances, int count);
        delegate void DrawInstanced(IntPtr self, int vertices, int instances, int start, int offset);
        delegate void Update(IntPtr self, IntPtr texture, int index, IntPtr box, IntPtr data, int pitch, int slice);
        [StructLayout(LayoutKind.Sequential)]
        struct Box
        {
            public int Left, Top, Front, Right, Bottom, Back;
        }

        delegate void CopyRegion(IntPtr self, IntPtr dest, int index, int x, int y, int z, IntPtr src, int subresource, ref Box box);
        delegate void Copy(IntPtr self, IntPtr dest, IntPtr source);

        struct Display
        {
            public IntPtr Chain, Buffer, Target;
            public Swap Present;
            public Box Source;
        }

        SetView setView;
        SetTarget setTarget;
        SetBlend setBlend;
        Bind vsTexture, psTexture;
        SetShader vs, ps;
        DrawInstanced draw;
        Update update;
        CopyRegion copyRegion;
        Map map;
        Unmap unmap;
        IntPtr stagingBand;
        int bandRows;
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

        IntPtr Factory()
        {
            // Reuse the factory belonging to this device, even when the
            // operating system selected a non-default adapter for Sakura.
            var dxgiId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            var factoryId = new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
            IntPtr dxgi, adapter, factory;
            Check(Marshal.QueryInterface(device, ref dxgiId, out dxgi));
            Own(dxgi);
            Check(Method<GetAdapter>(dxgi, 7)(dxgi, out adapter));
            Own(adapter);
            Check(Method<GetParent>(adapter, 6)(adapter, ref factoryId, out factory));
            return Own(factory);
        }

        public void Open(IntPtr[] windows, int w, int h, int[] edges)
        {
            width = w;
            height = h;
            displays = new Display[windows.Length];
            for (int i = 0; i < displays.Length; i++)
                displays[i].Source = new Box {
                    Left = edges == null ? 0 : edges[i], Right = edges == null ? w : edges[i + 1],
                    Bottom = h, Back = 1 };

            // Windowed discard presentation works on the layered Explorer child.
            var desc = new SwapDesc { Width = displays[0].Source.Right, Height = h, Format = Bgra, Divisor = 1,
                Samples = 1, Usage = 0x20, Count = 1, Window = windows[0], Windowed = 1 };
            int level;
            // The wallpaper submits one small command stream on the window
            // thread. Ask the driver to avoid spinning up extra worker threads.
            const int singleThreaded = 1, preventInternalThreading = 8, bgraSupport = 0x20;
            const int flags = bgraSupport | singleThreaded;
            int result = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, flags | preventInternalThreading,
                IntPtr.Zero, 0, 7, ref desc, out displays[0].Chain, out device, out level, out context);
            if (result < 0)
                Check(D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, flags, IntPtr.Zero, 0, 7,
                    ref desc, out displays[0].Chain, out device, out level, out context));
            Own(device);
            Own(displays[0].Chain);
            Own(context);
            if (level < 0xb000)
                throw new NotSupportedException("Direct3D feature level 11.0 required.");
            if (displays.Length > 1)
            {
                var factory = Factory();
                var create = Method<CreateSwapChain>(factory, 10);
                for (int i = 1; i < displays.Length; i++)
                {
                    desc.Width = displays[i].Source.Right - displays[i].Source.Left;
                    desc.Window = windows[i];
                    Check(create(factory, device, ref desc, out displays[i].Chain));
                    Own(displays[i].Chain);
                }
            }
            var iid = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            for (int i = 0; i < displays.Length; i++)
            {
                var chain = displays[i].Chain;
                Check(Method<GetBuffer>(chain, 9)(chain, 0, ref iid, out displays[i].Buffer));
                Own(displays[i].Buffer);
                displays[i].Present = Method<Swap>(chain, 8);
            }
            // Span renders into disjoint back buffers. Duplicate renders once
            // into the first buffer and copies it before the first Present.
            slices = edges == null ? 1 : displays.Length;
            for (int i = 0; i < slices; i++)
                displays[i].Target = View(displays[i].Buffer, true);
            setView = Method<SetView>(context, 44);
            setTarget = Method<SetTarget>(context, 33);
            setBlend = Method<SetBlend>(context, 35);
            vsTexture = Method<Bind>(context, 25);
            psTexture = Method<Bind>(context, 8);
            vs = Method<SetShader>(context, 11);
            ps = Method<SetShader>(context, 9);
            draw = Method<DrawInstanced>(context, 21);
            update = Method<Update>(context, 48);
            copyRegion = Method<CopyRegion>(context, 46);
            map = Method<Map>(context, 14);
            unmap = Method<Unmap>(context, 15);
            copy = Method<Copy>(context, 47);
            Method<Topology>(context, 24)(context, 5); // Triangle strip, four vertices per quad

            // D3D11_BLEND_DESC has two BOOLs followed by eight 32-byte target descriptors.
            // RGB = source + destination * (1 - source alpha). Preserve destination alpha.
            int[] factors = new int[2 + 8 * 8];
            int[] first = { 1, 2, 6, 1, 1, 2, 1, 15 };
            first.CopyTo(factors, 2);
            Check(Method<CreateState>(device, 20)(device, factors, out blend));
            Own(blend);
            // D3D11_SAMPLER_DESC, linear min/mag filtering with clamped
            // coordinates on a single mip level. PSSetSamplers owns slot s0.
            IntPtr sampler;
            int[] filter = { 0x14, 3, 3, 3, 0, 1, 1, 0, 0, 0, 0, 0, 0 };
            Check(Method<CreateState>(device, 23)(device, filter, out sampler));
            Own(sampler);
            Method<Bind>(context, 10)(context, 0, 1, ref sampler);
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
            public int Width, Pitch, Bytes;
        }

        TextureDesc Describe(int w, int h, int format)
        {
            return new TextureDesc { Width = w, Height = h, Format = format, Samples = 1, Mips = 1, Layers = 1 };
        }

        public Image Texture(int w, int h, int format = Bgra, bool target = false, bool dynamic = false)
        {
            TextureDesc desc = Describe(w, h, format);
            desc.Bind = target ? 0x28 : 8;
            if (dynamic)
            {
                desc.Usage = 2;
                desc.Access = 0x10000;
            }
            int pitch = w * (format == Float4 ? 16 : format == UInt2 ? 8 : format == R8UInt ? 1 : 4);
            var image = new Image { Width = w, Pitch = pitch, Bytes = pitch * h };
            Check(Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out image.Texture));
            Own(image.Texture);
            image.Resource = View(image.Texture, false);
            if (target) image.Target = View(image.Texture, true);
            return image;
        }

        public void ReleaseSnapshot(Image image)
        {
            if (owned.Remove(image.Resource)) Marshal.Release(image.Resource);
            if (owned.Remove(image.Texture)) Marshal.Release(image.Texture);
        }

        public void Stream(Image dest, float[] data, int count)
        {
            if (count <= 0 || count > data.Length || count > dest.Bytes / 4)
                throw new ArgumentOutOfRangeException("count");
            Mapped mapped;
            Check(map(context, dest.Texture, 0, 4, 0, out mapped));
            try
            {
                if (mapped.Pitch == dest.Pitch)
                    Marshal.Copy(data, 0, mapped.Data, count);
                else
                {
                    int stride = dest.Pitch / 4;
                    for (int i = 0, row = 0; i < count; i += stride, row++)
                        Marshal.Copy(data, i, IntPtr.Add(mapped.Data, row * mapped.Pitch), Math.Min(stride, count - i));
                }
            }
            finally { unmap(context, dest.Texture, 0); }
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

        // Keep a bounded transfer surface instead of queuing a full frame of
        // UpdateSubresource data on every sky change.
        public void UploadRows(Image dest, int[] data, int first, int count)
        {
            if (dest.Width != width || dest.Pitch != width * 4 || first < 0 || count < 1 ||
                count > data.Length / width || first > dest.Bytes / dest.Pitch - count)
                throw new ArgumentOutOfRangeException("count");
            if (stagingBand == IntPtr.Zero)
            {
                bandRows = data.Length / width;
                var desc = Describe(width, bandRows, Bgra);
                desc.Usage = 3;
                desc.Access = 0x10000;
                Check(Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out stagingBand));
                Own(stagingBand);
            }
            if (count > bandRows) throw new ArgumentOutOfRangeException("count");
            Mapped mapped;
            Check(map(context, stagingBand, 0, 2, 0, out mapped));
            try
            {
                if (mapped.Pitch == dest.Pitch)
                    Marshal.Copy(data, 0, mapped.Data, width * count);
                else
                    for (int y = 0; y < count; y++)
                        Marshal.Copy(data, y * width, IntPtr.Add(mapped.Data, y * mapped.Pitch), width);
            }
            finally { unmap(context, stagingBand, 0); }
            var box = new Box { Right = width, Bottom = count, Back = 1 };
            copyRegion(context, dest.Texture, 0, 0, first, 0, stagingBand, 0, ref box);
        }

        public void Restore(Image dest, Image source, int left, int right)
        {
            left = Math.Max(0, left);
            right = Math.Min(width, right);
            if (left >= right) return;
            if (left == 0 && right == width)
                copy(context, dest.Texture, source.Texture);
            else
            {
                var box = new Box { Left = left, Right = right, Bottom = dest.Bytes / dest.Pitch, Back = 1 };
                copyRegion(context, dest.Texture, 0, left, 0, 0, source.Texture, 0, ref box);
            }
        }

        public void Target(IntPtr output, int rows, int first = 0, int left = 0)
        {
            var viewport = new Viewport { X = -left, Y = first, Width = width, Height = rows, MaxDepth = 1 };
            setView(context, 1, ref viewport);
            setTarget(context, 1, ref output, IntPtr.Zero);
        }

        public void Resource(int slot, Image image, bool vertex = false)
        {
            IntPtr handle = image == null ? IntPtr.Zero : image.Resource;
            (vertex ? vsTexture : psTexture)(context, slot, 1, ref handle);
        }

        void BindShaders(IntPtr vertex, IntPtr pixel, bool sprites)
        {
            setBlend(context, sprites ? blend : IntPtr.Zero, IntPtr.Zero, uint.MaxValue);
            vs(context, vertex, IntPtr.Zero, 0);
            ps(context, pixel, IntPtr.Zero, 0);
        }

        public void Draw(IntPtr vertex, IntPtr pixel, int count, bool sprites)
        {
            BindShaders(vertex, pixel, sprites);
            draw(context, sprites ? 4 : 3, count, 0, 0);
        }

        int currentSlice;
        public void FirstOutput()
        {
            currentSlice = 0;
            Target(displays[0].Target, height);
        }

        // The viewport keeps the original panorama size. The back buffer
        // clips the draw to this display, including strokes across the seam.
        public void DrawOutputs(IntPtr vertex, IntPtr pixel, int count, bool sprites)
        {
            // Start each batch on the output still bound by the last one.
            // Traversal order changes, draw order within each slice does not.
            BindShaders(vertex, pixel, sprites);
            int step = currentSlice == 0 ? 1 : -1;
            for (int i = 0; i < slices; i++)
            {
                if (i != 0)
                {
                    currentSlice += step;
                    Target(displays[currentSlice].Target, height, 0, displays[currentSlice].Source.Left);
                }
                draw(context, sprites ? 4 : 3, count, 0, 0);
            }
        }

        void Duplicate(int index)
        {
            if (index > 0 && slices == 1)
                copy(context, displays[index].Buffer, displays[0].Buffer);
        }

        public bool Present()
        {
            for (int i = 1; i < displays.Length; i++) Duplicate(i);
            bool visible = false;
            for (int i = 0; i < displays.Length; i++)
            {
                int result = displays[i].Present(displays[i].Chain, 0, 0);
                Check(result);
                // An occluded secondary window must not block the visible desktop.
                if (result == 0) visible = true;
            }
            return visible;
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
            if (slices == 1) return ReadDisplay(0);
            var result = new int[width * height];
            for (int i = 0; i < slices; i++)
            {
                var data = ReadDisplay(i);
                int start = displays[i].Source.Left, columns = displays[i].Source.Right - start;
                for (int y = 0; y < height; y++)
                    Array.Copy(data, y * columns, result, y * width + start, columns);
            }
            return result;
        }

        public int[] ReadDisplay(int index)
        {
            if ((uint)index >= displays.Length) throw new ArgumentOutOfRangeException("index");
            Duplicate(index);
            var display = displays[index];
            return ReadSurface(display.Buffer, display.Source.Right - display.Source.Left);
        }

        int[] ReadSurface(IntPtr source, int columns)
        {
            TextureDesc desc = Describe(columns, height, Bgra);
            desc.Usage = 3;
            desc.Access = 0x20000;
            IntPtr staging;
            Check(Method<CreateTexture>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            try
            {
                copy(context, staging, source);
                Mapped mapped;
                Check(map(context, staging, 0, 1, 0, out mapped));
                try
                {
                    var pixels = new int[columns * height];
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(IntPtr.Add(mapped.Data, y * mapped.Pitch), pixels, y * columns, columns);
                    return pixels;
                }
                finally { unmap(context, staging, 0); }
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
