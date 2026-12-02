using System;
using UnityEngine.Events;

namespace Merso.One
{
    /// <summary>
    /// Serializable UnityEvent carrying an EventResult, so an emitter's onResult can be wired from
    /// the inspector. UnityEvent&lt;T&gt; needs a concrete subclass to serialize.
    /// </summary>
    [Serializable]
    public sealed class EventResultEvent : UnityEvent<EventResult>
    {
    }
}
