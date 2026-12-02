using UnityEngine;

namespace Merso.One.Samples
{
    /// <summary>
    /// Short press pulse on a button, so a click is visible before the result arrives.
    /// Scales the transform, so it does not fight the Button's color transitions.
    /// </summary>
    public sealed class ButtonPressFeedback : MonoBehaviour
    {
        const float Depth = 0.04f;

        [SerializeField] float duration = 0.18f;

        float elapsed = -1f;

        /// <summary>UnityEvent target. Starts the pulse.</summary>
        public void Play()
        {
            elapsed = 0f;
        }

        void Update()
        {
            if (elapsed < 0f)
            {
                return;
            }

            elapsed += Time.unscaledDeltaTime;
            var t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            transform.localScale = Vector3.one * (1f - Depth * Mathf.Sin(t * Mathf.PI));

            if (t >= 1f)
            {
                transform.localScale = Vector3.one;
                elapsed = -1f;
            }
        }
    }
}
