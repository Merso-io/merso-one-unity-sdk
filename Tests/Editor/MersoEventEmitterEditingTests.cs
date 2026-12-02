using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Merso.One.Tests
{
    /// <summary>
    /// The inspector's event change is one undo step and a prefab override.
    /// Multi-object editing stays disabled on both custom inspectors.
    /// </summary>
    public class MersoEventEmitterEditingTests
    {
        const string Folder = "Assets/MersoEmitterEditTest";

        readonly List<GameObject> hosts = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            if (AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.DeleteAsset(Folder);
            }

            AssetDatabase.CreateFolder("Assets", "MersoEmitterEditTest");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var host in hosts)
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }
            }

            hosts.Clear();
            if (AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.DeleteAsset(Folder);
            }
        }

        [Test]
        public void Inspectors_BlockMultiObjectEditing()
        {
            Assert.IsNull(typeof(Merso.One.Editor.MersoEventEmitterEditor).GetCustomAttribute<CanEditMultipleObjects>());
            Assert.IsNull(typeof(Merso.One.Editor.MersoEventTriggerEditor).GetCustomAttribute<CanEditMultipleObjects>());
            Assert.IsNotNull(typeof(Merso.One.Editor.MersoEventEmitterEditor).GetCustomAttribute<CustomEditor>());
            Assert.IsNotNull(typeof(Merso.One.Editor.MersoEventTriggerEditor).GetCustomAttribute<CustomEditor>());
        }

        [Test]
        public void ChangeEvent_UndoAndRedo_RestoresTheEventAndItsFields()
        {
            var emitter = NewEmitter(CatalogEventId.SessionHeartbeat);
            var serialized = new SerializedObject(emitter);

            Undo.IncrementCurrentGroup();
            Merso.One.Editor.EmitterInspectorModel.ChangeEvent(serialized, CatalogEventId.LevelFailed);
            Undo.IncrementCurrentGroup();

            Assert.AreEqual(CatalogEventId.LevelFailed, emitter.EventId);
            CollectionAssert.AreEqual(new[] { "level_id", "attempt_no", "boss_hp_pct" }, Names(emitter));

            Undo.PerformUndo();
            Assert.AreEqual(CatalogEventId.SessionHeartbeat, emitter.EventId, "undo");
            CollectionAssert.AreEqual(new[] { "elapsed_sec" }, Names(emitter), "undo fields");

            Undo.PerformRedo();
            Assert.AreEqual(CatalogEventId.LevelFailed, emitter.EventId, "redo");
            CollectionAssert.AreEqual(new[] { "level_id", "attempt_no", "boss_hp_pct" }, Names(emitter), "redo fields");
        }

        [Test]
        public void ChangeEvent_KeepsValuesOfMatchingFields()
        {
            var emitter = NewEmitter(CatalogEventId.LevelFailed);
            emitter.Set("level_id", "w1_l3");

            Merso.One.Editor.EmitterInspectorModel.ChangeEvent(new SerializedObject(emitter), CatalogEventId.LevelCompleted);

            Assert.AreEqual("w1_l3", emitter.Fields.First(field => field.name == "level_id").stringValue);
            CollectionAssert.AreEqual(new[] { "level_id", "duration_sec", "stars" }, Names(emitter));
        }

        [Test]
        public void SetDynamicField_ClearsTheOtherFlags()
        {
            var emitter = NewEmitter(CatalogEventId.LevelFailed);
            emitter.Fields[0].isDynamic = true;
            emitter.Fields[1].isDynamic = true;

            Merso.One.Editor.EmitterInspectorModel.SetDynamicField(emitter, 2, true);

            Assert.IsFalse(emitter.Fields[0].isDynamic);
            Assert.IsFalse(emitter.Fields[1].isDynamic);
            Assert.IsTrue(emitter.Fields[2].isDynamic);

            Merso.One.Editor.EmitterInspectorModel.SetDynamicField(emitter, 2, false);
            Assert.IsFalse(emitter.Fields[2].isDynamic);
        }

        [Test]
        public void ChangeEvent_OnPrefabInstance_RecordsAnOverrideAndLeavesTheAsset()
        {
            var prefab = SavePrefab(CatalogEventId.SessionHeartbeat);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            hosts.Add(instance);
            var emitter = instance.GetComponent<MersoEventEmitter>();
            var serialized = new SerializedObject(emitter);

            Merso.One.Editor.EmitterInspectorModel.ChangeEvent(serialized, CatalogEventId.LevelFailed);

            Assert.AreEqual(CatalogEventId.LevelFailed, emitter.EventId);
            Assert.IsTrue(serialized.FindProperty("eventId").prefabOverride);
            Assert.AreEqual(CatalogEventId.SessionHeartbeat, prefab.GetComponent<MersoEventEmitter>().EventId);

            PrefabUtility.RevertObjectOverride(emitter, InteractionMode.AutomatedAction);
            Assert.AreEqual(CatalogEventId.SessionHeartbeat, emitter.EventId);
            Assert.IsFalse(new SerializedObject(emitter).FindProperty("eventId").prefabOverride);
        }

        [Test]
        public void ChangeEvent_OnPrefabVariant_DoesNotChangeTheBase()
        {
            var prefab = SavePrefab(CatalogEventId.SessionHeartbeat);
            var variant = CreateVariant(prefab, Folder + "/Variant.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(variant);
            hosts.Add(instance);
            var emitter = instance.GetComponent<MersoEventEmitter>();

            Merso.One.Editor.EmitterInspectorModel.ChangeEvent(new SerializedObject(emitter), CatalogEventId.LevelUp);

            Assert.AreEqual(CatalogEventId.LevelUp, emitter.EventId);
            Assert.IsTrue(new SerializedObject(emitter).FindProperty("eventId").prefabOverride);
            Assert.AreEqual(CatalogEventId.SessionHeartbeat, variant.GetComponent<MersoEventEmitter>().EventId);
            Assert.AreEqual(CatalogEventId.SessionHeartbeat, prefab.GetComponent<MersoEventEmitter>().EventId);
        }

        MersoEventEmitter NewEmitter(CatalogEventId id)
        {
            var go = new GameObject("emitter");
            hosts.Add(go);
            var emitter = go.AddComponent<MersoEventEmitter>();
            Merso.One.Editor.EmitterInspectorModel.ChangeEvent(new SerializedObject(emitter), id);
            return emitter;
        }

        GameObject SavePrefab(CatalogEventId id)
        {
            var emitter = NewEmitter(id);
            var go = emitter.gameObject;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Emitter.prefab");
            hosts.Remove(go);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject CreateVariant(GameObject prefab, string path)
        {
            // 2022.3 exposes this as an internal PrefabUtility method.
            var method = typeof(PrefabUtility).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)
                .First(candidate => candidate.Name == "CreateVariant" && candidate.GetParameters().Length == 2);
            return (GameObject)method.Invoke(null, new object[] { prefab, path });
        }

        static string[] Names(MersoEventEmitter emitter)
        {
            return emitter.Fields.Select(field => field.name).ToArray();
        }
    }
}
