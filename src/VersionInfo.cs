using System.Reflection;
using System.Runtime.CompilerServices;

[assembly: AssemblyTitle("蓝鲸键盘桌宠")]
[assembly: AssemblyProduct("蓝鲸键盘桌宠")]
[assembly: AssemblyVersion(BlueWhale.KeyboardPet.VersionInfo.FileVersion)]
[assembly: AssemblyFileVersion(BlueWhale.KeyboardPet.VersionInfo.FileVersion)]
[assembly: AssemblyInformationalVersion(BlueWhale.KeyboardPet.VersionInfo.Version)]
[assembly: InternalsVisibleTo("ModelTests")]

namespace BlueWhale.KeyboardPet
{
    internal static class VersionInfo
    {
        public const string Version = "1.9";
        public const string FileVersion = Version + ".0.0";
        public const string Display = "V" + Version;
    }
}
