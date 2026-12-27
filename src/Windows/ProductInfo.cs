using System.Reflection;

[assembly: AssemblyProduct("Sakura")]
[assembly: AssemblyCompany("devgugga")]
[assembly: AssemblyFileVersion(Sakura.ProductInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(Sakura.ProductInfo.Version)]
#if STUDIO
[assembly: AssemblyTitle("Sakura Studio")]
#elif SETUP
[assembly: AssemblyTitle("Sakura Setup")]
#else
[assembly: AssemblyTitle("Sakura Wallpaper")]
#endif

namespace Sakura
{
    internal static class ProductInfo
    {
        internal const string Version = "0.11.0";
    }
}
