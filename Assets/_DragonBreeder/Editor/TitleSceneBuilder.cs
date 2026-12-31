using System;
using System.IO;
using System.Linq;
using DragonBreeder.Title;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Title.Editor
{
    public static class TitleSceneBuilder
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/Title";
        private const string ScenePath = "Assets/Scenes/Title_Scene.unity";

        [MenuItem("DragonBreeder/Build Title Scene")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("Title_Scene already exists; refusing to replace it.");

            EnsureFolder("Assets/_DragonBreeder/Art/UI/Title");
            foreach (string category in new[] { "Backgrounds", "Characters", "Headers", "Panels", "Buttons", "Cards", "Inputs", "Labels", "Icons", "Arrows", "Plaques", "Bars" })
                EnsureFolder(Art + "/" + category);

            MoveFolder("Assets/_UI_Import/Title", "Backgrounds", "Title_FullBackground_Static.png");
            MoveFolder("Assets/_UI_Import/Title", "Buttons", "Btn_Start_TransparentHitArea.png", "Btn_Settings_TransparentHitArea.png");
            MoveFolder("Assets/_UI_Import/CharacterCreate/Backgrounds", "Backgrounds", "Character_Background.png");
            MoveFolder("Assets/_UI_Import/CharacterCreate/Characters", "Characters", "Character_Warrior.png", "Character_Archer.png", "Character_Mage.png", "Character_Priest.png");
            foreach (string category in new[] { "Headers", "Panels", "Buttons", "Cards", "Inputs", "Labels", "Icons", "Arrows", "Plaques", "Bars" })
            {
                string source = "Assets/_UI_Import/Common/" + category;
                if (!Directory.Exists(source)) continue;
                foreach (string file in Directory.GetFiles(source, "*.png"))
                    Move(source + "/" + Path.GetFileName(file), Art + "/" + category + "/" + Path.GetFileName(file));
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camera.tag = "MainCamera";
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = Color.black;
            camera.transform.position = new Vector3(0, 0, -10);

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var title = Rect("Panel_Title", canvasObject.transform, 540, 960, 1080, 1920);
            Stretch(title);
            ImageAt("Image_Title", title, S("Backgrounds/Title_FullBackground_Static.png"), 540, 960, 1080, 1920);
            var start = ButtonAt("Btn_Start", title, 540, 1605, 520, 185);
            var settings = ButtonAt("Btn_Settings", title, 991, 96, 145, 145);

            var selection = Rect("Panel_CharacterSelect", canvasObject.transform, 540, 960, 1080, 1920);
            Stretch(selection);
            ImageAt("Image_Background", selection, S("Backgrounds/Character_Background.png"), 540, 960, 1080, 1920);
            var characterImage = ImageAt("Image_SelectedCharacter", selection, S("Characters/Character_Warrior.png"), 540, 803, 625, 1111);
            characterImage.preserveAspect = true;
            ImageAt("Header_Title", selection, S("Headers/header_wood_flower.png"), 540, 145, 910, 186);
            TextAt("Text_Header", selection, "캐릭터 선택", 540, 144, 650, 100, 68, Color.white);
            ImageAt("Frame_Class", selection, S("Labels/label_swords.png"), 540, 1213, 504, 112);
            var classLabel = TextAt("Label_Class", selection, "전사", 575, 1214, 335, 90, 52, Color.white);

            var cards = Rect("Panel_CharacterCards", selection, 540, 1406, 1060, 270);
            string[] names = { "Warrior", "Archer", "Mage", "Priest" };
            string[] cardPaths = { "card_warrior_selected.png", "card_archer.png", "card_mage.png", "card_priest.png" };
            var cardButtons = new Button[4];
            var cardImages = new Image[4];
            var selectionFrames = new Image[4];
            var normalCards = new Sprite[4];
            var selectedCards = new Sprite[4];
            var characters = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                var image = ImageAt("Btn_" + names[i], cards, S("Cards/" + cardPaths[i]), 137 + 260 * i, 135, 248, 255);
                image.preserveAspect = true;
                image.raycastTarget = true;
                cardButtons[i] = image.gameObject.AddComponent<Button>();
                cardImages[i] = image;
                var frame = ImageAt("Frame_Selection", image.transform, S("Cards/" + (i == 0 ? "card_empty_normal.png" : "card_empty_selected.png")), 124, 127, 248, 255);
                frame.preserveAspect = true;
                selectionFrames[i] = frame;
                normalCards[i] = S("Cards/" + cardPaths[i]);
                selectedCards[i] = S("Cards/" + (i == 0 ? "card_warrior_selected.png" : cardPaths[i]));
                characters[i] = S("Characters/Character_" + names[i] + ".png");
            }

            var nicknamePanel = Rect("Panel_Nickname", selection, 540, 1733, 900, 330);
            ImageAt("Image_Parchment", nicknamePanel, S("Panels/panel_parchment.png"), 450, 145, 858, 270);
            TextAt("Text_Nickname", nicknamePanel, "닉네임", 450, 76, 390, 60, 42, new Color(0.25f, 0.14f, 0.08f));
            var inputImage = ImageAt("Input_Nickname", nicknamePanel, S("Inputs/input_nickname_active.png"), 315, 174, 520, 107);
            inputImage.raycastTarget = true;
            var input = inputImage.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = inputImage;
            input.characterLimit = 12;
            var inputText = TextAt("Text", inputImage.transform, "", 224, 54, 400, 74, 42, Color.white);
            inputText.alignment = TextAlignmentOptions.Left;
            input.textComponent = inputText;
            var placeholder = TextAt("Placeholder", inputImage.transform, "닉네임 입력", 224, 54, 400, 74, 36, new Color(0.7f, 0.7f, 0.7f));
            placeholder.alignment = TextAlignmentOptions.Left;
            input.placeholder = placeholder;
            var confirmImage = ImageAt("Btn_Confirm", nicknamePanel, S("Buttons/button_blue_normal.png"), 705, 174, 318, 106);
            confirmImage.raycastTarget = true;
            var confirm = confirmImage.gameObject.AddComponent<Button>();
            TextAt("Text_Confirm", confirmImage.transform, "확인", 159, 53, 240, 75, 45, Color.white);

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var controller = canvasObject.AddComponent<TitleSceneController>();
            var so = new SerializedObject(controller);
            Set(so, "titlePanel", title.gameObject);
            Set(so, "characterPanel", selection.gameObject);
            Set(so, "startButton", start);
            Set(so, "settingsButton", settings);
            Set(so, "confirmButton", confirm);
            Set(so, "selectedCharacter", characterImage);
            Set(so, "classLabel", classLabel);
            Set(so, "nicknameInput", input);
            SetArray(so, "characterButtons", cardButtons);
            SetArray(so, "characterCards", cardImages);
            SetArray(so, "selectionFrames", selectionFrames);
            SetArray(so, "normalCards", normalCards);
            SetArray(so, "selectedCards", selectedCards);
            SetArray(so, "characters", characters);
            so.ApplyModifiedPropertiesWithoutUndo();
            selection.gameObject.SetActive(false);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save Title_Scene.");
            var oldScenes = EditorBuildSettings.scenes;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(oldScenes.Where(s => s.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets();
            FitSafeArea();
            AssignKoreanFont();
            Debug.Log("Title_Scene built at " + ScenePath);
        }

        [MenuItem("DragonBreeder/Assign Korean Title Font")]
        public static void AssignKoreanFont()
        {
            const string fontPath = Art + "/Fonts/NotoSansKR.ttf";
            const string assetPath = Art + "/Fonts/NotoSansKR SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) throw new InvalidOperationException("Noto Sans KR font missing.");
            var tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (tmpFont == null)
            {
                tmpFont = TMP_FontAsset.CreateFontAsset(font);
                AssetDatabase.CreateAsset(tmpFont, assetPath);
                foreach (var texture in tmpFont.atlasTextures)
                    if (texture != null) AssetDatabase.AddObjectToAsset(texture, tmpFont);
                if (tmpFont.material != null) AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
                AssetDatabase.SaveAssets();
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                text.font = tmpFont;
                EditorUtility.SetDirty(text);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("DragonBreeder/Repair Title Layout")]
        public static void RepairLayout()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas").transform;
            var title = canvas.Find("Panel_Title");
            var selection = canvas.Find("Panel_CharacterSelect");
            Place(title, "Image_Title", 540, 960);
            Place(title, "Btn_Start", 540, 1605);
            Place(title, "Btn_Settings", 991, 96);
            Place(selection, "Image_Background", 540, 960);
            Place(selection, "Image_SelectedCharacter", 540, 803);
            Place(selection, "Header_Title", 540, 145);
            Place(selection, "Text_Header", 540, 144);
            Place(selection, "Frame_Class", 540, 1213);
            Place(selection, "Label_Class", 575, 1214);
            Place(selection, "Panel_CharacterCards", 540, 1406);
            Place(selection, "Panel_Nickname", 540, 1733);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("DragonBreeder/Fit Title Safe Area")]
        public static void FitSafeArea()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas").transform;
            var title = canvas.Find("Panel_Title");
            var selection = canvas.Find("Panel_CharacterSelect");
            var content = selection.Find("Content") as RectTransform;
            if (content == null)
            {
                content = Rect("Content", selection, 540, 960, 1080, 1920);
                content.SetSiblingIndex(1);
                foreach (Transform child in selection.Cast<Transform>().Where(t => t != content && t.name != "Image_Background").ToArray())
                    child.SetParent(content, false);
                var fitter = content.gameObject.AddComponent<TitleContentFitter>();
                var so = new SerializedObject(fitter);
                so.FindProperty("canvasRect").objectReferenceValue = canvas.GetComponent<RectTransform>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            SetNormalizedAnchor((RectTransform)title.Find("Btn_Start"), 540f / 1080f, 1f - 1605f / 1920f);
            SetNormalizedAnchor((RectTransform)title.Find("Btn_Settings"), 991f / 1080f, 1f - 96f / 1920f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("DragonBreeder/Normalize Title Texture Imports")]
        public static void NormalizeTitleTextureImports()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                ConfigureImporter((TextureImporter)AssetImporter.GetAtPath(path));
            }
            AssetDatabase.SaveAssets();
        }

        private static void SetNormalizedAnchor(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);
            rect.anchoredPosition = Vector2.zero;
        }

        private static void Place(Transform parent, string name, float x, float y)
        {
            var rt = (RectTransform)parent.Find(name);
            rt.anchoredPosition = new Vector2(x - 540, 960 - y);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void MoveFolder(string source, string category, params string[] files)
        {
            foreach (string file in files) Move(source + "/" + file, Art + "/" + category + "/" + file);
        }

        private static void Move(string source, string destination)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(destination) != null) return;
            string error = AssetDatabase.MoveAsset(source, destination);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            ConfigureImporter((TextureImporter)AssetImporter.GetAtPath(destination));
        }

        private static void ConfigureImporter(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.filterMode = FilterMode.Bilinear;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 4096;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        private static Sprite S(string relative)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/" + relative);
            if (sprite == null) throw new InvalidOperationException("Missing sprite: " + relative);
            return sprite;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            var parentRect = parent as RectTransform;
            bool referenceSpace = parent.name == "Canvas" || parent.name == "Panel_Title" || parent.name == "Panel_CharacterSelect";
            float pw = referenceSpace || parentRect == null ? 1080 : parentRect.sizeDelta.x;
            float ph = referenceSpace || parentRect == null ? 1920 : parentRect.sizeDelta.y;
            rt.anchoredPosition = new Vector2(x - pw * 0.5f, ph * 0.5f - y);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Image ImageAt(string name, Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            var rt = Rect(name, parent, x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Button ButtonAt(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = Rect(name, parent, x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(1, 1, 1, 0);
            image.raycastTarget = true;
            var button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            return button;
        }

        private static TextMeshProUGUI TextAt(string name, Transform parent, string value, float x, float y, float w, float h, float size, Color color)
        {
            var rt = Rect(name, parent, x, y, w, h);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static void Set(SerializedObject so, string name, UnityEngine.Object value) => so.FindProperty(name).objectReferenceValue = value;
        private static void SetArray<T>(SerializedObject so, string name, T[] values) where T : UnityEngine.Object
        {
            var property = so.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
