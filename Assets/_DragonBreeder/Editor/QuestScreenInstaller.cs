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
    // Creates only new objects. Current Forge/Nest geometry is read, never rebuilt.
    public static class QuestScreenInstaller
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/";
        public const string SlotPrefabPath = "Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab";
        private static TMP_Text source;
        private static Material whiteMaterial;
        private static Sprite blue, yellow, slot, parchment, lockSprite;
        private static readonly Color Ink = new Color(0.19f, 0.105f, 0.035f);

        [MenuItem("DragonBreeder/UI/Add Quest Screen")]
        public static void Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("Use the current loaded Lobby scene in Edit Mode.");
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            if (canvas.GetComponent<QuestScreenController>() != null || canvas.transform.Find("QuestScreen") != null || File.Exists(SlotPrefabPath))
                throw new InvalidOperationException("Quest UI already exists. No existing layout was changed.");
            var forge = canvas.GetComponent<ForgeScreenController>();
            var character = canvas.GetComponent<CharacterScreenController>();
            var nest = canvas.GetComponent<NestScreenController>();
            if (forge == null || character == null || nest == null) throw new InvalidOperationException("Missing UI sources.");
            string recovery = "Docs/QuestMenu/" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(recovery);
            if (!EditorSceneManager.SaveScene(scene, recovery + "/Lobby.loaded.before.unity", true))
                throw new IOException("Scene backup failed.");
            foreach (string file in Directory.GetFiles(Art + "Quest", "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            source = forge.screen.transform.Find("ForgeTitle").GetComponent<TMP_Text>();
            whiteMaterial = forge.screen.transform.Find("Panel_Enhance/Btn_enhance").GetComponentInChildren<TMP_Text>(true).fontSharedMaterial;
            blue = SpriteAt("Common/Buttons/blue_button.png");
            yellow = SpriteAt("Common/Buttons/gold_button.png");
            slot = forge.emptySlotFrame;
            parchment = forge.screen.transform.Find("Parchment").GetComponent<Image>().sprite;
            lockSprite = SpriteAt("Lobby/StatusIcons/Icon_Lock_Red.png");
            Directory.CreateDirectory("Assets/_DragonBreeder/Prefabs/Quest");
            AssetDatabase.Refresh();
            var slotTemplate = BuildSlot();
            var prefab = PrefabUtility.SaveAsPrefabAsset(slotTemplate.gameObject, SlotPrefabPath);
            Object.DestroyImmediate(slotTemplate.gameObject);

            var root = new GameObject("QuestScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(root, "Add Quest Screen");
            root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = rr.offsetMax = Vector2.zero;
            root.transform.localPosition = forge.screen.transform.localPosition;
            root.transform.localRotation = forge.screen.transform.localRotation;
            root.transform.localScale = forge.screen.transform.localScale;
            Clone(forge.screen.transform.Find("Parchment"), root.transform, "Parchment");
            var master = Clone(forge.screen.transform.Find("Blacksmith"), root.transform, "QuestMaster").GetComponent<Image>();
            master.sprite = SpriteAt("Quest/Character/master.png"); master.raycastTarget = false;
            var bg = Clone(forge.forgeBackground.transform, forge.forgeBackground.transform.parent, "Quest_Background");
            Undo.RegisterCreatedObjectUndo(bg, "Add Quest Background");
            bg.GetComponent<Image>().sprite = SpriteAt("Quest/Backgorund/Background_Quest.png");
            bg.GetComponent<Image>().raycastTarget = false; bg.SetActive(false);
            var controller = Undo.AddComponent<QuestScreenController>(canvas);
            controller.screen = root; controller.questBackground = bg;
            controller.forge = forge; controller.character = character; controller.nest = nest;
            controller.popupSource = character.panel.GetComponentInChildren<DragonSelectionPopup>(true);
            controller.icons = forge.icons; controller.emptyFrame = slot; controller.gradeFrames = forge.gradeFrames;
            Label(root.transform, "QuestTitle", "퀘스트", 0, 195, 760, 60, 43);
            Label(root.transform, "QuestInstruction", "드래곤을 파견해 골드를 획득하세요!\n등급과 레벨에 따라 생산량이 증가합니다.", 0, 130, 860, 66, 25);
            controller.totalLabel = Label(root.transform, "TotalGold", "누적 골드  0 G", 0, 76, 800, 32, 27);
            controller.claimAllButton = Button(root.transform, "ClaimAll", "전체 획득", -205, 18, 350, 50, blue, 26);
            controller.adAllButton = Button(root.transform, "AdAll", "전체 광고 +50%", 205, 18, 350, 50, yellow, 26);
            controller.slots = new QuestSlotView[6];
            for (int i = 0; i < 6; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.name = "DispatchSlot_" + (i + 1);
                Rect((RectTransform)go.transform, (i % 3 - 1) * 300, i < 3 ? -174 : -504, 282, 320);
                controller.slots[i] = go.GetComponent<QuestSlotView>();
                controller.slots[i].Render(i, new DragonBreeder.Backend.DragonBreederQuestSlot { index = i, unlocked = i == 0 }, null, controller, false, false, false);
            }
            controller.statusLabel = Label(root.transform, "Status", "", 0, -684, 850, 28, 20);
            var close = Clone(forge.screen.transform.Find("Close"), root.transform, "Close");
            close.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            BuildDetail(controller, root.transform, forge);
            root.SetActive(false);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log("Quest UI added. Existing objects preserved; scene is not saved yet. Backup: " + recovery);
        }

        private static QuestSlotView BuildSlot()
        {
            var image = Image(null, "QuestDispatchSlot", SpriteAt("Character/Panels/parchment_large.png"), 0, 0, 282, 320);
            image.type = UnityEngine.UI.Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = 5;
            var view = image.gameObject.AddComponent<QuestSlotView>();
            var root = view.transform;
            view.heading = Label(root, "SlotNumber", "슬롯 1", 0, 128, 240, 28, 22);
            view.frame = Image(root, "DragonSlot", slot, 0, 58, 100, 100);
            view.frame.raycastTarget = true;
            view.selectButton = view.frame.gameObject.AddComponent<Button>();
            view.portrait = Image(view.frame.transform, "Portrait", null, 0, 0, 86, 86);
            view.dragonInfo = Label(root, "DragonInfo", "드래곤 배치", 0, -10, 252, 30, 23);
            view.timer = Label(root, "Timer", "00:00:00 / 12:00:00", 0, -40, 250, 28, 19);
            var track = Image(root, "ProgressTrack", null, 0, -62, 238, 13);
            track.color = new Color(0.18f, 0.12f, 0.055f);
            view.progress = Image(track.transform, "Fill", null, 0, 0, 232, 7);
            view.progress.color = new Color(0.20f, 0.75f, 0.08f);
            view.progress.preserveAspect = false;
            view.progress.sprite = Texture2D.whiteTexture != null ? AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd") : null;
            view.progress.type = UnityEngine.UI.Image.Type.Filled;
            view.progress.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal; view.progress.fillOrigin = 0; view.progress.fillAmount = 0;
            view.gold = Label(root, "Gold", "골드 0", 0, -88, 250, 32, 24);
            view.claimButton = Button(root, "Claim", "획득", -63, -129, 122, 52, blue, 25);
            view.adButton = Button(root, "AdClaim", "광고 +50%", 63, -129, 122, 52, yellow, 21);
            var locked = Image(root, "Locked", CardFrame(), 0, 0, 282, 320);
            locked.preserveAspect = false; locked.type = UnityEngine.UI.Image.Type.Sliced; locked.raycastTarget = true;
            view.lockedPanel = locked.gameObject;
            view.lockTitle = Label(locked.transform, "Title", "슬롯 잠김", 0, 110, 240, 38, 26, Color.white);
            Image(locked.transform, "LockIcon", lockSprite, 0, 38, 72, 72);
            Label(locked.transform, "Hint", "순서대로 해금할 수 있습니다", 0, -30, 248, 65, 21, new Color(0.93f, 0.88f, 0.76f));
            view.unlockButton = Button(locked.transform, "Unlock", "", 0, -107, 238, 68, yellow, 23);
            view.unlockCost = view.unlockButton.GetComponentInChildren<TMP_Text>();
            return view;
        }

        private static void BuildDetail(QuestScreenController controller, Transform root, ForgeScreenController forge)
        {
            var panel = new GameObject("SlotDetail", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            Rect((RectTransform)panel.transform, 0, 0, 1080, 1920);
            controller.detailPanel = panel;
            var background = Clone(forge.screen.transform.Find("Parchment"), panel.transform, "Parchment").GetComponent<Image>();
            background.raycastTarget = true;
            controller.detailTitle = Label(panel.transform, "Title", "슬롯 상세", 0, 195, 620, 60, 37);
            Button(panel.transform, "Back", "뒤로", 350, 195, 150, 54, blue, 25);
            controller.detailFrame = Image(panel.transform, "DragonFrame", slot, -265, 35, 180, 180);
            controller.detailPortrait = Image(controller.detailFrame.transform, "Portrait", null, 0, 0, 156, 156);
            controller.detailInfo = Label(panel.transform, "DragonInfo", "드래곤을 선택해 주세요", 100, 35, 490, 180, 29);
            controller.detailGold = Label(panel.transform, "Production", "", 0, -165, 800, 145, 30);
            Button(panel.transform, "Choose", "드래곤 선택 / 교체", -215, -300, 380, 75, blue, 29);
            controller.recallButton = Button(panel.transform, "Recall", "드래곤 회수", 215, -300, 380, 75, yellow, 29);
            controller.assignButton = Button(panel.transform, "Assign", "선택한 드래곤 파견", 0, -395, 810, 78, blue, 31);
            controller.assignLabel = controller.assignButton.GetComponentInChildren<TMP_Text>();
            controller.detailClaimButton = Button(panel.transform, "Claim", "획득", -215, -500, 380, 78, blue, 31);
            controller.detailAdButton = Button(panel.transform, "AdClaim", "광고 +50%", 215, -500, 380, 78, yellow, 31);
            controller.detailStatus = Label(panel.transform, "Notice", "", 0, -610, 820, 90, 24);
            panel.SetActive(false);
        }

        private static Button Button(Transform parent, string name, string text, float x, float y, float w, float h, Sprite sprite, float fontSize)
        {
            var image = Image(parent, name, sprite, x, y, w, h);
            image.preserveAspect = false; image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.85f); button.colors = colors;
            Label(image.transform, "Label", text, 0, 0, w - 12, h - 8, fontSize, Color.white);
            return button;
        }

        private static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false); Rect((RectTransform)go.transform, x, y, w, h);
            var text = go.GetComponent<TMP_Text>(); text.font = source.font;
            text.fontSharedMaterial = color == Color.white ? whiteMaterial : source.fontSharedMaterial;
            text.text = value; text.color = color ?? Ink; text.fontSize = size;
            text.enableAutoSizing = true; text.fontSizeMax = size; text.fontSizeMin = size - 3;
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; text.richText = false;
            return text;
        }

        private static Image Image(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            if (parent != null) go.transform.SetParent(parent, false);
            Rect((RectTransform)go.transform, x, y, w, h);
            var image = go.GetComponent<Image>(); image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        private static void Rect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(w, h);
        }
        private static GameObject Clone(Transform sourceTransform, Transform parent, string name)
        {
            var clone = Object.Instantiate(sourceTransform.gameObject, parent, false); clone.name = name; return clone;
        }
        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().FirstOrDefault();

        public static Sprite CardFrame()
        {
            const string path = "Assets/_DragonBreeder/Prefabs/Quest/QuestCardFrame.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            var original = SpriteAt("Character/Panels/black_status_.png");
            var sprite = Sprite.Create(original.texture, original.rect, Vector2.one * 0.5f, original.pixelsPerUnit,
                0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
            sprite.name = "QuestCardFrame";
            AssetDatabase.CreateAsset(sprite, path);
            return sprite;
        }
    }
}
