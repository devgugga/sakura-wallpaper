using System;
using System.IO;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using Sakura.Domain;

// Bake both quality modes into the rendering assembly. The desktop process
// only loads the bytecode it needs and never loads the shader compiler.
internal static class CompileShaders
{
    [DllImport("d3dcompiler_47.dll", ExactSpelling = true)]
    static extern int D3DCompile(byte[] data, UIntPtr size, string name, IntPtr defines,
        IntPtr include, string entry, string profile, int flags, int flags2, out IntPtr code, out IntPtr messages);

    delegate IntPtr BlobData(IntPtr self);
    delegate UIntPtr BlobSize(IntPtr self);

    static T Method<T>(IntPtr obj, int slot) where T : class
    {
        IntPtr address = Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
    }

    static byte[] Compile(byte[] source, string entry)
    {
        IntPtr code, messages;
        string profile = entry.EndsWith("VS", StringComparison.Ordinal) ? "vs_5_0" : "ps_5_0";
        int hr = D3DCompile(source, (UIntPtr)source.Length, "Scene.hlsl", IntPtr.Zero, IntPtr.Zero,
            entry, profile, 0, 0, out code, out messages);
        try
        {
            if (messages != IntPtr.Zero)
                Console.Error.WriteLine(Marshal.PtrToStringAnsi(Method<BlobData>(messages, 3)(messages)));
            Marshal.ThrowExceptionForHR(hr);
            var bytes = new byte[(int)Method<BlobSize>(code, 4)(code)];
            Marshal.Copy(Method<BlobData>(code, 3)(code), bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            if (code != IntPtr.Zero) Marshal.Release(code);
            if (messages != IntPtr.Zero) Marshal.Release(messages);
        }
    }

    static int Main(string[] args)
    {
        try
        {
            string program = File.ReadAllText(args[0]);
            using (var shaders = new ResourceWriter(args[1]))
            {
                foreach (int scale in new[] { 1, 2 })
                foreach (int density in new[] { 1, 2 })
                {
                    string constants = "#define DENSITY " + density + "\n#define SCALE " + scale + "\n#define SHORE " + World.Shore +
                        "\n#define GROUND " + World.Ground + "\n";
                    byte[] source = Encoding.UTF8.GetBytes(constants + program);
                    foreach (var entry in new[] { "AirPS", "SpriteVS", "CanopyVS", "SpritePS", "ScreenVS", "BackgroundPS", "FlashPS", "ReflectionPS", "ShorePS", "LakePS" })
                        shaders.AddResource(entry + scale + (density == 2 ? "Wide" : ""), Compile(source, entry));
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
