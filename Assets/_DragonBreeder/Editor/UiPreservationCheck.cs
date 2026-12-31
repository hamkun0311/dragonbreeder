using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    // Read-only inspection of the loaded scene, including unsaved scene overrides.
    public static class UiPreservationCheck
    {
        private const string ScenePath = "Assets/Scenes/Lobby_Scene.unity";
        private const string DirectoryPath = "Library/DragonBreeder/UiPreservation";
        private const string BaselinePath = DirectoryPath + "/baseline.json";
        private const string ReportPath = DirectoryPath + "/report.json";
        private const string SessionKey = "DragonBreeder.UiPreservation.Session";

        [Serializable] private sealed class Snapshot
        {
            public string session, scene, capturedAt;
            public bool dirty;
            public List<Node> nodes = new List<Node>();
        }
        [Serializable] private sealed class Node
        {
            public int id, parent, sibling;
            public string path;
            public bool active;
            public List<ComponentData> components = new List<ComponentData>();
        }
        [Serializable] private sealed class ComponentData
        {
            public int id;
            public string type, json;
        }

        [MenuItem("DragonBreeder/UI/UI preservation/Capture baseline")]
        public static void CaptureBaseline()
        {
            try
            {
                var snapshot = Capture();
                Directory.CreateDirectory(DirectoryPath);
                File.WriteAllText(BaselinePath, JsonConvert.SerializeObject(snapshot, Formatting.Indented));
                Debug.Log($"UI preservation baseline: {snapshot.nodes.Count} objects; scene dirty: {snapshot.dirty}. {BaselinePath}");
            }
            catch (Exception ex) { Debug.LogError("UI preservation baseline failed: " + ex.Message); }
        }

        [MenuItem("DragonBreeder/UI/UI preservation/Compare with baseline")]
        public static void CompareBaseline()
        {
            try
            {
                if (!File.Exists(BaselinePath)) throw new InvalidOperationException("Capture a baseline first.");
                var before = JsonConvert.DeserializeObject<Snapshot>(File.ReadAllText(BaselinePath));
                var after = Capture();
                if (before == null || before.session != after.session || before.scene != after.scene)
                    throw new InvalidOperationException("Baseline belongs to a different Editor session or scene. Capture a new baseline.");
                var changes = Compare(before, after);
                Directory.CreateDirectory(DirectoryPath);
                File.WriteAllText(ReportPath, JsonConvert.SerializeObject(new {
                    before.capturedAt, comparedAt = after.capturedAt, beforeDirty = before.dirty,
                    afterDirty = after.dirty, baselineObjects = before.nodes.Count,
                    currentObjects = after.nodes.Count, changes
                }, Formatting.Indented));
                Debug.Log($"UI preservation: {changes.Count} changes. Review all changes against the requested scope. {ReportPath}");
            }
            catch (Exception ex) { Debug.LogError("UI preservation comparison failed: " + ex.Message); }
        }

        private static Snapshot Capture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode is required.");
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) throw new InvalidOperationException("Close Prefab Mode before inspecting the Lobby scene.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("Open the current Lobby scene first.");
            var session = SessionState.GetString(SessionKey, "");
            if (string.IsNullOrEmpty(session)) { session = Guid.NewGuid().ToString(); SessionState.SetString(SessionKey, session); }
            var snapshot = new Snapshot { session = session, scene = scene.path, dirty = scene.isDirty, capturedAt = DateTime.UtcNow.ToString("o") };
            var canvases = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
                .Where(c => c.transform.parent == null || c.transform.parent.GetComponentInParent<Canvas>() == null);
            foreach (var canvas in canvases)
                foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    var node = new Node { id = t.GetInstanceID(), parent = t.parent ? t.parent.GetInstanceID() : 0,
                        sibling = t.GetSiblingIndex(), path = PathOf(t), active = t.gameObject.activeSelf };
                    foreach (var component in t.GetComponents<Component>())
                        if (component != null) node.components.Add(new ComponentData { id = component.GetInstanceID(),
                            type = component.GetType().FullName, json = EditorJsonUtility.ToJson(component) });
                        else node.components.Add(new ComponentData { type = "<missing script>" });
                    snapshot.nodes.Add(node);
                }
            if (snapshot.nodes.Count == 0) throw new InvalidOperationException("No Canvas found in the loaded Lobby scene.");
            return snapshot;
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse(); return string.Join("/", parts);
        }

        private static List<object> Compare(Snapshot before, Snapshot after)
        {
            var changes = new List<object>();
            var oldNodes = before.nodes.ToDictionary(n => n.id);
            var newNodes = after.nodes.ToDictionary(n => n.id);
            foreach (var old in before.nodes)
            {
                if (!newNodes.TryGetValue(old.id, out var current)) { changes.Add(new { kind = "object removed", old.path, old.id }); continue; }
                if (old.path != current.path || old.parent != current.parent || old.sibling != current.sibling || old.active != current.active)
                    changes.Add(new { kind = "object changed", old.path, currentPath = current.path, before = new { old.parent, old.sibling, old.active }, after = new { current.parent, current.sibling, current.active } });
                var oldComponents = old.components.Where(c => c.id != 0).ToDictionary(c => c.id);
                var newComponents = current.components.Where(c => c.id != 0).ToDictionary(c => c.id);
                foreach (var component in oldComponents.Values)
                {
                    if (!newComponents.TryGetValue(component.id, out var next)) { changes.Add(new { kind = "component removed", old.path, component.type, component.id }); continue; }
                    var a = JObject.Parse(component.json); var b = JObject.Parse(next.json);
                    var keys = a.Properties().Select(p => p.Name).Union(b.Properties().Select(p => p.Name));
                    foreach (var key in keys.Where(k => !JToken.DeepEquals(a[k], b[k])))
                        changes.Add(new { kind = "property changed", old.path, component = component.type, component.id, property = key, before = a[key], after = b[key] });
                }
                foreach (var component in newComponents.Values.Where(c => !oldComponents.ContainsKey(c.id)))
                    changes.Add(new { kind = "component added", current.path, component.type, component.id });
                var oldMissing = old.components.Count(c => c.id == 0); var newMissing = current.components.Count(c => c.id == 0);
                if (oldMissing != newMissing) changes.Add(new { kind = "missing scripts changed", old.path, before = oldMissing, after = newMissing });
            }
            foreach (var node in after.nodes.Where(n => !oldNodes.ContainsKey(n.id))) changes.Add(new { kind = "object added", node.path, node.id });
            return changes;
        }
    }
}
