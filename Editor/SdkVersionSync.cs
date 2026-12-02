using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Merso.One.Editor
{
    /// <summary>
    /// Keeps SdkVersion.Current equal to package.json. It only writes if the package is embedded:
    /// in PackageCache the file is read-only and already has the release version.
    /// </summary>
    [InitializeOnLoad]
    static class SdkVersionSync
    {
        const string RelativePath = "Runtime/Core/SdkVersion.cs";

        static SdkVersionSync()
        {
            EditorApplication.delayCall += Sync;
        }

        static void Sync()
        {
            var info = PackageInfo.FindForAssembly(typeof(MersoTelemetry).Assembly);
            if (info == null || info.source != PackageSource.Embedded || string.IsNullOrEmpty(info.version))
            {
                return;
            }

            var path = Path.Combine(info.resolvedPath, RelativePath);
            var next = Source(info.version);
            if (File.Exists(path) && Normalize(File.ReadAllText(path)) == Normalize(next))
            {
                return;
            }

            File.WriteAllText(path, next);
            AssetDatabase.ImportAsset("Packages/com.merso.one/" + RelativePath);
        }

        static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        static string Source(string version)
        {
            return "namespace Merso.One\n" +
                   "{\n" +
                   "    /// <summary>\n" +
                   "    /// Version from package.json. SdkVersionSync rewrites it in the Editor when the package\n" +
                   "    /// is embedded in the project. Do not edit by hand.\n" +
                   "    /// </summary>\n" +
                   "    public static class SdkVersion\n" +
                   "    {\n" +
                   "        public const string Current = \"" + version + "\";\n" +
                   "    }\n" +
                   "}\n";
        }
    }
}
