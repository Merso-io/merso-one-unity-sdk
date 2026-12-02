using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Pending events that survive a restart. Save replaces everything stored with the given list.
    /// Main thread only.
    /// </summary>
    public interface IEventStore
    {
        IReadOnlyList<PendingTrack> Load();

        void Save(IReadOnlyList<PendingTrack> tracks);
    }

    public static class EventStores
    {
        public const string DirectoryName = "merso";

        /// <summary>A file in persistentDataPath, or PlayerPrefs in WebGL until a .jslib with FS.syncfs exists.</summary>
        public static IEventStore CreateDefault()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new PlayerPrefsEventStore();
#else
            return new FileEventStore(Path.Combine(Application.persistentDataPath, DirectoryName));
#endif
        }
    }
}
