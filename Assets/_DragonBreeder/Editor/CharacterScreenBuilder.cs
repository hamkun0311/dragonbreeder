using System;
using System.Collections.Generic;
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
    public static class CharacterScreenBuilder
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/Character/";
        private const string Output = "Assets/_DragonBreeder/Prefabs/Character/";
        private static TMP_FontAsset font;

        [MenuItem("DragonBreeder/Character/Build Lobby Screen")]
        public static string Build()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Lobby_Scene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject canvas = scene.GetRootGameObjects().First(x => x.name == "Canvas_Lobby");
                if (Find(canvas.transform, "CharacterScreen") != null) return "CharacterScreen already exists";
                if (canvas.transform.childCount != 0)
                    throw new InvalidOperationException(
                        "Lobby_Scene already has a layout. The legacy builder cannot replace it.");
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080, 1920);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_DragonBreeder/Art/UI/Lobby/Fonts/Pretendard-ExtraBold Lobby SDF.asset");
                GameObject lobbyContent = GroupLobbyContent(canvas.transform);
                CharacterScreenController controller = canvas.AddComponent<CharacterScreenController>();
                controller.lobbyContent = lobbyContent;
                controller.lobbyPreview = Find(lobbyContent.transform, "CharacterArea")?.GetComponent<LobbyAnimationPreview>();
                controller.icons = BuildCatalog();
                controller.gradeFrames = new[] { "D", "C", "B", "A", "S" }.Select(x => Sprite(Art + "Slots/slot_" + x + ".png")).ToArray();
                controller.emptySlotFrame = Sprite(Art + "Slots/slot_empty.png");
                controller.currentButton = Sprite(Art + "Buttons/green_button.png");
                controller.ownedButton = Sprite(Art + "Buttons/blue_button.png");
                controller.unownedButton = Sprite(Art + "Buttons/gold_button.png");
                RectTransform root = Rect("CharacterScreen", canvas.transform, 0, 0, 1080, 1920);
                root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
                root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
                root.SetSiblingIndex(Find(canvas.transform, "BottomNavigation").GetSiblingIndex());
                controller.panel = root.gameObject;
                CharacterUiSafeArea safeArea = canvas.AddComponent<CharacterUiSafeArea>();
                safeArea.content = root;
                safeArea.header = Find(canvas.transform, "Header") as RectTransform;
                safeArea.navigation = Find(canvas.transform, "BottomNavigation") as RectTransform;
                Image("Parchment", root, Art + "Panels/parchment_large.png", 540, -975, 1032, 1470);
                Image("TitleWood", root, Art + "Panels/wood_title_flowers.png", 540, -195, 650, 100);
                Label("Title", root, "캐릭터", 540, -195, 430, 80, 56, Color.white);
                Button("Close", root, Art + "Buttons/red_close_small.png", 1000, -185, 85, 84);
                string[] portrait = { "Warrior", "Archer", "Mage", "Priest" };
                for (int i = 0; i < 4; i++)
                {
                    float x = 145 + i * 262;
                    RectTransform card = Button("Card_" + i, root, null, x, -380, 208, 270);
                    card.GetComponent<Image>().color = Color.clear;
                    Image("Portrait", card, "Assets/_DragonBreeder/Art/UI/Lobby/TopBar/Portrait_" + portrait[i] + ".png", 104, -90, 178, 174);
                    Image("StateButton", card, Art + "Buttons/" + (i == 0 ? "green" : "gold") + "_button.png", 104, -230, 198, 64);
                    Label("CardState_" + i, card, i == 0 ? "사용 중" : "가격 미정", 104, -230, 190, 52, 28, Color.white);
                }
                Image("BannerLeft", root, Art + "Decor/blue_banner.png", 350, -585, 80, 146);
                Image("BannerRight", root, Art + "Decor/blue_banner.png", 730, -585, 80, 146);
                Image("Pedestal", root, Art + "Decor/character_pedestal.png", 540, -1025, 475, 185);
                Image("CharacterIdle", root, "Assets/_DragonBreeder/Art/Characters/Warrior/warrior_idle.png", 540, -855, 390, 390).gameObject.AddComponent<Animator>();
                string[] slotNames = { "무기", "투구", "장갑", "신발", "목걸이", "갑옷", "반지", "보조무기" };
                for (int i = 0; i < 8; i++)
                {
                    float x = i < 4 ? 185 : 895;
                    float y = -605 - (i % 4) * 137;
                    RectTransform slot = Button("Equipment_" + i, root, Art + "Slots/slot_empty.png", x, y, 132, 132);
                    Image("EquipmentFrame_" + i, slot, Art + "Slots/slot_empty.png", 66, -66, 132, 132);
                    Image icon = Image("EquipmentIcon_" + i, slot, null, 66, -66, 99, 99).GetComponent<Image>();
                    icon.enabled = false;
                    Label("EquipmentLevel_" + i, slot, "", 104, -23, 50, 36, 29, Color.yellow);
                    Label("SlotName", slot, slotNames[i], 66, -115, 120, 23, 15, Color.white);
                }
                RectTransform stats = Image("Stats", root, Art + "Panels/black_status_.png", 540, -1150, 980, 112);
                stats.GetComponent<Image>().enabled = false;
                Image("StatsLeft", stats, Art + "Panels/black_status_.png", 245, -56, 490, 112);
                Image("StatsRight", stats, Art + "Panels/black_status_.png", 735, -56, 490, 112);
                Label("AttackTitle", stats, "총 공격력", 290, -38, 260, 36, 27, Color.white);
                Label("AttackValue", stats, "—", 290, -79, 260, 46, 40, Color.yellow);
                Label("HpTitle", stats, "최대 체력", 700, -38, 260, 36, 27, Color.white);
                Label("HpValue", stats, "—", 700, -79, 260, 46, 40, Color.yellow);
                Upgrade(root, "Attack", "공격력 강화", Art + "Panels/upgrade_attack.png", 290);
                Upgrade(root, "Hp", "체력 강화", Art + "Panels/upgrade_hp.png", 790);
                Label("DragonTitle", root, "출전 드래곤 (0/3)", 205, -1480, 350, 38, 33, new Color(0.23f, 0.12f, 0.04f));
                for (int i = 0; i < 3; i++)
                {
                    float x = 210 + i * 330;
                    RectTransform slot = Button("Dragon_" + i, root, Art + "Slots/slot_empty.png", x, -1580, 160, 160);
                    Image icon = Image("DragonIcon_" + i, slot, null, 80, -80, 140, 140).GetComponent<Image>(); icon.enabled = false;
                    Label("DragonPlus_" + i, slot, "+", 80, -80, 100, 95, 60, Color.white);
                    RectTransform remove = Button("DragonRemove_" + i, slot, Art + "Buttons/red_close_small.png", 148, -12, 46, 46);
                    remove.gameObject.SetActive(false);
                }
                Popup(root, "EquipmentPopup", "장비 선택");
                Popup(root, "DragonPopup", "드래곤 선택");
                Directory.CreateDirectory(Output);
                // The scene owns live instances. Prefabs provide reusable structures for future screens.
                foreach (string name in new[] { "Card_0", "Equipment_0", "Dragon_0", "UpgradeAttack" })
                {
                    Transform item = Find(root, name);
                    if (item != null) PrefabUtility.SaveAsPrefabAsset(item.gameObject, Output + (name.StartsWith("Card") ? "CharacterCard" : name.StartsWith("Equipment") ? "EquipmentSlot" : name.StartsWith("Dragon") ? "DragonSlot" : "CharacterUpgradePanel") + ".prefab");
                }
                root.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                return "Built CharacterScreen in Lobby_Scene";
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static CharacterUiIconCatalog BuildCatalog()
        {
            Directory.CreateDirectory(Output);
            string path = Output + "CharacterUiIconCatalog.asset";
            CharacterUiIconCatalog catalog = AssetDatabase.LoadAssetAtPath<CharacterUiIconCatalog>(path);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<CharacterUiIconCatalog>(); AssetDatabase.CreateAsset(catalog, path); }
            catalog.equipment = ReadCsv("Data/Equipment_Master.csv", "itemId", "iconId", "Assets/_DragonBreeder/Art/UI/Common/Items/spritesheet_48x48.png");
            catalog.dragons = ReadDragonCsv();
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        public static void RefreshCatalog()
        {
            CharacterUiIconCatalog catalog = BuildCatalog();
            AssetDatabase.SaveAssets();
            int missingEquipment = catalog.equipment.Count(x => x.sprite == null);
            int missingDragons = catalog.dragons.Count(x => x.sprite == null);
            Debug.Log($"Character catalog: {catalog.equipment.Length} equipment, {catalog.dragons.Length} dragons; missing sprites: {missingEquipment}, {missingDragons}");
        }

        public static void RefreshSceneReferences()
        {
            BlockLegacyLayoutMutation();
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Lobby_Scene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject canvas = scene.GetRootGameObjects().First(x => x.name == "Canvas_Lobby");
                CharacterScreenController controller = canvas.GetComponent<CharacterScreenController>();
                controller.lobbyContent = GroupLobbyContent(canvas.transform);
                controller.lobbyPreview = Find(controller.lobbyContent.transform, "CharacterArea")?.GetComponent<LobbyAnimationPreview>();
                GameObject characterIdle = Find(canvas.transform, "CharacterIdle")?.gameObject;
                if (characterIdle != null && characterIdle.GetComponent<Animator>() == null)
                    characterIdle.AddComponent<Animator>();
                CharacterUiSafeArea safeArea = canvas.GetComponent<CharacterUiSafeArea>();
                if (safeArea == null) safeArea = canvas.AddComponent<CharacterUiSafeArea>();
                safeArea.content = controller.panel.transform as RectTransform;
                safeArea.header = Find(canvas.transform, "Header") as RectTransform;
                safeArea.navigation = Find(canvas.transform, "BottomNavigation") as RectTransform;
                controller.icons = BuildCatalog();
                controller.emptySlotFrame = Sprite(Art + "Slots/slot_empty.png");
                for (int i = 0; i < 8; i++)
                {
                    Image frame = Find(canvas.transform, "EquipmentFrame_" + i)?.GetComponent<Image>();
                    if (frame != null) frame.sprite = controller.emptySlotFrame;
                }
                controller.currentButton = Sprite(Art + "Buttons/green_button.png");
                controller.ownedButton = Sprite(Art + "Buttons/blue_button.png");
                controller.unownedButton = Sprite(Art + "Buttons/gold_button.png");
                EditorUtility.SetDirty(controller);
                EditorUtility.SetDirty(safeArea);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        public static void PreparePreview()
        {
            BlockLegacyLayoutMutation();
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Lobby_Scene.unity", OpenSceneMode.Additive);
            foreach (Scene loaded in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt))
            {
                if (loaded == scene) continue;
                foreach (GameObject root in loaded.GetRootGameObjects())
                    if (root.name == "Canvas" || root.name == "Main Camera" || root.name == "EventSystem") root.SetActive(false);
            }
            SceneManager.SetActiveScene(scene);
            GameObject canvas = scene.GetRootGameObjects().First(x => x.name == "Canvas_Lobby");
            CharacterScreenController controller = canvas.GetComponent<CharacterScreenController>();
            controller.panel.SetActive(true);
            if (controller.lobbyContent != null) controller.lobbyContent.SetActive(false);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        public static void RestorePreview()
        {
            BlockLegacyLayoutMutation();
            Scene lobby = SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
            if (lobby.IsValid() && lobby.isLoaded) EditorSceneManager.CloseScene(lobby, true);
            foreach (Scene loaded in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt))
            {
                foreach (GameObject root in loaded.GetRootGameObjects())
                    if (root.name == "Canvas" || root.name == "Main Camera" || root.name == "EventSystem") root.SetActive(true);
                SceneManager.SetActiveScene(loaded);
            }
        }

        public static void ConfigurePixelArt()
        {
            string[] roots = { Art, "Assets/_DragonBreeder/Art/UI/Common/Items/", "Assets/_DragonBreeder/Art/Characters/" };
            foreach (string root in roots)
            foreach (string file in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.filterMode == FilterMode.Point && !importer.mipmapEnabled) continue;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        private static CharacterUiIconCatalog.Entry[] ReadCsv(string path, string idColumn, string iconColumn, string sheet)
        {
            string[] rows = File.ReadAllLines(path);
            string[] head = rows[0].Split(',');
            int idIndex = Array.IndexOf(head, idColumn), iconIndex = Array.IndexOf(head, iconColumn);
            var result = new Dictionary<string, CharacterUiIconCatalog.Entry>();
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().ToArray();
            foreach (string row in rows.Skip(1))
            {
                string[] values = row.Split(',');
                if (values.Length <= Math.Max(idIndex, iconIndex)) continue;
                string id = values[idIndex], iconId = values[iconIndex];
                if (!result.ContainsKey(id)) result.Add(id, new CharacterUiIconCatalog.Entry { id = id, iconId = iconId, sprite = sprites.FirstOrDefault(x => x.name == iconId) });
            }
            return result.Values.ToArray();
        }

        private static CharacterUiIconCatalog.Entry[] ReadDragonCsv()
        {
            string[] rows = File.ReadAllLines("Data/Dragon_Master.csv");
            string[] head = rows[0].Split(',');
            int element = Array.IndexOf(head, "element"), stage = Array.IndexOf(head, "stage"), icon = Array.IndexOf(head, "iconId");
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/_DragonBreeder/Art/UI/Common/Items/dragon_slot_sheet.png").OfType<Sprite>().ToArray();
            return rows.Skip(1).Select(row => row.Split(',')).Where(values => values.Length > icon)
                .Select(values => new CharacterUiIconCatalog.Entry
                {
                    id = values[element] + "_" + values[stage],
                    iconId = values[icon],
                    sprite = sprites.FirstOrDefault(x => x.name == values[icon])
                }).ToArray();
        }

        private static void Upgrade(Transform root, string kind, string title, string art, float x)
        {
            RectTransform panel = Image("Upgrade" + kind, root, art, x, -1339, 475, 235);
            Label("Title", panel, title, 232, -38, 260, 42, 34, Color.black);
            Label(kind + "Level", panel, "Lv. 0  ▶  Lv. 1", 245, -95, 345, 36, 26, Color.black);
            Label(kind + "Gain", panel, "—  ▶  —", 245, -146, 310, 36, 26, Color.black);
            Label(kind + "Cost", panel, "—", 115, -215, 130, 40, 30, Color.black);
            Button("UpgradeButton", panel, Art + "Buttons/blue_button.png", 337, -200, 205, 62);
            Label("ButtonText", panel, "강화", 337, -200, 170, 52, 32, Color.white);
        }

        private static void Popup(Transform root, string name, string title)
        {
            RectTransform popup = Rect(name, root, 540, -950, 760, 560);
            Image("Background", popup, Art + "Panels/parchment_large.png", 380, -280, 760, 560);
            Label("Title", popup, title, 380, -95, 550, 72, 42, Color.black);
            Label("EmptyMessage", popup, "선택 가능한 항목이 없습니다", 380, -275, 600, 60, 30, Color.black);
            Button("Close", popup, Art + "Buttons/red_close_small.png", 702, -50, 72, 72);
            popup.gameObject.SetActive(false);
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            RectTransform rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static RectTransform Image(string name, Transform parent, string path, float x, float y, float width, float height)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>(); image.sprite = Sprite(path); image.preserveAspect = true;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Button(string name, Transform parent, string path, float x, float y, float width, float height)
        {
            RectTransform rect = Image(name, parent, path, x, y, width, height);
            rect.GetComponent<Image>().raycastTarget = true;
            rect.gameObject.AddComponent<Button>(); return rect;
        }

        private static RectTransform Label(string name, Transform parent, string text, float x, float y, float width, float height, float size, Color color)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.fontSize = size; label.text = text; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            return rect;
        }

        private static Sprite Sprite(string path) => string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        private static GameObject GroupLobbyContent(Transform canvas)
        {
            Transform existing = Find(canvas, "LobbyContent");
            if (existing != null) return existing.gameObject;
            string[] names = { "CharacterArea", "GameMode", "LeftMenu", "RightMenu" };
            Transform[] items = names.Select(name => Find(canvas, name)).Where(item => item != null).OrderBy(item => item.GetSiblingIndex()).ToArray();
            if (items.Length != names.Length || items.Any(item => item.parent != canvas))
                throw new InvalidOperationException("Lobby content hierarchy is not in the expected state.");
            int firstIndex = items[0].GetSiblingIndex();
            RectTransform group = Rect("LobbyContent", canvas, 0, 0, 1080, 1920);
            group.anchorMin = Vector2.zero;
            group.anchorMax = Vector2.one;
            group.offsetMin = Vector2.zero;
            group.offsetMax = Vector2.zero;
            group.SetSiblingIndex(firstIndex);
            foreach (Transform item in items) item.SetParent(group, false);
            return group.gameObject;
        }
        private static void Move(Transform item, float x, float y, float width, float height)
        {
            if (item is not RectTransform rect) return;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
        private static void BlockLegacyLayoutMutation()
        {
            throw new InvalidOperationException(
                "This legacy editor action can overwrite or discard the saved Lobby_Scene UI. Edit the existing scene instead.");
        }

        private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
    }
}
