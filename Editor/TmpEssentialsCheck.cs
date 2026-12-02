using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Editor
{
    /// <summary>
    /// The sample scenes render text with the Inter SDF font, which uses the TextMeshPro Mobile Distance
    /// Field shader. That shader lives in the TMP Essential Resources. Without them the text renders
    /// pink or not at all, and Unity logs "Material doesn't have _Stencil property".
    /// The prompt only appears when the samples are imported and the resources are missing.
    /// </summary>
    [InitializeOnLoad]
    static class TmpEssentialsCheck
    {
        const string SamplesFolder = "Assets/Samples/Merso One";
        const string ShaderName = "TextMeshPro/Mobile/Distance Field";
        const string PromptedKey = "Merso.One.TmpEssentialsPrompted";
        const string MenuPath = "Tools/Merso/Check TMP Essentials";

        static TmpEssentialsCheck()
        {
            if (Application.isBatchMode || SessionState.GetBool(PromptedKey, false))
            {
                return;
            }

            EditorApplication.delayCall += PromptIfNeeded;
        }

        [MenuItem(MenuPath)]
        static void CheckNow()
        {
            if (IsMissing())
            {
                Prompt();
                return;
            }

            EditorUtility.DisplayDialog(
                "Merso One",
                "TMP Essential Resources are already imported.",
                "OK");
        }

        static void PromptIfNeeded()
        {
            if (!Directory.Exists(SamplesFolder) || !IsMissing())
            {
                return;
            }

            Prompt();
        }

        static bool IsMissing()
        {
            return TMP_Settings.instance == null || Shader.Find(ShaderName) == null;
        }

        static void Prompt()
        {
            SessionState.SetBool(PromptedKey, true);

            var importNow = EditorUtility.DisplayDialog(
                "Merso One: TMP Essential Resources missing",
                "The Merso One samples use TextMeshPro with the Inter font. " +
                "The TMP Essential Resources are not in this project, so the text will render pink " +
                "or not at all, and Unity logs \"Material doesn't have _Stencil property\".\n\n" +
                "Import them now? You can also use Window > TextMeshPro > Import TMP Essential Resources.",
                "Import now",
                "Later");

            if (importNow)
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                return;
            }

            Debug.LogWarning(
                "[Merso One] TMP Essential Resources are missing. Import them with " +
                "Window > TextMeshPro > Import TMP Essential Resources, or run " + MenuPath + ".");
        }
    }
}
