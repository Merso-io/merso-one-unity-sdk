using System.Collections.Generic;

namespace Merso.One
{
    /// <summary>Keeps the last saved list in memory. Used by tests, so they never touch persistentDataPath.</summary>
    public sealed class MemoryEventStore : IEventStore
    {
        readonly List<PendingTrack> saved = new List<PendingTrack>();

        public IReadOnlyList<PendingTrack> Saved => saved;

        public int SaveCount { get; private set; }

        public IReadOnlyList<PendingTrack> Load()
        {
            return new List<PendingTrack>(saved);
        }

        public void Save(IReadOnlyList<PendingTrack> tracks)
        {
            SaveCount++;
            saved.Clear();
            saved.AddRange(tracks);
        }
    }
}
