using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    public static class LobbyAnimationBuilder
    {
        private const string Characters = "Assets/_DragonBreeder/Art/Characters";
        private const string Dragons = "Assets/_DragonBreeder/Art/Dragons";
        private const string Output = "Assets/_DragonBreeder/Resources/LobbyAnimations";

        [MenuItem("DragonBreeder/Lobby/1. Slice animation sheets")]
        private static void SliceFromMenu() => Debug.Log(Slice());

        public static string Slice()
        {
            string[] files = GetSheets();
            int changed = 0;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            foreach (string path in files)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) throw new Exception("Texture importer missing: " + path);

                Vector2Int size = GetTextureSize(path);
                if (size.x % 128 != 0 || size.y % 128 != 0)
                    throw new Exception("Sheet is not aligned to 128 pixels: " + path);

                int columns = size.x / 128;
                int rows = size.y / 128;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                SpriteRect[] existing = provider.GetSpriteRects();
                if (existing.Length == columns * rows && existing.All(sprite =>
                        sprite.rect.width == 128 && sprite.rect.height == 128 &&
                        sprite.rect.x % 128 == 0 && sprite.rect.y % 128 == 0))
                    continue;

                var sprites = new SpriteRect[columns * rows];
                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int index = row * columns + column;
                    string spriteName = Path.GetFileNameWithoutExtension(path) + "_" + index;
                    sprites[index] = new SpriteRect
                    {
                        name = spriteName,
                        spriteID = existing.FirstOrDefault(sprite => sprite.name == spriteName)?.spriteID ?? GUID.Generate(),
                        rect = new Rect(column * 128, (rows - row - 1) * 128, 128, 128),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f)
                    };
                }

                provider.SetSpriteRects(sprites);
                var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                names.SetNameFileIdPairs(sprites.Select(sprite =>
                    new SpriteNameFileIdPair(sprite.name, sprite.spriteID)).ToList());
                provider.Apply();
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                changed++;
            }

            return "Sliced " + changed + " sheets into 128x128 sprites.";
        }

        [MenuItem("DragonBreeder/Lobby/2. Build animation clips")]
        private static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            int created = 0;
            foreach (string path in GetSheets())
            {
                bool isCharacter = path.StartsWith(Characters + "/", StringComparison.Ordinal);
                string[] parts = path.Split('/');
                string name = Path.GetFileNameWithoutExtension(path);
                string action = name.Substring(name.LastIndexOf('_') + 1);
                string destination;
                if (isCharacter)
                {
                    destination = Output + "/Characters/" + parts[4] + "/" + action + ".anim";
                }
                else
                {
                    string stage = parts[4];
                    string type = name.Substring(0, name.IndexOf("_dragon_", StringComparison.Ordinal));
                    destination = Output + "/Dragons/" + stage + "/" + type + "/" + action + ".anim";
                }

                EnsureFolder(Path.GetDirectoryName(destination).Replace('\\', '/'));
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(sprite => int.Parse(sprite.name.Substring(sprite.name.LastIndexOf('_') + 1))).ToArray();
                Vector2Int size = GetTextureSize(path);
                int expected = size.x * size.y / (128 * 128);
                if (sprites.Length != expected)
                    throw new Exception("Sprite count mismatch in " + path + ": " + sprites.Length + "/" + expected);

                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(destination);
                if (clip == null)
                {
                    clip = new AnimationClip();
                    AssetDatabase.CreateAsset(clip, destination);
                }

                clip.name = action;
                clip.frameRate = 8;
                var frames = new ObjectReferenceKeyframe[sprites.Length];
                for (int i = 0; i < sprites.Length; i++)
                    frames[i] = new ObjectReferenceKeyframe { time = i / 8f, value = sprites[i] };
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite"), frames);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                // Hold the last sprite for one full frame; looping supplies frame zero.
                settings.stopTime = sprites.Length / clip.frameRate;
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
                created++;
            }

            AnimationClip placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(Output + "/Placeholder.anim");
            if (placeholder == null)
            {
                placeholder = new AnimationClip { name = "Placeholder" };
                AssetDatabase.CreateAsset(placeholder, Output + "/Placeholder.anim");
            }

            Sprite first = AssetDatabase.LoadAllAssetsAtPath(Characters + "/Warrior/warrior_idle.png")
                .OfType<Sprite>().First(sprite => sprite.name.EndsWith("_0", StringComparison.Ordinal));
            AnimationUtility.SetObjectReferenceCurve(placeholder,
                EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite"),
                new[] { new ObjectReferenceKeyframe { time = 0f, value = first } });
            EditorUtility.SetDirty(placeholder);

            string controllerPath = Output + "/LobbyIdle.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var state = controller.layers[0].stateMachine.AddState("Idle");
                state.motion = placeholder;
                controller.layers[0].stateMachine.defaultState = state;
            }

            AssetDatabase.SaveAssets();
            return "Built " + created + " animation clips and lobby Animator controller.";
        }

        private static string[] GetSheets() =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { Characters, Dragons })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path).ToArray();

        private static Vector2Int GetTextureSize(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) throw new Exception("Texture missing: " + path);
            return new Vector2Int(texture.width, texture.height);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
