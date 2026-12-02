using System;
using NUnit.Framework;
using UnityEngine;

namespace Merso.One.Tests
{
    public class PlayerPrefsEventStoreTests
    {
        const string Key = "merso.pending.tests";

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(Key);
        }

        [Test]
        public void RoundTrip_KeepsTheEvents()
        {
            var created = new DateTime(2026, 11, 24, 10, 11, 12, 345, DateTimeKind.Utc);
            var store = new PlayerPrefsEventStore(Key);

            store.Save(new[]
            {
                new PendingTrack("a", TelemetryEventType.Session, "SessionStarted", null, created, "player", "session"),
                new PendingTrack("b", TelemetryEventType.Progression, "LevelCompleted", null, created, "player", "session"),
            });
            var loaded = new PlayerPrefsEventStore(Key).Load();

            Assert.AreEqual(2, loaded.Count);
            Assert.AreEqual("a", loaded[0].EventId);
            Assert.AreEqual(TelemetryEventType.Progression, loaded[1].Type);
            Assert.AreEqual(created, loaded[1].CreatedUtc);
            Assert.AreEqual("session", loaded[1].SessionId);
        }

        [Test]
        public void SavingAnEmptyList_DeletesTheKey()
        {
            var store = new PlayerPrefsEventStore(Key);
            store.Save(new[] { new PendingTrack("a", TelemetryEventType.Session, "SessionStarted", null, DateTime.UtcNow) });
            Assert.IsTrue(PlayerPrefs.HasKey(Key));

            store.Save(Array.Empty<PendingTrack>());

            Assert.IsFalse(PlayerPrefs.HasKey(Key));
        }
    }
}
