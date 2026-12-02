using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class ConfigTests
    {
        MersoTelemetryConfig config;

        [SetUp]
        public void SetUp()
        {
            MersoTelemetryTesting.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
            if (config != null)
            {
                Object.DestroyImmediate(config);
                config = null;
            }
        }

        [Test]
        public void Defaults_MatchThePlan()
        {
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();

            Assert.AreEqual("Dev", config.ActiveEnvironment);
            Assert.AreEqual(2, config.Environments.Count);
            Assert.AreEqual("Dev", config.Environments[0].name);
            Assert.AreEqual("Prod", config.Environments[1].name);
            Assert.IsTrue(config.Enabled);
            Assert.AreEqual(50, config.BatchSize);
            Assert.AreEqual(10f, config.FlushIntervalSec);
            Assert.AreEqual(1000, config.MaxQueueSize);
            Assert.AreEqual(10, config.RequestTimeoutSec);
            Assert.IsTrue(config.StrictValidation);
            Assert.AreEqual(MersoLogLevel.Warning, config.LogLevel);
            Assert.IsTrue(config.TryGetActiveEnvironment(out var active));
            Assert.AreEqual("Dev", active.name);
            Assert.IsEmpty(active.baseUrlOverride);
            Assert.AreEqual(MersoTelemetryEndpoints.Dev, active.ResolveBaseUrl());
            Assert.AreEqual(MersoTelemetryEndpoints.Prod, config.Environments[1].ResolveBaseUrl());
        }

        [Test]
        public void ResolveBaseUrl_UsesTheOverrideWhenItHasText()
        {
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            var dev = config.Environments[0];
            dev.baseUrlOverride = " https://proxy.studio.example/ ";

            Assert.AreEqual("https://proxy.studio.example", dev.ResolveBaseUrl());

            dev.baseUrlOverride = "   ";
            Assert.AreEqual(MersoTelemetryEndpoints.Dev, dev.ResolveBaseUrl());
        }

        [Test]
        public void BatchSize_NeverExceedsTheServerLimit()
        {
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            var serialized = new UnityEditor.SerializedObject(config);
            serialized.FindProperty("batchSize").intValue = 500;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(MersoTelemetryConfig.ServerMaxBatchSize, config.BatchSize);
        }

        [Test]
        public void Initialize_NullWithoutConfig_StaysUninitialized()
        {
            MersoTelemetryTesting.SetConfigLoader(() => null);
            LogAssert.Expect(LogType.Warning, "Merso: Resources/MersoTelemetryConfig was not found. The SDK will not send events.");

            Assert.DoesNotThrow(() => MersoTelemetry.Initialize(null));
            Assert.IsFalse(MersoTelemetry.IsInitialized);
            Assert.IsNull(MersoTelemetry.Config);
        }

        [Test]
        public void Initialize_Null_UsesTheConfigLoader()
        {
            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            MersoTelemetryTesting.SetConfigLoader(() => config);

            MersoTelemetry.Initialize(null);

            Assert.IsTrue(MersoTelemetry.IsInitialized);
            Assert.AreSame(config, MersoTelemetry.Config);
        }

        [Test]
        public void Track_BeforeInitialize_IsKeptAfterInitialize()
        {
            var payload = new Dictionary<string, object> { ["boss_id"] = "dragon_02" };
            var id = MersoTelemetry.Track(TelemetryEventType.Behavioral, "BossEncounterStarted", payload);
            payload["boss_id"] = "changed";

            Assert.IsFalse(MersoTelemetry.IsInitialized);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual("dragon_02", MersoTelemetry.PendingTracks[0].Payload["boss_id"]);

            config = ScriptableObject.CreateInstance<MersoTelemetryConfig>();
            MersoTelemetry.Initialize(config);

            Assert.IsTrue(MersoTelemetry.IsInitialized);
            Assert.AreSame(config, MersoTelemetry.Config);
            Assert.AreEqual(1, MersoTelemetry.PendingTracks.Count);
            Assert.AreEqual(id, MersoTelemetry.PendingTracks[0].EventId);
            Assert.AreEqual(TelemetryEventType.Behavioral, MersoTelemetry.PendingTracks[0].Type);
            Assert.AreEqual("BossEncounterStarted", MersoTelemetry.PendingTracks[0].EventName);
        }
    }
}
