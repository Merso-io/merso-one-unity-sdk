using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;

namespace Merso.One.Tests
{
    public class EnvelopeTests
    {
        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
        }

        [Test]
        public void SdkVersion_MatchesPackageJson()
        {
            var info = PackageInfo.FindForAssembly(typeof(MersoTelemetry).Assembly);

            Assert.IsNotNull(info);
            Assert.AreEqual(info.version, SdkVersion.Current);
        }

        [Test]
        public void Track_ReturnsAVersion4Uuid()
        {
            var id = MersoTelemetry.Track(TelemetryEventType.Session, "SessionStarted");

            Assert.IsTrue(Guid.TryParse(id, out var guid));
            var text = guid.ToString("D");
            Assert.AreEqual('4', text[14]);
            Assert.IsTrue("89ab".IndexOf(text[19]) >= 0);
        }

        [Test]
        public void EventType_SerializesAsServerEnum()
        {
            Assert.AreEqual("SESSION", TelemetryEventTypeWire.ToServer(TelemetryEventType.Session));
            Assert.AreEqual("BEHAVIORAL", TelemetryEventTypeWire.ToServer(TelemetryEventType.Behavioral));
            Assert.AreEqual("PROGRESSION", TelemetryEventTypeWire.ToServer(TelemetryEventType.Progression));
            Assert.AreEqual("TRANSACTIONAL", TelemetryEventTypeWire.ToServer(TelemetryEventType.Transactional));
        }

        [Test]
        public void Timestamp_IsUtcWithZ_AndIgnoresCurrentCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("es-ES");
                var track = Track(TelemetryEventType.Behavioral, "LevelFailed", new Dictionary<string, object>
                {
                    ["boss_hp_pct"] = 1.25f,
                });
                var json = TelemetryJson.Serialize(EnvelopeBuilder.Build(
                    track,
                    new DateTime(2026, 11, 20, 9, 30, 1, 123, DateTimeKind.Utc)));

                Assert.IsTrue(Regex.IsMatch(
                    "2026-11-20T09:30:01.123Z",
                    @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$"));
                StringAssert.Contains("\"timestamp\":\"2026-11-20T09:30:01.123Z\"", json);
                StringAssert.Contains("\"event_type\":\"BEHAVIORAL\"", json);
                StringAssert.Contains("\"boss_hp_pct\":1.25", json);
                StringAssert.DoesNotContain("1,25", json);
                StringAssert.DoesNotContain("game_id", json);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Test]
        public void Json_OmitsNullOptionals()
        {
            var envelope = EnvelopeBuilder.Build(Track(TelemetryEventType.Session, "SessionStarted", null));
            envelope.Platform = null;
            envelope.SdkVersion = null;
            envelope.Payload = null;

            var json = TelemetryJson.Serialize(envelope);

            StringAssert.DoesNotContain("platform", json);
            StringAssert.DoesNotContain("sdk_version", json);
            StringAssert.DoesNotContain("payload", json);
            StringAssert.Contains("\"event_type\":\"SESSION\"", json);
        }

        [Test]
        public void PlatformResolver_MatchesTheCatalog()
        {
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.WindowsPlayer));
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.WindowsEditor));
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.OSXPlayer));
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.OSXEditor));
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.LinuxPlayer));
            Assert.AreEqual("PC", PlatformResolver.Resolve(RuntimePlatform.LinuxEditor));
            Assert.AreEqual("IOS", PlatformResolver.Resolve(RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ANDROID", PlatformResolver.Resolve(RuntimePlatform.Android));
            Assert.AreEqual("WEB", PlatformResolver.Resolve(RuntimePlatform.WebGLPlayer));
            Assert.AreEqual("PS5", PlatformResolver.Resolve(RuntimePlatform.PS5));
            Assert.AreEqual("XBOX", PlatformResolver.Resolve(RuntimePlatform.GameCoreXboxSeries));
            Assert.AreEqual("XBOX", PlatformResolver.Resolve(RuntimePlatform.GameCoreXboxOne));
            Assert.AreEqual("XBOX", PlatformResolver.Resolve(RuntimePlatform.XboxOne));
        }

        [Test]
        public void PlayerId_IsStable_AndSessionIdChangesAfterReset()
        {
            var firstPlayer = MersoTelemetry.PlayerId;
            var firstSession = MersoTelemetry.SessionId;

            Assert.AreEqual(firstPlayer, MersoTelemetry.PlayerId);
            Assert.AreEqual(firstSession, MersoTelemetry.SessionId);

            MersoTelemetry.SetPlayerId("studio-player-9");
            Assert.AreEqual("studio-player-9", MersoTelemetry.PlayerId);

            var sessionBeforeReset = MersoTelemetry.SessionId;
            MersoTelemetryTesting.Reset();
            Assert.AreNotEqual(sessionBeforeReset, MersoTelemetry.SessionId);
            Assert.AreNotEqual("studio-player-9", MersoTelemetry.PlayerId);
        }

        static PendingTrack Track(TelemetryEventType type, string name, IDictionary<string, object> payload)
        {
            MersoTelemetry.Track(type, name, payload);
            return MersoTelemetry.PendingTracks[MersoTelemetry.PendingTracks.Count - 1];
        }
    }
}
