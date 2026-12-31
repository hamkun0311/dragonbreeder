using System;
using System.IO;
using System.Linq;
using DragonBreeder.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    public static class EquipmentSelectionPopupBuilder
    {
        private const string ScenePath = "Assets/Scenes/Lobby_Scene.unity";
        private const string CharacterArt = "Assets/_DragonBreeder/Art/UI/Character/";
        private const string CommonSlots = "Assets/_DragonBreeder/Art/UI/Common/Slots/";
        private const string PrefabPath = "Assets/_DragonBreeder/Prefabs/Character/EquipmentInventoryCell.prefab";
        private static TMP_FontAsset font;

        [MenuItem("DragonBreeder/Character/Build Equipment Selection Popup")]
        public static void Build()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject canvas = scene.GetRootGameObjects().First(x => x.name == "Canvas_Lobby");
                Transform screen = Find(canvas.transform, "CharacterScreen");
                Transform popup = Find(screen, "EquipmentPopup");
                if (popup == null) throw new InvalidOperationException("Existing EquipmentPopup was not found.");
                if (popup.GetComponent<EquipmentSelectionPopup>() != null) return;
                if (popup.childCount != 0)
                    throw new InvalidOperationException(
                        "EquipmentPopup has edited children. The legacy builder cannot replace them.");
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/_DragonBreeder/Art/UI/Lobby/Fonts/Pretendard-ExtraBold Lobby SDF.asset");
                if (font == null) throw new InvalidOperationException("UI font is missing.");
                EquipmentInventoryCellView prefab = CreateCellPrefab();

                for (int i = popup.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(popup.GetChild(i).gameObject);
                RectTransform root = (RectTransform)popup;
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.offsetMin = Vector2.zero;
                root.offsetMax = Vector2.zero;
                root.SetAsLastSibling();

                Image overlay = ImageAt("Dim", root, null, 540, -960, 1080, 1920);
                overlay.color = new Color(0f, 0f, 0f, 0.01f);
                EnsureParchmentSlice();
                Image parchmentImage = ImageAt("Parchment", root, CharacterArt + "Panels/parchment_large.png",
                    540, -1015, 1032, 1760);
                parchmentImage.preserveAspect = false;
                parchmentImage.type = Image.Type.Sliced;
                ImageAt("TitleWood", root, CharacterArt + "Panels/wood_title_flowers.png", 540, -195, 650, 100);
                var view = popup.gameObject.AddComponent<EquipmentSelectionPopup>();
                view.title = TextAt("Title", root, "장비 선택", 540, -195, 500, 76, 54, Color.white);
                Button close = ButtonAt("Close", root, CharacterArt + "Buttons/red_close_small.png", 985, -190, 86, 86);

                ImageAt("SelectedFrame", root, CommonSlots + "slot_empty.png", 185, -400, 210, 210);
                view.selectedFrame = Find(root, "SelectedFrame").GetComponent<Image>();
                view.selectedIcon = ImageAt("SelectedIcon", root, null, 185, -400, 162, 162);
                view.selectedIcon.enabled = false;
                view.itemName = TextAt("ItemName", root, "장비 없음", 604, -328, 550, 55, 34, new Color(0.45f, 0.2f, 0.06f));
                view.gradeLabel = TextAt("Grade", root, "", 396, -387, 130, 46, 26, Color.black);
                view.levelLabel = TextAt("Enhancement", root, "", 580, -387, 220, 46, 26, Color.black);
                view.enhancementLabel = TextAt("Owned", root, "", 805, -387, 150, 46, 25, Color.black);
                TextAt("OptionTitle", root, "옵션 정보", 395, -466, 180, 46, 29, Color.black);
                view.optionsLabel = TextAt("Options", root, "선택 가능한 장비가 없습니다", 627, -592, 620, 206,
                    25, new Color(0.2f, 0.14f, 0.07f));
                view.optionsLabel.alignment = TextAlignmentOptions.TopLeft;
                CreateSideActionButtons(root);
                ImageAt("Divider", root, null, 540, -702, 920, 3).color = new Color(0.5f, 0.31f, 0.11f, 0.5f);

                string[] names = { "무기", "투구", "장갑", "신발", "목걸이", "갑옷", "반지", "보조" };
                view.categoryButtons = new Button[8];
                view.categoryBackgrounds = new Image[8];
                for (int i = 0; i < 8; i++)
                {
                    int x = 113 + i * 117;
                    Button button = ButtonAt("Category_" + i, root, CharacterArt + "Buttons/gold_button.png",
                        x, -766, 112, 64);
                    view.categoryButtons[i] = button;
                    view.categoryBackgrounds[i] = button.GetComponent<Image>();
                    TextAt("Name", button.transform, names[i], 56, -32, 102, 45, 21, Color.white);
                }
                view.sortButton = ButtonAt("Sort", root, CharacterArt + "Buttons/gold_button.png", 175, -854, 215, 62);
                view.sortLabel = TextAt("SortText", view.sortButton.transform, "등급순", 107, -31, 195, 48, 26, Color.white);
                TextAt("InventoryLabel", root, "보유 장비", 575, -853, 350, 50, 28, Color.black);

                RectTransform viewport = Rect("Viewport", root, 540, -1218, 920, 670);
                Image viewportImage = viewport.gameObject.AddComponent<Image>();
                viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
                Mask mask = viewport.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = false;
                RectTransform content = Rect("Content", viewport, 0, 0, 900, 0);
                content.anchorMin = new Vector2(0, 1);
                content.anchorMax = new Vector2(0, 1);
                content.pivot = new Vector2(0, 1);
                content.anchoredPosition = new Vector2(10, 0);
                GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(194, 194);
                grid.spacing = new Vector2(24, 20);
                grid.padding = new RectOffset(25, 0, 10, 12);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 4;
                ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.content = content;
                scroll.horizontal = false;
                scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 40;
                view.content = content;
                view.scroll = scroll;
                view.emptyLabel = TextAt("Empty", viewport, "이 부위에 보유한 장비가 없습니다",
                    460, -230, 800, 70, 30, Color.black);
                view.cellPrefab = prefab;

                view.removeButton = ButtonAt("Remove", root, CharacterArt + "Buttons/red_button.png", 300, -1665, 360, 96);
                TextAt("RemoveText", view.removeButton.transform, "해제", 180, -48, 300, 66, 42, Color.white);
                view.equipButton = ButtonAt("Equip", root, CharacterArt + "Buttons/blue_button.png", 780, -1665, 360, 96);
                view.equipLabel = TextAt("EquipText", view.equipButton.transform, "장착", 180, -48, 300, 66, 42, Color.white);
                TextAt("Unavailable", root, "장착·해제 기능은 아직 연결되지 않았습니다", 540, -1740,
                    680, 40, 20, new Color(0.36f, 0.2f, 0.1f));
                view.equipButton.interactable = false;
                view.removeButton.interactable = false;

                CharacterScreenController controller = canvas.GetComponent<CharacterScreenController>();
                view.icons = controller.icons;
                view.gradeFrames = new[] { "D", "C", "B", "A", "S" }
                    .Select(grade => Sprite(CommonSlots + "slot_" + grade + ".png")).ToArray();
                view.emptyFrame = Sprite(CommonSlots + "slot_empty.png");
                view.bottomNavigation = Find(canvas.transform, "BottomNavigation")?.gameObject;
                view.itemNames = File.ReadAllLines("Data/Equipment_Master.csv").Skip(1)
                    .Select(line => line.Split(','))
                    .Where(row => row.Length > 5)
                    .Select(row => new EquipmentSelectionPopup.ItemName { id = row[5] + "_" + row[2], name = row[3] })
                    .ToArray();
                view.optionNames = File.ReadAllLines("Data/EquipmentOption.csv").Skip(1)
                    .Select(line => line.Split(','))
                    .Where(row => row.Length > 4)
                    .Select(row => new EquipmentSelectionPopup.OptionName { id = row[0], name = row[3], unit = row[4] })
                    .ToArray();
                EditorUtility.SetDirty(view);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        public static void RefineExistingLayout()
        {
            BlockLegacyLayoutMutation();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/_DragonBreeder/Art/UI/Lobby/Fonts/Pretendard-ExtraBold Lobby SDF.asset");
                GameObject canvas = scene.GetRootGameObjects().First(x => x.name == "Canvas_Lobby");
                Transform popup = Find(Find(canvas.transform, "CharacterScreen"), "EquipmentPopup");
                CreateSideActionButtons(popup);
                EnsureParchmentSlice();
                Transform parchment = Find(popup, "Parchment");
                SetRect(parchment, 540, -1015, 1032, 1760);
                if (parchment != null)
                {
                    Image image = parchment.GetComponent<Image>();
                    image.preserveAspect = false;
                    image.type = Image.Type.Sliced;
                }
                SetRect(Find(popup, "Viewport"), 540, -1218, 920, 670);
                SetRect(Find(popup, "Remove"), 300, -1665, 360, 96);
                SetRect(Find(popup, "Equip"), 780, -1665, 360, 96);
                SetRect(Find(popup, "Unavailable"), 540, -1740, 680, 40);
                Image overlay = Find(popup, "Dim")?.GetComponent<Image>();
                if (overlay != null) overlay.color = new Color(0f, 0f, 0f, 0.01f);
                TMP_Text sortText = Find(popup, "SortText")?.GetComponent<TMP_Text>();
                if (sortText != null) sortText.text = "등급순";
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void SetRect(Transform target, float x, float y, float width, float height)
        {
            if (target is not RectTransform rect) return;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void EnsureParchmentSlice()
        {
            string path = CharacterArt + "Panels/parchment_large.png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Parchment importer is missing.");
            if (importer.spriteBorder != Vector4.zero) return;
            importer.spriteBorder = new Vector4(110, 110, 110, 110);
            importer.SaveAndReimport();
        }

        private static void CreateSideActionButtons(Transform popup)
        {
            string[] names = { "강화", "인챈트", "업그레이드" };
            string[] ids = { "EnhanceAction", "EnchantAction", "UpgradeAction" };
            for (int i = 0; i < names.Length; i++)
            {
                if (Find(popup, ids[i]) != null) continue;
                Button button = ButtonAt(ids[i], popup,
                    CharacterArt + "Buttons/" + (i == 0 ? "blue_button.png" : "gold_button.png"),
                    185, -544 - i * 63, 190, 55);
                TextAt("Label", button.transform, names[i], 95, -27, 170, 44, 25, Color.white);
                button.interactable = false;
            }
        }

        private static EquipmentInventoryCellView CreateCellPrefab()
        {
            RectTransform cell = Rect("EquipmentInventoryCell", null, 0, 0, 194, 194);
            Image frame = cell.gameObject.AddComponent<Image>();
            frame.sprite = Sprite(CommonSlots + "slot_empty.png");
            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            Image icon = ImageAt("Icon", cell, null, 97, -97, 158, 158);
            icon.enabled = false;
            TMP_Text level = TextAt("Enhancement", cell, "", 153, -29, 78, 44, 31, Color.yellow);
            Image mark = ImageAt("Selected", cell, CharacterArt + "Buttons/green_button.png", 31, -30, 55, 48);
            TextAt("Check", mark.transform, "✓", 27, -24, 45, 40, 27, Color.white);
            EquipmentInventoryCellView view = cell.gameObject.AddComponent<EquipmentInventoryCellView>();
            view.button = button;
            view.frame = frame;
            view.icon = icon;
            view.enhancement = level;
            view.selectedBadge = mark.gameObject;
            EquipmentInventoryCellView saved = PrefabUtility.SaveAsPrefabAsset(cell.gameObject, PrefabPath)
                .GetComponent<EquipmentInventoryCellView>();
            UnityEngine.Object.DestroyImmediate(cell.gameObject);
            return saved;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            RectTransform rect = obj.GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image ImageAt(string name, Transform parent, string path, float x, float y, float width, float height)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            if (path != null) image.sprite = Sprite(path);
            image.preserveAspect = path != null;
            return image;
        }

        private static Button ButtonAt(string name, Transform parent, string path, float x, float y, float width, float height)
        {
            Image image = ImageAt(name, parent, path, x, y, width, height);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private static TMP_Text TextAt(string name, Transform parent, string value, float x, float y,
            float width, float height, float size, Color color)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.enableAutoSizing = false;
            return text;
        }

        private static Sprite Sprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("Missing UI sprite: " + path);
            return sprite;
        }

        private static void BlockLegacyLayoutMutation()
        {
            throw new InvalidOperationException(
                "This legacy layout action is disabled because it overwrites edited EquipmentPopup positions.");
        }

        private static Transform Find(Transform parent, string name)
        {
            if (parent == null) return null;
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }
    }
}
