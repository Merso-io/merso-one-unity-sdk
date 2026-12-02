using System.Collections.Generic;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Pending events in PlayerPrefs, for WebGL. Same format as FileEventStore.
    /// The cap is lower because WebGL PlayerPrefs only hold about 1 MB in total.
    /// </summary>
    public sealed class PlayerPrefsEventStore : IEventStore
    {
        public const string DefaultKey = "merso.pending";
        public const int DefaultMaxBytes = 512 * 1024;

        readonly string key;
        readonly int maxBytes;

        public PlayerPrefsEventStore(string key = DefaultKey, int maxBytes = DefaultMaxBytes)
        {
            this.key = key;
            this.maxBytes = maxBytes;
        }

        public IReadOnlyList<PendingTrack> Load()
        {
            var tracks = PendingTrackJson.ReadLines(PlayerPrefs.GetString(key, ""), out var skipped);
            if (skipped > 0)
            {
                MersoTelemetry.Log(
                    MersoLogLevel.Warning,
                    "Merso: discarding " + skipped + " unreadable events from PlayerPrefs.");
            }

            return tracks;
        }

        public void Save(IReadOnlyList<PendingTrack> tracks)
        {
            if (tracks.Count == 0)
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                return;
            }

            var text = PendingTrackJson.WriteLines(tracks, maxBytes, out var dropped);
            if (dropped > 0)
            {
                MersoTelemetry.Log(
                    MersoLogLevel.Warning,
                    "Merso: the saved queue is over " + maxBytes / 1024 + " KB. Discarding " + dropped + " oldest events.");
            }

            PlayerPrefs.SetString(key, text);
            PlayerPrefs.Save();
        }
    }
}
