using System;
using System.IO;
using System.Linq;
using DragonBreeder.Lobby;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    public static class ForgeResultFeedbackEditor
    {
        public static async System.Threading.Tasks.Task<object> Verify()
        {
            if (!EditorApplication.isPlaying || !DragonBreeder.Testing.OfflineUiSession.Enabled) throw new InvalidOperationException("Offline UI Play session required.");
            var forge = UnityEngine.Object.FindFirstObjectByType<ForgeScreenController>(); forge.Open();
            var feedback = UnityEngine.Object.FindFirstObjectByType<ForgeResultFeedback>();
            var position = forge.screen.transform.localPosition;
            feedback.Play(forge.screen.transform, true);
            await System.Threading.Tasks.Task.Delay(100);
            if (!feedback.successPixelFx.gameObject.activeSelf || feedback.failureDim.gameObject.activeSelf) throw new Exception("Success effect did not start.");
            var mesh = feedback.successPixelFx.GetComponent<Image>().canvasRenderer.GetMesh();
            int vertices = mesh != null ? mesh.vertexCount : 0;
            if (vertices == 0) throw new Exception("Success effect produced no particles.");
            await System.Threading.Tasks.Task.Delay(550);
            if (feedback.successPixelFx.gameObject.activeSelf) throw new Exception("Success effect did not stop.");
            feedback.Play(forge.screen.transform, false);
            await System.Threading.Tasks.Task.Delay(100);
            if (!feedback.failurePixelFx.gameObject.activeSelf || !feedback.failureDim.gameObject.activeSelf || feedback.failureDim.color.a <= 0 || forge.screen.transform.localPosition == position) throw new Exception("Failure feedback did not animate.");
            feedback.Play(forge.screen.transform, false);
            await System.Threading.Tasks.Task.Delay(500);
            if (feedback.failureDim.gameObject.activeSelf || forge.screen.transform.localPosition != position) throw new Exception("Failure feedback did not restore the original position.");
            feedback.Play(forge.screen.transform, false); feedback.enabled = false;
            if (forge.screen.transform.localPosition != position || feedback.failureDim.gameObject.activeSelf) throw new Exception("Interrupted feedback did not restore state.");
            feedback.enabled = true;
            return new { successDuration = feedback.successDuration, failureDuration = feedback.failureDuration, vertices, restored = true, passed = true };
        }
        public const string PrefabPath = "Assets/_DragonBreeder/Resources/UI/ForgeResultFeedback.prefab";
        [MenuItem("DragonBreeder/UI/강화 결과 효과/편집 대상 선택")]
        public static void Select()
        {
            var feedback = UnityEngine.Object.FindObjectsByType<ForgeResultFeedback>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (feedback == null) throw new InvalidOperationException("Open the authored Lobby scene first.");
            Selection.activeGameObject = feedback.gameObject; EditorGUIUtility.PingObject(feedback);
        }
        public static object Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null) throw new InvalidOperationException("Main stage Edit Mode required.");
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene("Assets/Scenes/Lobby_Scene.unity", OpenSceneMode.Additive);
            var canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ForgeScreenController>(true)).First().GetComponentInParent<Canvas>().rootCanvas;
            var existing = canvas.GetComponentInChildren<ForgeResultFeedback>(true);
            if (existing != null) return new { created = false, existing.name };
            string backup = "Docs/ForgeMenu/20261030_ResultFeedback/" + DateTime.Now.ToString("HHmmssfff"); Directory.CreateDirectory(backup);
            if (!EditorSceneManager.SaveScene(scene, backup + "/Lobby.loaded.before.unity", true)) throw new IOException("Scene backup failed.");
            var prefab = AssetDatabase.LoadAssetAtPath<ForgeResultFeedback>(PrefabPath);
            if (prefab == null && File.Exists(PrefabPath)) throw new InvalidOperationException("Existing effect prefab failed to load; refusing to overwrite it.");
            if (prefab == null)
            {
                var root = new GameObject("ForgeResultFeedback", typeof(RectTransform), typeof(ForgeResultFeedback));
                try {
                    var preview = EditorSceneManager.NewPreviewScene();
                    try {
                        SceneManager.MoveGameObjectToScene(root, preview);
                        var rect = (RectTransform)root.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                        var feedback = root.GetComponent<ForgeResultFeedback>();
                        var dim = new GameObject("FailureDim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); dim.transform.SetParent(root.transform, false);
                        var dimRect = (RectTransform)dim.transform; dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
                        feedback.failureDim = dim.GetComponent<Image>(); feedback.failureDim.color = new Color(0, 0, 0, .45f); feedback.failureDim.raycastTarget = false; dim.SetActive(false);
                        var burst = new GameObject("SuccessBurst", typeof(RectTransform), typeof(CanvasRenderer), typeof(UiConfettiBurst)); burst.transform.SetParent(root.transform, false);
                        var burstRect = (RectTransform)burst.transform; burstRect.anchorMin = burstRect.anchorMax = new Vector2(.5f, .55f); burstRect.sizeDelta = new Vector2(700, 700);
                        feedback.successBurst = burst.GetComponent<UiConfettiBurst>(); feedback.successBurst.raycastTarget = false; burst.SetActive(false);
                        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    } finally { EditorSceneManager.ClosePreviewScene(preview); }
                } finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
                prefab = AssetDatabase.LoadAssetAtPath<ForgeResultFeedback>(PrefabPath);
            }
            var instance = (ForgeResultFeedback)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            Undo.RegisterCreatedObjectUndo(instance.gameObject, "Add editable Forge feedback");
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Lobby save failed.");
            return new { created = true, backup, instance.name, scene.isDirty };
        }
    }
}
