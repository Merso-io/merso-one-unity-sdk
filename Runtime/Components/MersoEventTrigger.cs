using System;
using UnityEngine;
#if MERSO_UGUI
using UnityEngine.EventSystems;
#endif

namespace Merso.One
{
    /// <summary>When a MersoEventTrigger calls Send on its emitter.</summary>
    [Flags]
    public enum MersoTrigger
    {
        None = 0,
        Start = 1 << 0,
        OnEnable = 1 << 1,
        OnDisable = 1 << 2,
        OnDestroy = 1 << 3,
        TriggerEnter = 1 << 4,
        TriggerEnter2D = 1 << 5,
        CollisionEnter = 1 << 6,
        CollisionEnter2D = 1 << 7,
        PointerClick = 1 << 8,
    }

    /// <summary>
    /// Calls MersoEventEmitter.Send when one of the selected triggers happens.
    /// Collisions and trigger volumes can require a tag. cooldownSec and sendOnce limit repeats.
    /// Pointer Click needs an EventSystem and a raycaster (uGUI). Physics callbacks compile only
    /// when that module is installed.
    /// </summary>
    [AddComponentMenu("Merso/Event Trigger")]
    public sealed class MersoEventTrigger : MonoBehaviour
#if MERSO_UGUI
        , IPointerClickHandler
#endif
    {
        [Tooltip("Emitter that Send is called on. Defaults to one on this GameObject.")]
        [SerializeField] MersoEventEmitter emitter;

        [Tooltip("When to send. More than one can be set.")]
        [SerializeField] MersoTrigger triggers;

        [Tooltip("For collisions and trigger volumes. Empty matches any object. Ignored by Start, OnEnable, OnDisable, OnDestroy and Pointer Click.")]
        [SerializeField] string requiredTag = string.Empty;

        [Tooltip("Seconds to wait after a send before another one is allowed. 0 sends every time.")]
        [SerializeField] [Min(0f)] float cooldownSec;

        [Tooltip("After one successful send, ignore every later trigger.")]
        [SerializeField] bool sendOnce;

        // Not serialized. Tests replace it so cooldown does not depend on the editor clock.
        internal Func<float> clock;

        float lastFireTime = float.NegativeInfinity;
        bool sentOnce;
        bool missingEmitterWarned;

        void Reset()
        {
            emitter = GetComponent<MersoEventEmitter>();
        }

        void Awake()
        {
            lastFireTime = float.NegativeInfinity;
        }

        void Start()
        {
            if (Application.isPlaying)
            {
                Fire(MersoTrigger.Start, null);
            }
        }

        void OnEnable()
        {
            if (Application.isPlaying)
            {
                Fire(MersoTrigger.OnEnable, null);
            }
        }

        void OnDisable()
        {
            if (Application.isPlaying)
            {
                Fire(MersoTrigger.OnDisable, null);
            }
        }

        void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Fire(MersoTrigger.OnDestroy, null);
            }
        }

#if MERSO_PHYSICS
        void OnTriggerEnter(Collider other)
        {
            if (!Application.isPlaying || other == null)
            {
                return;
            }

            Fire(MersoTrigger.TriggerEnter, other.gameObject);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!Application.isPlaying || collision == null)
            {
                return;
            }

            Fire(MersoTrigger.CollisionEnter, collision.gameObject);
        }
#endif

#if MERSO_PHYSICS2D
        void OnTriggerEnter2D(Collider2D other)
        {
            if (!Application.isPlaying || other == null)
            {
                return;
            }

            Fire(MersoTrigger.TriggerEnter2D, other.gameObject);
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (!Application.isPlaying || collision == null)
            {
                return;
            }

            Fire(MersoTrigger.CollisionEnter2D, collision.gameObject);
        }
#endif

#if MERSO_UGUI
        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            Fire(MersoTrigger.PointerClick, null);
        }
#endif

        /// <summary>
        /// Sends if this trigger is active, the tag matches (contacts only), sendOnce is still open
        /// and the cooldown has elapsed. Returns whether Send produced an event_id.
        /// A failed send still consumes the cooldown so a missing field does not warn on every contact.
        /// </summary>
        internal bool Fire(MersoTrigger trigger, GameObject other)
        {
            if (trigger == MersoTrigger.None || (triggers & trigger) != trigger)
            {
                return false;
            }

            if (IsContact(trigger) && !string.IsNullOrEmpty(requiredTag))
            {
                if (other == null || !other.CompareTag(requiredTag))
                {
                    return false;
                }
            }

            if (sendOnce && sentOnce)
            {
                return false;
            }

            var now = clock != null ? clock() : Time.unscaledTime;
            if (cooldownSec > 0f && now - lastFireTime < cooldownSec)
            {
                return false;
            }

            if (emitter == null)
            {
                if (!missingEmitterWarned)
                {
                    missingEmitterWarned = true;
                    Debug.LogWarning("Merso: Event Trigger on '" + gameObject.name + "' has no Event Emitter.", this);
                }

                return false;
            }

            missingEmitterWarned = false;
            lastFireTime = now;
            if (sendOnce)
            {
                sentOnce = true;
            }

            return emitter.Send() != null;
        }

        static bool IsContact(MersoTrigger trigger)
        {
            switch (trigger)
            {
                case MersoTrigger.TriggerEnter:
                case MersoTrigger.TriggerEnter2D:
                case MersoTrigger.CollisionEnter:
                case MersoTrigger.CollisionEnter2D:
                    return true;
                default:
                    return false;
            }
        }
    }
}
