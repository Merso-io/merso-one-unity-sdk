using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Merso.One.Samples
{
    /// <summary>
    /// SceneChip dropdown that switches between the four Merso sample scenes.
    /// Same list as the Basic Integration SceneSwitcher; a separate type so the two sample assemblies do not share a name.
    /// Scenes must be in File &gt; Build Settings (the sample README says so).
    /// </summary>
    public sealed class PlaygroundSceneSwitcher : MonoBehaviour
    {
        static readonly string[] SceneNames = { "InspectorDemo", "CodeApiDemo", "EventPlayground", "CustomEventPlayground" };
        static readonly string[] Labels = { "INSPECTOR", "CODE API", "PLAYGROUND", "CUSTOM" };

        [SerializeField] TMP_Dropdown dropdown;

        void Awake()
        {
            if (dropdown == null)
            {
                dropdown = GetComponent<TMP_Dropdown>();
            }

            if (dropdown == null)
            {
                return;
            }

            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(Labels));

            var current = SceneManager.GetActiveScene().name;
            var index = System.Array.IndexOf(SceneNames, current);
            dropdown.SetValueWithoutNotify(index < 0 ? 0 : index);
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(OnChanged);
        }

        void OnDestroy()
        {
            if (dropdown != null)
            {
                dropdown.onValueChanged.RemoveListener(OnChanged);
            }
        }

        void OnChanged(int index)
        {
            if (index < 0 || index >= SceneNames.Length)
            {
                return;
            }

            var target = SceneNames[index];
            if (SceneManager.GetActiveScene().name == target)
            {
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(target))
            {
                Debug.LogWarning(
                    "Merso sample: scene '" + target + "' is not in File > Build Settings. Import the sample that contains it and add its scenes (InspectorDemo, CodeApiDemo, EventPlayground, CustomEventPlayground) to the build.",
                    this);
                var current = SceneManager.GetActiveScene().name;
                var restore = System.Array.IndexOf(SceneNames, current);
                dropdown.SetValueWithoutNotify(restore < 0 ? 0 : restore);
                dropdown.RefreshShownValue();
                return;
            }

            SceneManager.LoadScene(target);
        }
    }
}
