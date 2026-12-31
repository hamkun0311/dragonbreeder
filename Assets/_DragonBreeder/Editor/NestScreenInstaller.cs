using System;
using System.IO;
using System.Linq;
using DragonBreeder.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DragonBreeder.Editor
{
    // Additive installer: never rebuilds or edits the existing forge/character layout.
    public static class NestScreenInstaller
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/";
        private static TMP_Text textSource;
        private static Sprite slot, blueButton, goldButton, goldIcon;
        private static readonly Color Ink = new Color(0.16f, 0.09f, 0.025f);

        [MenuItem("DragonBreeder/UI/Add Nest Screen")]
        public static void Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("Open the current Lobby scene in Edit Mode first.");
            GameObject canvas = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Canvas_Lobby");
            if (canvas == null || canvas.transform.Find("NestScreen") != null || canvas.GetComponent<NestScreenController>() != null)
                throw new InvalidOperationException("Nest already exists, or lobby canvas is missing. No objects changed.");
            var forge = canvas.GetComponent<ForgeScreenController>();
            var character = canvas.GetComponent<CharacterScreenController>();
            if (forge == null || character == null) throw new InvalidOperationException("Missing source controllers.");
            string recovery = "Docs/NestMenu/" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(recovery);
            if (!EditorSceneManager.SaveScene(scene, recovery + "/Lobby_Scene.before.unity", true))
                throw new IOException("Could not preserve the current loaded scene.");

            // Only new Nest textures are imported. Existing UI sprites/materials are untouched.
            foreach (string path in Directory.GetFiles(Art + "Nest", "*.png", SearchOption.AllDirectories))
            {
                string assetPath = path.Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            textSource = forge.screen.transform.Find("ForgeTitle").GetComponent<TMP_Text>();
            slot = forge.emptySlotFrame;
            blueButton = SpriteAt("Common/Buttons/blue_button.png");
            goldButton = SpriteAt("Common/Buttons/gold_button.png");
            goldIcon = forge.screen.transform.Find("Panel_Sell/SellGoldIcon").GetComponent<Image>().sprite;
            var root = new GameObject("NestScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(root, "Add Nest Screen");
            root.transform.SetParent(canvas.transform, false);
            root.transform.localPosition = forge.screen.transform.localPosition;
            root.transform.localRotation = forge.screen.transform.localRotation;
            root.transform.localScale = forge.screen.transform.localScale;
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            Clone(forge.screen.transform.Find("Parchment"), root.transform, "Parchment");
            var breeder = Clone(forge.screen.transform.Find("Blacksmith"), root.transform, "Breeder").GetComponent<Image>();
            breeder.sprite = SpriteAt("Nest/Character/Breeder_standard.png");
            breeder.raycastTarget = false;
            var background = Clone(forge.forgeBackground.transform, forge.forgeBackground.transform.parent, "Nest_Background");
            background.GetComponent<Image>().sprite = SpriteAt("Nest/Background/Background_Nest.png");
            background.GetComponent<Image>().raycastTarget = false;
            background.SetActive(false);

            var controller = Undo.AddComponent<NestScreenController>(canvas);
            controller.screen = root;
            controller.nestBackground = background;
            controller.forge = forge;
            controller.character = character;
            controller.popupSource = character.panel.GetComponentInChildren<DragonSelectionPopup>(true);
            controller.icons = forge.icons;
            controller.gradeFrames = forge.gradeFrames;
            controller.emptyFrame = forge.emptySlotFrame;
            controller.tabSprite = forge.tabSprite;
            controller.selectedTabSprite = forge.selectedTabSprite;
            controller.breederStandard = breeder.sprite;
            controller.breederSuccess = SpriteAt("Nest/Character/Breeder_success.png");
            controller.breederFail = SpriteAt("Nest/Character/Breeder_fail.png");
            controller.tabs = new Button[4];
            string[] sourceTabs = { "tab_enhance", "tab_enchant", "tab_upgrade", "tab_sell" };
            string[] names = { "Growth", "Breed", "Hatch", "Fusion" };
            string[] labels = { "성장", "교배", "부화", "융합" };
            for (int i = 0; i < names.Length; i++)
            {
                var tab = Clone(forge.screen.transform.Find(sourceTabs[i]), root.transform, "Tab_" + names[i]);
                foreach (Transform child in tab.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                controller.tabs[i] = tab.GetComponent<Button>();
                controller.tabs[i].onClick = new Button.ButtonClickedEvent();
                tab.GetComponent<Image>().sprite = i == 0 ? forge.selectedTabSprite : forge.tabSprite;
                if (i == 2) Egg(tab.transform, "Icon", -65, 0, 48, 60);
                else Image(tab.transform, "Icon", i == 0 ? SpriteAt("Common/Items/upgrade.png") :
                    i == 1 ? SpriteAt("Character/Icon/heart.png") : SpriteAt("Common/Items/upgrade.png"), -65, 0, 60, 60);
                Label(tab.transform, "Label", labels[i], 30, 0, 130, 50, 32, Color.white);
            }
            controller.title = Clone(forge.screen.transform.Find("ForgeTitle"), root.transform, "NestTitle").GetComponent<TMP_Text>();
            controller.title.text = "드래곤 성장";
            controller.instruction = Clone(forge.screen.transform.Find("ForgeInstruction") ?? forge.screen.transform.Find("ForgeTitle"), root.transform, "NestInstruction").GetComponent<TMP_Text>();
            controller.instruction.text = "골드를 사용하여 드래곤의 레벨을 올립니다.";
            controller.instruction.enableAutoSizing = true;
            controller.instruction.fontSizeMax = 28;
            controller.instruction.fontSizeMin = 22;
            controller.panels = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                controller.panels[i] = new GameObject("Panel_" + names[i]);
                controller.panels[i].transform.SetParent(root.transform, false);
            }
            Growth(controller.panels[0].transform, forge);
            Pair(controller.panels[1].transform, forge, false);
            Hatching(controller.panels[2].transform, forge);
            Pair(controller.panels[3].transform, forge, true);
            var close = Clone(character.panel.transform.Find("Close"), root.transform, "Close");
            close.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            for (int i = 0; i < 4; i++) controller.panels[i].SetActive(i == 0);
            root.SetActive(false);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log("Nest added using current Forge geometry. Scene has not been saved; verify before saving. Recovery: " + recovery);
        }

        private static void Growth(Transform panel, ForgeScreenController forge)
        {
            Slot(panel, "DragonSlot", -295, -97, 225);
            Label(panel, "DragonName", "드래곤을 선택하세요", 132, -24, 570, 55, 39, Ink, TextAlignmentOptions.Left);
            Label(panel, "DragonElement", "슬롯을 눌러 보유 드래곤 선택", 132, -82, 570, 40, 25, Ink, TextAlignmentOptions.Left);
            Label(panel, "DragonStage", "성장 단계  —", 132, -132, 570, 40, 25, Ink, TextAlignmentOptions.Left);
            Label(panel, "LevelComparison", "Lv. —    »    Lv. —", 120, -210, 580, 55, 36);
            Box(panel, "GrowthProgress", 90, -256, 500, 18, new Color(0.16f, 0.1f, 0.04f));
            Box(panel, "GrowthProgressInset", 90, -256, 492, 10, new Color(0.32f, 0.24f, 0.12f));
            Label(panel, "GrowthProgressLabel", "드래곤 선택 대기", 350, -289, 230, 32, 22);
            Box(panel, "StatPanel", 0, -365, 850, 132, new Color(0.78f, 0.5f, 0.19f, 0.24f));
            Image(panel, "AttackIcon", SpriteAt("Character/Icon/Sword.png"), -360, -335, 46, 46);
            Image(panel, "HpIcon", SpriteAt("Character/Icon/heart.png"), -360, -395, 46, 46);
            Label(panel, "AttackTitle", "공격력", -238, -335, 160, 44, 29);
            Label(panel, "HpTitle", "체력", -238, -395, 160, 44, 29);
            Label(panel, "AttackCurrent", "—", -40, -335, 180, 44, 30);
            Label(panel, "HpCurrent", "—", -40, -395, 180, 44, 30);
            Label(panel, "AttackArrow", "»", 100, -335, 60, 44, 38, new Color(0.69f, 0.35f, 0.06f));
            Label(panel, "HpArrow", "»", 100, -395, 60, 44, 38, new Color(0.69f, 0.35f, 0.06f));
            Label(panel, "AttackNext", "—", 265, -335, 230, 44, 30, new Color(0.1f, 0.43f, 0.12f));
            Label(panel, "HpNext", "—", 265, -395, 230, 44, 30, new Color(0.1f, 0.43f, 0.12f));
            Cost(panel, -478);
            Action(panel, forge, false, "Btn_Grow", "1회 성장");
            Action(panel, forge, true, "Btn_GrowAuto", "연속 성장");
            Label(panel, "Status", "성장 기능 준비 중", 0, -659, 800, 36, 22);
        }

        private static void Pair(Transform panel, ForgeScreenController forge, bool fusion)
        {
            Slot(panel, "PrimarySlot", -225, -76, 190);
            Slot(panel, "SecondarySlot", 225, -76, 190);
            Label(panel, "PrimaryTitle", fusion ? "주 드래곤" : "부모 드래곤 A", -225, 39, 330, 38, 26);
            Label(panel, "SecondaryTitle", fusion ? "보조 드래곤" : "부모 드래곤 B", 225, 39, 330, 38, 26);
            Label(panel, "Plus", "+", 0, -76, 80, 80, 54, new Color(0.66f, 0.32f, 0.05f));
            Box(panel, "Details", 0, -318, 850, 200, new Color(0.78f, 0.5f, 0.19f, 0.2f));
            Label(panel, "DetailTitle", fusion ? "스킬 합집합 미리보기" : "자식 드래곤 예상 정보", 0, -253, 800, 42, 30);
            Label(panel, "Detail", fusion ? "주 드래곤과 보조 드래곤을 선택하세요" : "동일한 등급의 부모 드래곤을 선택하세요", 0, -310, 800, 42, 26);
            Label(panel, "Chance", "성공 확률  —", 0, -370, 800, 42, 26);
            Cost(panel, -478);
            Action(panel, forge, false, "Btn_Execute", fusion ? "융합하기" : "교배 시작", true);
            Label(panel, "Status", fusion ? "융합 기능 준비 중" : "교배 기능 준비 중", 0, -659, 800, 36, 22);
        }

        private static void Hatching(Transform panel, ForgeScreenController forge)
        {
            Image(panel, "EggSlot", slot, 0, -46, 190, 190);
            Egg(panel, "EggPreview", 0, -46, 84, 114);
            Label(panel, "EggSelection", "부화할 알을 선택하세요", 0, -172, 800, 48, 32);
            var clear = Image(panel, "Btn_ClearSelection", SpriteAt("Common/Buttons/red_button.png"), 300, -172, 160, 60);
            clear.raycastTarget = true;
            var clearButton = clear.gameObject.AddComponent<Button>();
            clearButton.targetGraphic = clear;
            clearButton.interactable = false;
            Label(clear.transform, "Label", "해제", 0, 0, 150, 50, 28, Color.white);
            string[] grades = { "D", "C", "B", "A", "S" };
            Label(panel, "EggCollectionTitle", "보유 순정 알", 0, -239, 800, 40, 28);
            for (int i = 0; i < grades.Length; i++)
            {
                GameObject card = Image(panel, "Egg_" + grades[i], forge.gradeFrames[i], -344 + i * 172, -342, 145, 145).gameObject;
                card.GetComponent<Image>().raycastTarget = true;
                card.AddComponent<Button>().targetGraphic = card.GetComponent<Image>();
                Egg(card.transform, "Icon", 0, 6, 45, 62);
                Label(card.transform, "Grade", grades[i], -42, 45, 35, 32, 24, Color.white);
                Label(card.transform, "Count", "0개", 0, -48, 120, 30, 22, Color.white);
            }
            Cost(panel, -478);
            Action(panel, forge, false, "Btn_Execute", "부화 시작", true);
            Label(panel, "Status", "부화 기능 준비 중", 0, -659, 800, 36, 22);
        }

        private static void Cost(Transform panel, float y)
        {
            Box(panel, "CostPanel", 0, y, 850, 76, new Color(0.78f, 0.5f, 0.19f, 0.18f));
            Image(panel, "GoldIcon", goldIcon, -335, y, 55, 55);
            Label(panel, "GoldTitle", "필요 골드", -175, y, 230, 45, 28);
            Label(panel, "GoldValue", "—", 185, y, 300, 45, 34);
        }

        private static void Action(Transform panel, ForgeScreenController forge, bool auto, string name, string title, bool centered = false)
        {
            Transform source = forge.screen.transform.Find("Panel_Enhance/" + (auto ? "Btn_enhance_auto" : "Btn_enhance"));
            GameObject go = Clone(source, panel, name);
            if (centered) go.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, go.GetComponent<RectTransform>().anchoredPosition.y);
            foreach (Transform child in go.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            go.GetComponent<Image>().sprite = auto ? goldButton : blueButton;
            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.interactable = false;
            var colors = button.colors;
            colors.disabledColor = new Color(0.76f, 0.76f, 0.76f, 1);
            button.colors = colors;
            Label(go.transform, "Label", title, 0, 0, 265, 65, 33, Color.white);
        }

        private static void Slot(Transform parent, string name, float x, float y, float size)
        {
            var frame = Image(parent, name, slot, x, y, size, size);
            frame.raycastTarget = true;
            frame.gameObject.AddComponent<Button>().targetGraphic = frame;
            Image(frame.transform, "Icon", null, 0, 0, size * 0.75f, size * 0.75f).enabled = false;
            Label(frame.transform, "Level", "+", 0, -size * 0.3f, size * 0.85f, 42, 30, Color.white);
            Label(frame.transform, "Name", "선택", 0, -size * 0.5f - 25, size + 160, 36, 23);
        }

        private static TMP_Text Label(Transform parent, string name, string value, float x, float y,
            float width, float height, float fontSize, Color? color = null, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            GameObject go = Object.Instantiate(textSource.gameObject, parent, false);
            go.name = name;
            SetRect(go.GetComponent<RectTransform>(), x, y, width, height);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.text = value;
            text.fontSize = fontSize;
            text.enableAutoSizing = false;
            text.color = color ?? Ink;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static Image Image(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            SetRect((RectTransform)go.transform, x, y, w, h);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static void Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            Image image = Image(parent, name, null, x, y, w, h);
            image.color = color;
        }

        private static void Egg(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(NestEggGraphic));
            go.transform.SetParent(parent, false);
            SetRect((RectTransform)go.transform, x, y, w, h);
            var graphic = go.GetComponent<NestEggGraphic>();
            graphic.color = new Color(0.12f, 0.72f, 1);
            graphic.raycastTarget = false;
        }

        private static void SetRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            rect.localScale = Vector3.one;
        }

        private static GameObject Clone(Transform source, Transform parent, string name)
        {
            if (source == null) throw new InvalidOperationException("Missing source for " + name);
            GameObject go = Object.Instantiate(source.gameObject, parent, false);
            go.name = name;
            return go;
        }

        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().FirstOrDefault();
    }
}
