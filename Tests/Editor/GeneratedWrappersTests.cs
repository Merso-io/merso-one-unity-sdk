using System;
using System.Collections.Generic;
using Merso.One.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Merso.One.Tests
{
    /// <summary>
    /// The generated wrappers build the right payload, the enums and Currency behave, and the
    /// committed files match what the generator produces now (so "Regenerate" never leaves a diff).
    /// </summary>
    public class GeneratedWrappersTests
    {
        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            MersoTelemetryTesting.SetConfigLoader(() => null);
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
        }

        [Test]
        public void RequiredWrapper_BuildsTypedPayload()
        {
            var id = MersoTelemetry.Behavioral.LevelFailed("w1_l3", 3);

            var track = Track(id);
            Assert.AreEqual(TelemetryEventType.Behavioral, track.Type);
            Assert.AreEqual("LevelFailed", track.EventName);
            Assert.AreEqual("w1_l3", track.Payload["level_id"]);
            Assert.AreEqual(3, track.Payload["attempt_no"]);
            Assert.IsInstanceOf<int>(track.Payload["attempt_no"]);
            Assert.IsFalse(track.Payload.ContainsKey("boss_hp_pct"));
        }

        [Test]
        public void OptionalProvided_AppearsWithItsType()
        {
            var id = MersoTelemetry.Behavioral.LevelFailed("w1_l3", 3, 0.5f);

            var payload = Track(id).Payload;
            Assert.IsInstanceOf<float>(payload["boss_hp_pct"]);
            Assert.AreEqual(0.5f, (float)payload["boss_hp_pct"]);
        }

        [Test]
        public void OptionalNull_IsAbsentFromTheJson()
        {
            var requested = MersoTelemetry.Transactional.PurchaseRequested("offer_1", 500, Currency.Eur);
            var declined = MersoTelemetry.Transactional.FinancingOfferDeclined("offer_1");

            var requestedJson = TelemetryJson.Serialize(EnvelopeBuilder.Build(Track(requested)));
            var declinedJson = TelemetryJson.Serialize(EnvelopeBuilder.Build(Track(declined)));
            StringAssert.DoesNotContain("payment_method", requestedJson);
            StringAssert.DoesNotContain("reason", declinedJson);
            StringAssert.Contains("\"currency\":\"EUR\"", requestedJson);
        }

        [Test]
        public void OptionalString_Provided_IsKept()
        {
            var id = MersoTelemetry.Transactional.PurchaseRequested("offer_1", 500, Currency.Eur, "card");

            Assert.AreEqual("card", Track(id).Payload["payment_method"]);
        }

        [Test]
        public void Enum_TypedWritesWireValue_StringOverloadWritesRaw()
        {
            var typed = MersoTelemetry.Behavioral.RageQuit(RageQuitContext.Menu, 2);
            var custom = MersoTelemetry.Behavioral.RageQuit("boss_wall", 2);

            Assert.AreEqual("menu", Track(typed).Payload["context"]);
            Assert.AreEqual("boss_wall", Track(custom).Payload["context"]);
            Assert.AreEqual("menu", RageQuitContext.Menu.ToWireValue());
            Assert.AreEqual("timeout", SessionEndedReason.Timeout.ToWireValue());
        }

        [Test]
        public void Currency_WritesCode_NormalizesCase_AndRejectsBadCodes()
        {
            var id = MersoTelemetry.Behavioral.UpgradeViewed("sword_02", 100, Currency.Usd);

            Assert.AreEqual("USD", Track(id).Payload["currency"]);
            Assert.AreEqual(100, Track(id).Payload["price_shown"]);
            Assert.AreEqual("EUR", Currency.FromCode("EUR").ToWireValue());
            // Lowercase is accepted and upper-cased (Fer's review suggestion).
            Assert.AreEqual("USD", Currency.FromCode("usd").ToWireValue());
            Assert.AreEqual("EUR", Currency.FromCode("eur").ToWireValue());
            // Anything that is not 3 letters still throws.
            Assert.Throws<ArgumentException>(() => Currency.FromCode("US"));
            Assert.Throws<ArgumentException>(() => Currency.FromCode("usd1"));
        }

        [Test]
        public void ZeroFieldWrapper_HasNoPayload()
        {
            var id = MersoTelemetry.Session.AppBackgrounded();

            var track = Track(id);
            Assert.AreEqual("AppBackgrounded", track.EventName);
            Assert.AreEqual(TelemetryEventType.Session, track.Type);
            Assert.IsNull(track.Payload);
        }

        [Test]
        public void StrictValidation_RejectsBadArguments()
        {
            Initialize(strict: true);

            Assert.Throws<ArgumentException>(() => MersoTelemetry.Session.SessionStarted("", "PC", "1.0"));
            Assert.Throws<ArgumentException>(() => MersoTelemetry.Behavioral.MatchLostAfterLowEnergy("m1", float.NaN));
            Assert.Throws<ArgumentException>(() => MersoTelemetry.Behavioral.MatchLostAfterLowEnergy("m1", float.PositiveInfinity));
            Assert.Throws<ArgumentException>(() => MersoTelemetry.Transactional.PurchaseCompleted("t1", -5, Currency.Usd));
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void StrictValidation_Off_KeepsTheEvent()
        {
            Initialize(strict: false);

            var id = MersoTelemetry.Session.SessionStarted("", "PC", "1.0");

            Assert.AreEqual(id, Track(id).EventId);
        }

        [Test]
        public void Definitions_CoverTheWholeCatalog()
        {
            Assert.AreEqual(30, CatalogDefinitions.Events.Count);
            Assert.IsNotEmpty(CatalogInfo.CatalogVersion);

            var sessionEnded = Find("SessionEnded");
            var reason = sessionEnded.Fields[1];
            Assert.AreEqual("reason", reason.Name);
            Assert.AreEqual(CatalogFieldType.Enum, reason.Type);
            CollectionAssert.AreEqual(new[] { "crash", "normal", "timeout" }, reason.EnumValues);
        }

        [Test]
        public void CommittedFiles_MatchTheGenerator()
        {
            foreach (var entry in CatalogGenerator.BuildSourcesFromDisk())
            {
                var committed = CatalogGenerator.ReadCommitted(entry.Key);
                Assert.IsNotNull(committed, entry.Key + " is missing. Run Tools > Merso > Regenerate Events.");
                Assert.AreEqual(entry.Value, committed,
                    entry.Key + " is stale. Run Tools > Merso > Regenerate Events and commit the result.");
            }
        }

        static void Initialize(bool strict)
        {
            var config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            var serialized = new UnityEditor.SerializedObject(config);
            serialized.FindProperty("strictValidation").boolValue = strict;
            serialized.FindProperty("enabled").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            MersoTelemetry.Initialize(config);
        }

        static CatalogEventDefinition Find(string eventName)
        {
            foreach (var definition in CatalogDefinitions.Events)
            {
                if (definition.EventName == eventName)
                {
                    return definition;
                }
            }

            throw new AssertionException(eventName + " is not in CatalogDefinitions.");
        }

        static PendingTrack Track(string eventId)
        {
            foreach (var track in MersoTelemetry.PendingTracks)
            {
                if (track.EventId == eventId)
                {
                    return track;
                }
            }

            throw new AssertionException("No pending track with id " + eventId);
        }
    }
}
