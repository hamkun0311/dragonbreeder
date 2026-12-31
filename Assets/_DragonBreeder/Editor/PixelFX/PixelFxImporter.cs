using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DragonBreeder.PixelFX;

namespace DragonBreeder.EditorTools
{
    public static class PixelFxImporter
    {
        const string Root = "Assets/_DragonBreeder/Art/PixelFX";
        [Serializable] public class RectData { public int x, y, w, h; }
        [Serializable] public class Frame { public string filename; public RectData frame; public int duration; public bool rotated, trimmed; }
        [Serializable] public class Fx { public float fps; public bool loop; public int[] pivot; }
        [Serializable] public class Meta { public string image; public Fx pixelfx; }
        [Serializable] public class Sheet { public Frame[] frames; public Meta meta; }

        [MenuItem("DragonBreeder/PixelFX/Import selected JSON")]
        public static void ImportSelected() => Import(AssetDatabase.GetAssetPath(Selection.activeObject));
        [MenuItem("DragonBreeder/PixelFX/Import all")]
        public static void ImportAll()
        {
            if (!Directory.Exists(Root)) throw new InvalidOperationException("Export an effect with Tools/PixelFX/export.mjs first.");
            foreach (var path in Directory.GetFiles(Root, "*.json", SearchOption.AllDirectories)) Import(path.Replace('\\', '/'));
        }
        [MenuItem("DragonBreeder/PixelFX/Select torch prefab")]
        public static void SelectDemo() => Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/fire/torch/torch.prefab");

        [MenuItem("DragonBreeder/PixelFX/Create torch demo scene")]
        public static void CreateDemoScene()
        {
            const string path = "Assets/_DragonBreeder/Art/PixelFX/PixelFxDemo.unity";
            if (File.Exists(path)) { Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(path); return; }
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            try {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/fire/torch/torch.prefab");
                if (prefab == null) throw new InvalidOperationException("Export and import fire/torch first.");
                PrefabUtility.InstantiatePrefab(prefab, scene);
                var cameraObject = new GameObject("PixelFX Camera", typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = .9f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f, .02f, .04f);
                camera.transform.position = new Vector3(0, .35f, -10);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);
            } finally {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        // Batchmode: Unity -batchmode -projectPath ... -executeMethod DragonBreeder.EditorTools.PixelFxImporter.ImportAll -quit
        public static void Import(string path)
        {
            path = path.Replace('\\', '/');
            if (!path.StartsWith(Root + "/", StringComparison.Ordinal) || !path.EndsWith(".json")) throw new ArgumentException("Select a PixelFX export JSON.");
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(path));
            if (sheet?.meta?.pixelfx == null || sheet.frames == null || sheet.frames.Length == 0) throw new InvalidDataException("Invalid PixelFX sheet.");
            if (sheet.meta.image != Path.GetFileName(sheet.meta.image)) throw new InvalidDataException("Image must be next to JSON.");
            if (sheet.meta.pixelfx.pivot == null || sheet.meta.pixelfx.pivot.Length != 2) throw new InvalidDataException("Missing pixel pivot.");
            var png = Path.GetDirectoryName(path).Replace('\\', '/') + "/" + sheet.meta.image;
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true; importer.npotScale = TextureImporterNPOTScale.None;
            importer.spritePixelsPerUnit = 100; importer.maxTextureSize = 8192;
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            var sprites = sheet.frames.Select((f, i) => {
                var r = f.frame;
                if (r == null || r.w <= 0 || r.h <= 0 || r.x < 0 || r.y < 0 || r.x + r.w > width || r.y + r.h > height || f.rotated || f.trimmed || f.duration <= 0) throw new InvalidDataException("Invalid frame " + i);
                return new SpriteMetaData { name = Path.GetFileNameWithoutExtension(path) + "_" + i.ToString("D4"), rect = new Rect(r.x, height - r.y - r.h, r.w, r.h), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2((float)sheet.meta.pixelfx.pivot[0] / r.w, 1f - (float)sheet.meta.pixelfx.pivot[1] / r.h) };
            }).ToArray();
            // Unity 6 retains this API for texture sprite-sheet imports.
            #pragma warning disable CS0618
            importer.spritesheet = sprites;
            #pragma warning restore CS0618
            importer.SaveAndReimport();
            var loaded = AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            if (loaded.Length != sheet.frames.Length) throw new InvalidDataException("Imported sprite count mismatch.");
            var prefabPath = Path.ChangeExtension(path, ".prefab");
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) File.Copy(prefabPath, prefabPath + ".before-pixelfx-import~", true);
            var go = existing != null ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(Path.GetFileNameWithoutExtension(path), typeof(SpriteRenderer), typeof(PixelFxPlayer));
            try {
                var player = go.GetComponent<PixelFxPlayer>();
                if (player == null) throw new InvalidDataException("Existing prefab is missing PixelFxPlayer; preserve it and choose another export path.");
                player.frames = loaded; player.durations = sheet.frames.Select(f => f.duration / 1000f).ToArray(); player.loop = sheet.meta.pixelfx.loop;
                if (existing == null) go.GetComponent<SpriteRenderer>().sprite = loaded[0];
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            } finally { if (existing != null) PrefabUtility.UnloadPrefabContents(go); else UnityEngine.Object.DestroyImmediate(go); }
            Debug.Log("PixelFX imported " + loaded.Length + " frames: " + prefabPath);
        }
    }
}
