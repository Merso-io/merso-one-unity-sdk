using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class FileEventStoreTests
    {
        static readonly DateTime Created = new DateTime(2026, 11, 24, 10, 11, 12, 345, DateTimeKind.Utc);

        string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "merso-store-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void RoundTrip_KeepsEveryField()
        {
            var payload = new Dictionary<string, object>
            {
                ["boss_id"] = "dragon_02",
                ["attempt_no"] = 3,
                ["ratio"] = 0.5,
                ["won"] = true,
                ["started_at"] = "2026-11-24T10:00:00Z",
            };
            var track = new PendingTrack("id-1", TelemetryEventType.Behavioral, "BossEncounterStarted", payload, Created, "player-1", "session-1");

            new FileEventStore(directory).Save(new[] { track });
            var loaded = new FileEventStore(directory).Load();

            Assert.AreEqual(1, loaded.Count);
            var copy = loaded[0];
            Assert.AreEqual("id-1", copy.EventId);
            Assert.AreEqual(TelemetryEventType.Behavioral, copy.Type);
            Assert.AreEqual("BossEncounterStarted", copy.EventName);
            Assert.AreEqual(Created, copy.CreatedUtc);
            Assert.AreEqual(DateTimeKind.Utc, copy.CreatedUtc.Kind);
            Assert.AreEqual("player-1", copy.PlayerId);
            Assert.AreEqual("session-1", copy.SessionId);
            Assert.AreEqual("dragon_02", copy.Payload["boss_id"]);
            Assert.AreEqual(3L, Convert.ToInt64(copy.Payload["attempt_no"]));
            Assert.AreEqual(0.5, Convert.ToDouble(copy.Payload["ratio"]));
            Assert.AreEqual(true, copy.Payload["won"]);
            Assert.AreEqual("2026-11-24T10:00:00Z", copy.Payload["started_at"]);
        }

        [Test]
        public void MissingFile_LoadsNothing()
        {
            Assert.AreEqual(0, new FileEventStore(directory).Load().Count);
        }

        [Test]
        public void CorruptLine_IsSkippedWithoutLosingTheRest()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, FileEventStore.FileName),
                PendingTrackJson.ToLine(Track("a")) + "\n{not json\n" + PendingTrackJson.ToLine(Track("b")) + "\n");
            LogAssert.Expect(LogType.Warning, new Regex("1 unreadable lines"));

            var loaded = new FileEventStore(directory).Load();

            Assert.AreEqual(2, loaded.Count);
            Assert.AreEqual("a", loaded[0].EventId);
            Assert.AreEqual("b", loaded[1].EventId);
        }

        [Test]
        public void SizeLimit_DropsTheOldestEvents()
        {
            var lineBytes = PendingTrackJson.ToLine(Track("a")).Length + 1;
            var store = new FileEventStore(directory, lineBytes * 2);
            LogAssert.Expect(LogType.Warning, new Regex("Discarding 1 oldest events from disk"));

            store.Save(new[] { Track("a"), Track("b"), Track("c") });
            var loaded = store.Load();

            Assert.AreEqual(2, loaded.Count);
            Assert.AreEqual("b", loaded[0].EventId);
            Assert.AreEqual("c", loaded[1].EventId);
        }

        [Test]
        public void SavingAnEmptyList_DeletesTheFile()
        {
            var store = new FileEventStore(directory);
            store.Save(new[] { Track("a") });
            Assert.IsTrue(File.Exists(store.FilePath));

            store.Save(Array.Empty<PendingTrack>());

            Assert.IsFalse(File.Exists(store.FilePath));
        }

        [Test]
        public void OnlyTheTemporaryFile_IsStillLoaded()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, FileEventStore.FileName + ".tmp"),
                PendingTrackJson.ToLine(Track("a")) + "\n");

            var loaded = new FileEventStore(directory).Load();

            Assert.AreEqual(1, loaded.Count);
            Assert.AreEqual("a", loaded[0].EventId);
        }

        static PendingTrack Track(string id)
        {
            return new PendingTrack(id, TelemetryEventType.Session, "SessionStarted", null, Created, "player", "session");
        }
    }
}
