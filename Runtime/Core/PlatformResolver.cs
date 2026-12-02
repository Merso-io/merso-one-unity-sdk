using UnityEngine;

namespace Merso.One
{
    /// <summary>Maps Application.platform to the server's PLATFORM_VALUES value.</summary>
    public static class PlatformResolver
    {
        public static string Current => Resolve(Application.platform);

        public static string Resolve(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.LinuxEditor:
                    return "PC";
                case RuntimePlatform.IPhonePlayer:
                    return "IOS";
                case RuntimePlatform.Android:
                    return "ANDROID";
                case RuntimePlatform.WebGLPlayer:
                    return "WEB";
                case RuntimePlatform.PS5:
                    return "PS5";
                case RuntimePlatform.GameCoreXboxSeries:
                case RuntimePlatform.GameCoreXboxOne:
                case RuntimePlatform.XboxOne:
                    return "XBOX";
                default:
                    return null;
            }
        }
    }
}
