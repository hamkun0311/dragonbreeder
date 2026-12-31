using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Title.Editor
{
    // Adjusts the existing Title_Scene. It never rebuilds the canvas or its event wiring.
    public static class TitleSceneVisualPolish
    {
        private const string ScenePath = "Assets/Scenes/Title_Scene.unity";
        private const string FontDir = "Assets/_DragonBreeder/Art/UI/Title/Fonts";
        private const string ArtDir = "Assets/_DragonBreeder/Art/UI/Title";

        [MenuItem("DragonBreeder/Polish Character Select UI")]
        public static void Apply()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new InvalidOperationException("Title_Scene is missing.");

            var font = EnsureFont();
            var light = EnsureMaterial(font, "Pretendard White Outline.mat", new Color32(38, 25, 20, 255), 0.19f);
            var dark = EnsureMaterial(font, "Pretendard Brown.mat", new Color32(45, 27, 17, 255), 0f);
            var blue = EnsureMaterial(font, "Pretendard Blue Outline.mat", new Color32(16, 32, 82, 255), 0.20f);
            EnsureSelectionFrameBorders();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = scene.GetRootGameObjects().Single(go => go.name == "Canvas").transform;
            var selection = Need(canvas, "Panel_CharacterSelect");
            var content = Need(selection, "Content");
            // Image_Background, its sprite, geometry and display settings are intentionally untouched.
            var background = Need(selection, "Image_Background").GetComponent<Image>();
            var backgroundSprite = background.sprite;
            var backgroundRect = ((RectTransform)background.transform).anchoredPosition;
            var backgroundSize = ((RectTransform)background.transform).sizeDelta;
            var backgroundType = background.type;

            var character = Need(content, "Image_SelectedCharacter").GetComponent<Image>();
            var characterSprite = character.sprite;
            Place(character.rectTransform, 540, 620, 560, 996, 1080, 1920);
            character.preserveAspect = true;

            var header = Need(content, "Header_Title").GetComponent<Image>();
            Place(header.rectTransform, 540, 127, 700, 143, 1080, 1920);
            header.preserveAspect = true;
            Style(Need(content, "Text_Header"), font, light,
                "함께할 <color=#FFD54A>모험가</color>를 선택해주세요!", 43,
                new Color32(255, 248, 223, 255), 540, 124, 620, 82, 1080, 1920, 36);

            var plaque = Need(content, "Frame_Class").GetComponent<Image>();
            Place(plaque.rectTransform, 540, 1009, 350, 78, 1080, 1920);
            plaque.preserveAspect = true;
            Style(Need(content, "Label_Class"), font, light, "전사", 48, Color.white,
                558, 1008, 206, 63, 1080, 1920);

            var cards = Need(content, "Panel_CharacterCards");
            Place((RectTransform)cards, 540, 1211, 960, 240, 1080, 1920);
            string[] ids = { "Warrior", "Archer", "Mage", "Priest" };
            string[] names = { "전사", "궁수", "마법사", "사제" };
            for (int i = 0; i < 4; i++)
            {
                var card = Need(cards, "Btn_" + ids[i]).GetComponent<Image>();
                var sprite = card.sprite;
                Place(card.rectTransform, 120 + 240 * i, 120, 210, 217, 960, 240);
                card.preserveAspect = true;
                var frame = Need(card.transform, "Frame_Selection").GetComponent<Image>();
                ConfigureSelectionFrame(frame);
                Style(FindOrCreate(card.transform, "Text_Class"), font, light, names[i], 34,
                    Color.white, 105, 190, 165, 43, 210, 217, 29);
                if (card.sprite != sprite)
                    throw new InvalidOperationException("Card sprite was changed unexpectedly.");
            }

            var nickname = Need(content, "Panel_Nickname");
            Place((RectTransform)nickname, 540, 1584, 1000, 510, 1080, 1920);
            var parchment = Need(nickname, "Image_Parchment").GetComponent<Image>();
            EnsureBorder(ArtDir + "/Panels/panel_parchment.png", new Vector4(110, 105, 110, 105));
            Place(parchment.rectTransform, 500, 255, 1000, 500, 1000, 510);
            parchment.type = Image.Type.Sliced;
            parchment.fillCenter = true;
            Style(Need(nickname, "Text_Nickname"), font, dark, "닉네임을 입력해주세요!", 44,
                new Color32(48, 26, 14, 255), 500, 75, 750, 68, 1000, 510, 39);

            var input = Need(nickname, "Input_Nickname").GetComponent<TMP_InputField>();
            var inputImage = input.GetComponent<Image>();
            EnsureBorder(ArtDir + "/Inputs/input_nickname_active.png", new Vector4(30, 20, 68, 20));
            Place(inputImage.rectTransform, 500, 165, 670, 105, 1000, 510);
            inputImage.type = Image.Type.Sliced;
            inputImage.fillCenter = true;
            var inputText = Need(input.transform, "Text");
            Style(inputText, font, light, "", 42, Color.white,
                287, 52.5f, 490, 78, 670, 105, 36, TextAlignmentOptions.Left);
            var placeholder = Need(input.transform, "Placeholder");
            Style(placeholder, font, dark, "닉네임을 입력하세요", 39,
                new Color32(156, 151, 146, 255), 287, 52.5f, 490, 78, 670, 105, 34,
                TextAlignmentOptions.Left);

            var alert = FindOrCreateImage(nickname, "Icon_NicknameLimit");
            alert.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/Icons/icon_alert.png");
            if (alert.sprite == null) throw new InvalidOperationException("Nickname alert sprite missing.");
            alert.preserveAspect = true;
            alert.raycastTarget = false;
            Place(alert.rectTransform, 250, 247, 42, 42, 1000, 510);
            Style(FindOrCreate(nickname, "Text_NicknameLimit"), font, dark,
                "한글 최대 6글자 / 영문 최대 12글자", 28,
                new Color32(30, 28, 28, 255), 532, 247, 560, 45, 1000, 510, 25);
            Style(FindOrCreate(nickname, "Text_NicknameSuffix"), font, dark,
                "입력하신 닉네임 뒤에 #숫자 5자리가 자동으로 추가됩니다.", 24,
                new Color32(86, 62, 46, 255), 500, 297, 800, 42, 1000, 510, 21);
            Style(FindOrCreate(nickname, "Text_NicknameExample"), font, dark,
                "예시 : 드래곤용사#48291 / DragonKnight#73920", 23,
                new Color32(86, 62, 46, 255), 500, 339, 800, 42, 1000, 510, 20);

            var confirm = Need(nickname, "Btn_Confirm").GetComponent<Image>();
            Place(confirm.rectTransform, 500, 432, 470, 147, 1000, 510);
            confirm.preserveAspect = true;
            Style(Need(confirm.transform, "Text_Confirm"), font, blue, "확인", 56,
                Color.white, 235, 71, 280, 82, 470, 147, 49);

            if (background.sprite != backgroundSprite ||
                ((RectTransform)background.transform).anchoredPosition != backgroundRect ||
                ((RectTransform)background.transform).sizeDelta != backgroundSize ||
                background.type != backgroundType || character.sprite != characterSprite)
                throw new InvalidOperationException("A protected background or character asset changed.");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Title_Scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("Character select visual polish saved; existing controller and buttons were preserved.");
        }

        [MenuItem("DragonBreeder/Fit Character Selection Frames")]
        public static void FitSelectionFrames()
        {
            EnsureSelectionFrameBorders();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = scene.GetRootGameObjects().Single(go => go.name == "Canvas").transform;
            var cards = Need(Need(Need(canvas, "Panel_CharacterSelect"), "Content"), "Panel_CharacterCards");
            foreach (var name in new[] { "Warrior", "Archer", "Mage", "Priest" })
                ConfigureSelectionFrame(Need(Need(cards, "Btn_" + name), "Frame_Selection").GetComponent<Image>());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Title_Scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("Character selection frames fitted to card artwork.");
        }

        private static void EnsureSelectionFrameBorders()
        {
            // Keep the decorated corners and the taller bottom label intact while filling the card.
            var border = new Vector4(32, 60, 32, 32);
            EnsureBorder(ArtDir + "/Cards/card_empty_normal.png", border);
            EnsureBorder(ArtDir + "/Cards/card_empty_selected.png", border);
        }

        private static void ConfigureSelectionFrame(Image frame)
        {
            // The 224x224 PNG has transparent padding; 213x229 aligns its visible rim with
            // the border baked into each 240x248 card without changing the PNG itself.
            Place(frame.rectTransform, 104, 105, 213, 229, 210, 217);
            frame.type = Image.Type.Sliced;
            frame.preserveAspect = false;
            frame.fillCenter = true;
            frame.raycastTarget = false;
        }

        // The capture command scales the current Game View buffer, so configure its real render size first.
        public static void SetReferenceGameView()
        {
            SetGameViewSize(1080, 1920);
        }

        public static void SetTallGameView()
        {
            SetGameViewSize(1080, 2160);
        }

        public static void ValidateSceneReferences()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int images = 0, texts = 0, objects = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
            var characterPanel = root.transform.Find("Panel_CharacterSelect");
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                objects++;
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) != 0)
                    throw new InvalidOperationException("Missing script: " + transform.name);
                var image = transform.GetComponent<Image>();
                if (image != null && characterPanel != null && transform.IsChildOf(characterPanel) && image.sprite == null)
                    throw new InvalidOperationException("Missing character UI sprite: " + transform.name);
                if (image != null) images++;
                var text = transform.GetComponent<TextMeshProUGUI>();
                if (text != null && (text.font == null || text.fontSharedMaterial == null))
                    throw new InvalidOperationException("Missing TMP font or material: " + transform.name);
                if (text != null) texts++;
            }
            }
            Debug.Log("Title_Scene references valid: " + objects + " objects, " + images + " images, " + texts + " TMP texts.");
        }

        private static void SetGameViewSize(int targetWidth, int targetHeight)
        {
            var editorAssembly = typeof(UnityEditor.Editor).Assembly;
            var sizesType = editorAssembly.GetType("UnityEditor.GameViewSizes");
            var sizeType = editorAssembly.GetType("UnityEditor.GameViewSize");
            var sizeKindType = editorAssembly.GetType("UnityEditor.GameViewSizeType");
            var viewType = editorAssembly.GetType("UnityEditor.GameView");
            if (sizesType == null || sizeType == null || sizeKindType == null || viewType == null)
                throw new InvalidOperationException("Unity Game View size API unavailable.");

            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var getGroup = sizesType.GetMethod("GetGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var group = getGroup.Invoke(sizes, new object[] { GameViewSizeGroupType.Android });
            var groupType = group.GetType();
            var total = groupType.GetMethod("GetTotalCount").Invoke(group, null);
            var getSize = groupType.GetMethod("GetGameViewSize");
            int index = -1;
            for (int i = 0; i < (int)total; i++)
            {
                var entry = getSize.Invoke(group, new object[] { i });
                int width = (int)sizeType.GetProperty("width").GetValue(entry);
                int height = (int)sizeType.GetProperty("height").GetValue(entry);
                if (width == targetWidth && height == targetHeight) { index = i; break; }
            }
            if (index < 0)
            {
                var kind = Enum.Parse(sizeKindType, "FixedResolution");
                var newSize = Activator.CreateInstance(sizeType, kind, targetWidth, targetHeight,
                    "DragonBreeder " + targetWidth + "x" + targetHeight);
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
                index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var view = EditorWindow.GetWindow(viewType);
            var selected = viewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (selected == null) throw new InvalidOperationException("Game View size selector unavailable.");
            selected.SetValue(view, index);
            view.Repaint();
            Debug.Log("Game View set to " + targetWidth + "x" + targetHeight + " (index " + index + ").");
        }

        private static TMP_FontAsset EnsureFont()
        {
            string path = FontDir + "/Pretendard-ExtraBold SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            var source = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/Pretendard-ExtraBold.otf");
            if (source == null) throw new InvalidOperationException("Pretendard ExtraBold source font missing.");
            asset = TMP_FontAsset.CreateFontAsset(source);
            if (asset == null) throw new InvalidOperationException("Could not create TMP font asset.");
            AssetDatabase.CreateAsset(asset, path);
            foreach (var texture in asset.atlasTextures)
                if (texture != null) AssetDatabase.AddObjectToAsset(texture, asset);
            if (asset.material != null) AssetDatabase.AddObjectToAsset(asset.material, asset);
            const string required = "함께할모험가를선택해주세요전사궁수마법사제닉네임입력글자영문최대숫자리자동으로추가됩니다예시드래곤용확인DragonKnightabcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#/! :";
            asset.TryAddCharacters(required, out string missing);
            if (!string.IsNullOrEmpty(missing))
                throw new InvalidOperationException("Missing glyphs in Pretendard ExtraBold: " + missing);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static Material EnsureMaterial(TMP_FontAsset font, string file, Color outlineColor, float outlineWidth)
        {
            string path = FontDir + "/" + file;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material) { name = file.Replace(".mat", "") };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_OutlineColor", outlineColor);
            material.SetFloat("_OutlineWidth", outlineWidth);
            if (outlineWidth > 0) material.EnableKeyword("OUTLINE_ON");
            else material.DisableKeyword("OUTLINE_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureBorder(string path, Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Sprite importer missing: " + path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteBorder == border) return;
            settings.spriteBorder = border;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Transform Need(Transform parent, string name) =>
            parent.Find(name) ?? throw new InvalidOperationException("Missing existing UI object: " + parent.name + "/" + name);

        private static Transform FindOrCreate(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found;
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Image FindOrCreateImage(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found.GetComponent<Image>();
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Image>();
        }

        private static void Style(Transform target, TMP_FontAsset font, Material material, string value,
            float size, Color color, float x, float y, float width, float height, float parentWidth,
            float parentHeight, float minSize = 0, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            Place((RectTransform)target, x, y, width, height, parentWidth, parentHeight);
            var text = target.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSharedMaterial = material;
            text.text = value;
            text.color = color;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.fontWeight = FontWeight.Regular; // The face itself is ExtraBold.
            text.alignment = alignment;
            text.enableAutoSizing = minSize > 0;
            if (minSize > 0) { text.fontSizeMin = minSize; text.fontSizeMax = size; }
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.characterSpacing = 0;
            text.lineSpacing = 0;
            text.raycastTarget = false;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height,
            float parentWidth, float parentHeight)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x - parentWidth * 0.5f, parentHeight * 0.5f - y);
        }
    }
}
