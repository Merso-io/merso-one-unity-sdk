using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    /// <summary>
    /// The emitter rebuilds its fields from the catalog, sends the configured values through Track
    /// and reports back through its UnityEvents.
    /// </summary>
    public class MersoEventEmitterTests
    {
        const string Key = "test-key";
        static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        readonly List<GameObject> hosts = new List<GameObject>();
        FakeTransport transport;
        MersoTelemetryConfig config;

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
            MersoTelemetryTesting.SetConfigLoader(() => null);
            transport = new FakeTransport();
            MersoTelemetryTesting.SetTransport(transport);
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            foreach (var host in hosts)
            {
                if (host != null)
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }

            hosts.Clear();
            if (config != null)
            {
                UnityEngine.Object.DestroyImmediate(config);
                config = null;
            }
        }

        [Test]
        public void OnValidate_BuildsFieldsFromTheCatalog()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);

            CollectionAssert.AreEqual(
                new[] { "level_id", "attempt_no", "boss_hp_pct" },
                emitter.Fields.Select(f => f.name).ToArray());
            Assert.AreEqual(CatalogFieldType.String, emitter.Fields[0].type);
            Assert.IsTrue(emitter.Fields[0].required);
            Assert.IsFalse(emitter.Fields[2].required);
        }

        [Test]
        public void OnValidate_KeepsValuesOfMatchingFields()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);
            emitter.Set("level_id", "w1_l3").Set("attempt_no", 3);

            // Re-syncing the same event preserves the values already typed.
            Validate(emitter);

            Assert.AreEqual("w1_l3", emitter.Fields[0].stringValue);
            Assert.AreEqual(3, emitter.Fields[1].intValue);
        }

        [Test]
        public void OnValidate_SwitchingEventReplacesTheFields()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);
            SetEventId(emitter, CatalogEventId.LevelUp);
            Validate(emitter);

            CollectionAssert.AreEqual(
                new[] { "new_level", "xp_total" },
                emitter.Fields.Select(f => f.name).ToArray());
        }

        [Test]
        public void Send_BuildsTheTypedPayload()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);
            emitter.Set("level_id", "w1_l3").Set("attempt_no", 3);

            var id = emitter.Send();

            var track = Track(id);
            Assert.AreEqual(TelemetryEventType.Behavioral, track.Type);
            Assert.AreEqual("LevelFailed", track.EventName);
            Assert.AreEqual("w1_l3", track.Payload["level_id"]);
            Assert.AreEqual(3, track.Payload["attempt_no"]);
            Assert.IsFalse(track.Payload.ContainsKey("boss_hp_pct"));
        }

        [Test]
        public void Send_OptionalProvided_AppearsInThePayload()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);
            emitter.Set("level_id", "w1_l3").Set("attempt_no", 3).Set("boss_hp_pct", 0.42f);

            var track = Track(emitter.Send());

            Assert.AreEqual(0.42f, track.Payload["boss_hp_pct"]);
        }

        [Test]
        public void Send_MissingRequiredField_WarnsAndDoesNotSend()
        {
            var emitter = Pick(CatalogEventId.LevelFailed);
            emitter.Set("attempt_no", 3); // level_id (required) left empty

            LogAssert.Expect(LogType.Warning, new Regex("missing required field 'level_id'"));
            var id = emitter.Send();

            Assert.IsNull(id);
            Assert.AreEqual(0, MersoTelemetry.PendingTracks.Count);
        }

        [Test]
        public void PersistentListeners_AreVoidSoButtonOnClickCanBindThem()
        {
            AssertVoid("SendEvent");
            AssertVoid("SendEventWithString", typeof(string));
            AssertVoid("SendEventWithInt", typeof(int));
            AssertVoid("SendEventWithFloat", typeof(float));
            AssertVoid("SendEventWithBool", typeof(bool));

            var emitter = Pick(CatalogEventId.LevelUp);
            emitter.Fields.First(f => f.name == "new_level").isDynamic = true;
            emitter.Set("xp_total", 1200);

            typeof(MersoEventEmitter).GetMethod("SendEventWithInt").Invoke(emitter, new object[] { 5 });

            var track = MersoTelemetry.PendingTracks.Single();
            Assert.AreEqual("LevelUp", track.EventName);
            Assert.AreEqual(5, track.Payload["new_level"]);
            Assert.AreEqual(1200, track.Payload["xp_total"]);
        }

        [Test]
        public void SendWithInt_FillsTheDynamicField()
        {
            var emitter = Pick(CatalogEventId.LevelUp);
            emitter.Fields.First(f => f.name == "new_level").isDynamic = true;
            emitter.Set("xp_total", 1200);

            var track = Track(emitter.SendWithInt(5));

            Assert.AreEqual(5, track.Payload["new_level"]);
            Assert.AreEqual(1200, track.Payload["xp_total"]);
        }

        [Test]
        public void Custom_SendsTheFreeEventName()
        {
            var emitter = NewEmitter();
            SetEventId(emitter, CatalogEventId.Custom);
            SetField(emitter, "customEventName", "BossEncounterStarted");
            SetField(emitter, "customType", TelemetryEventType.Progression);

            var track = Track(emitter.Send());

            Assert.AreEqual("BossEncounterStarted", track.EventName);
            Assert.AreEqual(TelemetryEventType.Progression, track.Type);
        }

        [Test]
        public void Currency_WritesTheCodeFromAStringField()
        {
            var emitter = Pick(CatalogEventId.PurchaseCompleted);
            emitter.Set("transaction_id", "tx_01").Set("amount", 999).Set("currency", "usd");

            var track = Track(emitter.Send());

            Assert.AreEqual("USD", track.Payload["currency"]);
            Assert.AreEqual(999, track.Payload["amount"]);
        }

        [Test]
        public void Result_RaisesOnAcceptedForItsOwnEvent()
        {
            Initialize();
            var emitter = Pick(CatalogEventId.LevelUp);
            emitter.Set("new_level", 5).Set("xp_total", 1200);

            var accepted = 0;
            EventResult reported = null;
            emitter.onAccepted.AddListener(() => accepted++);
            emitter.onResult.AddListener(result => reported = result);

            emitter.Send();
            MersoTelemetry.Flush();
            transport.CompleteAccepted(0);

            Assert.AreEqual(1, accepted);
            Assert.IsNotNull(reported);
            Assert.AreEqual(MappingStatus.Mapped, reported.Mapping);
        }

        // --- helpers ------------------------------------------------------------------------------

        MersoEventEmitter NewEmitter()
        {
            var go = new GameObject("emitter");
            hosts.Add(go);
            return go.AddComponent<MersoEventEmitter>();
        }

        MersoEventEmitter Pick(CatalogEventId id)
        {
            var emitter = NewEmitter();
            SetEventId(emitter, id);
            Validate(emitter);
            return emitter;
        }

        void Initialize()
        {
            var serialized = new UnityEditor.SerializedObject(config);
            serialized.FindProperty("enabled").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            config.Environments[0].apiKey = Key;
            MersoTelemetryTesting.SetConfigLoader(() => config);
            MersoTelemetry.Initialize(config);
        }

        static void SetEventId(MersoEventEmitter emitter, CatalogEventId id)
        {
            SetField(emitter, "eventId", id);
        }

        static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, Private).SetValue(target, value);
        }

        static void Validate(MersoEventEmitter emitter)
        {
            typeof(MersoEventEmitter).GetMethod("OnValidate", Private).Invoke(emitter, null);
        }

        static void AssertVoid(string name, params System.Type[] parameters)
        {
            var method = typeof(MersoEventEmitter).GetMethod(name);
            Assert.IsNotNull(method, name);
            Assert.IsTrue(method.IsPublic, name);
            Assert.AreEqual(typeof(void), method.ReturnType, name);
            CollectionAssert.AreEqual(parameters, method.GetParameters().Select(p => p.ParameterType).ToArray(), name);
        }

        static PendingTrack Track(string eventId)
        {
            return MersoTelemetry.PendingTracks.First(t => t.EventId == eventId);
        }
    }
}
