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
    // Installs a new screen only. Never invokes the legacy lobby builders.
    public static class ResearchScreenInstaller
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/";
        private const string Folder = "Assets/_DragonBreeder/Prefabs/Laboratory";
        private const string Recovery = "Docs/LaboratoryMenu/20261023_Implementation";
        private static TMP_Text source;
        private static Material whiteMaterial;
        private static Sprite blue, yellow, panel;
        private static readonly Color Ink = new Color(.19f, .105f, .035f);

        [MenuItem("DragonBreeder/UI/Add Research Screen")]
        public static void Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("Use the loaded Lobby scene in Edit Mode.");
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            if (canvas.GetComponent<ResearchScreenController>() != null || canvas.transform.Find("ResearchScreen") != null || Directory.Exists(Folder))
                throw new InvalidOperationException("Research screen already exists. Existing layout was not rebuilt.");
            if (!File.Exists(Recovery + "/Lobby.loaded.before.unity")) throw new IOException("Back up the loaded scene before installing.");
            var forge = canvas.GetComponent<ForgeScreenController>();
            source = forge.screen.transform.Find("ForgeTitle").GetComponent<TMP_Text>();
            whiteMaterial = forge.screen.transform.Find("Panel_Enhance/Btn_enhance").GetComponentInChildren<TMP_Text>(true).fontSharedMaterial;
            blue = SpriteAt("Common/Buttons/blue_button.png"); yellow = SpriteAt("Common/Buttons/gold_button.png");
            panel = QuestScreenInstaller.CardFrame();
            foreach (string file in Directory.GetFiles(Art + "Laboratory", "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (File.Exists(path + ".meta")) File.Copy(path + ".meta", Recovery + "/" + Path.GetFileName(path) + ".meta.snapshot", true);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var catalog = ScriptableObject.CreateInstance<ResearchCatalog>();
            var descriptions = new[] {
                "스킬 쿨타임 가속을 높입니다.", "크리티컬 확률과 크리티컬 데미지를 높입니다.",
                "브리더의 공격력을 높입니다.", "브리더의 공격속도 가속을 높입니다.", "브리더의 체력을 높입니다.", "브리더의 이동속도 가속을 높입니다.",
                "공격 시 화염 데미지를 추가합니다.", "공격 시 적의 이동속도를 낮춥니다.", "공격 시 적의 공격속도를 낮춥니다.",
                "10초마다 화염데미지의 화산폭발을 시전합니다.", "10초마다 번개데미지의 대격변을 시전합니다.", "10초마다 얼음데미지의 얼음폭풍을 시전합니다.",
                "10초마다 아군의 체력을 회복합니다.", "10초마다 범위 피해를 주는 폭죽을 발사합니다.", "아이템 획득 범위를 넓힙니다.",
                "매 초마다 피해를 주는 영혼을 소환합니다.", "브리더가 폭죽을 발사합니다.", "축복받은 망치를 소환합니다.",
                "적 수에 따라 아군 공격력·이동속도·공격속도를 높입니다.", "일정 확률로 적을 멀리 날려버립니다." };
            var rows = File.ReadAllLines("Docs/DragonBreeder_Integrated_GDD_v3.8_Updated.md")
                .Where(line => line.StartsWith("| **") && line.Contains("`book_")).ToArray();
            if (rows.Length != 20) throw new InvalidDataException("Expected 20 scrolls in the source master table.");
            // Reuse existing art as temporary thematic icons until scroll-specific art is supplied.
            var icon = SpriteAt("Lobby/StatusIcons/Icon_Upgrade.png");
            catalog.entries = rows.Select((line, i) => {
                var fields = line.Split('|');
                string Clean(string value) => value.Trim().Replace("**", "").Replace("`", "");
                return new ResearchDefinition { id = Clean(fields[2]), grade = Clean(fields[3]), displayName = Clean(fields[4]), description = descriptions[i], icon = icon };
            }).ToArray();
            AssetDatabase.CreateAsset(catalog, Folder + "/ResearchCatalog.asset");
            var template = BuildCard(forge.emptySlotFrame);
            var prefab = PrefabUtility.SaveAsPrefabAsset(template.gameObject, Folder + "/ResearchScrollCard.prefab");
            Object.DestroyImmediate(template.gameObject);

            var root = new GameObject("ResearchScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(root, "Add Research Screen"); root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            // A new sibling is appended, preserving every existing sibling index.
            Image(root.transform, "Researcher", SpriteAt("Laboratory/Character/Researcher.png"), 0, 530, 540, 540);
            var parchment = Clone(forge.screen.transform.Find("Parchment"), root.transform, "Parchment");
            parchment.GetComponent<Image>().raycastTarget = false;
            var bg = Clone(forge.forgeBackground.transform, forge.forgeBackground.transform.parent, "Research_Background");
            bg.GetComponent<Image>().sprite = SpriteAt("Laboratory/Background/Background.png"); bg.GetComponent<Image>().raycastTarget = false; bg.SetActive(false);
            var c = Undo.AddComponent<ResearchScreenController>(canvas);
            c.screen = root; c.researchBackground = bg; c.forge = forge;
            c.character = canvas.GetComponent<CharacterScreenController>(); c.nest = canvas.GetComponent<NestScreenController>(); c.quest = canvas.GetComponent<QuestScreenController>();
            c.catalog = catalog; c.cardPrefab = prefab.GetComponent<ResearchCardView>(); c.emptyFrame = forge.emptySlotFrame; c.gradeFrames = forge.gradeFrames;
            Label(root.transform, "Title", "연구소", 0, 285, 760, 62, 44);
            Label(root.transform, "Instruction", "스크롤 조각을 모아 영구적인 효과를 연구합니다.", 0, 235, 900, 36, 25);
            var detail = Image(root.transform, "SelectedScrollPanel", SpriteAt("Character/Panels/parchment_large.png"), 0, 65, 910, 280);
            detail.type = UnityEngine.UI.Image.Type.Sliced; detail.preserveAspect = false; detail.pixelsPerUnitMultiplier = 5;
            c.selectedFrame = Image(detail.transform, "Frame", forge.emptySlotFrame, -338, 38, 166, 166);
            c.selectedIcon = Image(c.selectedFrame.transform, "Icon", icon, 0, 0, 116, 116);
            c.nameLabel = Label(detail.transform, "Name", "스크롤 선택", 95, 92, 630, 44, 30);
            c.descriptionLabel = Label(detail.transform, "Description", "", 95, 40, 620, 60, 24);
            c.effectLabel = Label(detail.transform, "Effects", "현재 효과  —     →     다음 효과  —", 95, -16, 620, 46, 24);
            c.fragmentsLabel = Label(detail.transform, "Fragments", "보유 조각  0 / —", -260, -94, 330, 38, 24);
            c.goldLabel = Label(detail.transform, "Gold", "필요 골드  —", 20, -94, 250, 38, 23);
            c.researchButton = Button(detail.transform, "Research", "연구하기", 296, -94, 240, 58, blue, 28);
            c.researchButton.interactable = false;
            c.statusLabel = Label(root.transform, "Status", "연구 정보를 준비 중입니다.", 0, -99, 850, 30, 21);
            c.countLabel = Label(root.transform, "ListTitle", "스크롤 목록 (20)", -235, -141, 420, 38, 28);
            c.sortButton = Button(root.transform, "Sort", "등급순", 323, -141, 230, 48, yellow, 24);
            c.sortLabel = c.sortButton.GetComponentInChildren<TMP_Text>();
            var viewport = Rect(root.transform, "ScrollViewport", 0, -439, 900, 540);
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = new Color(1, 1, 1, .01f); hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Content", 0, 0, 900, 0);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(210, 164); grid.spacing = new Vector2(12, 12); grid.padding = new RectOffset(12, 12, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
            c.content = content; c.scroll = scroll;
            // Author the full list in the scene so it is also editable without entering Play Mode.
            foreach (var d in catalog.entries.OrderByDescending(d => "DCBAS".IndexOf(d.grade, StringComparison.Ordinal)).ThenBy(d => d.id, StringComparer.Ordinal))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, content); go.name = d.id;
                go.GetComponent<ResearchCardView>().Render(d, null, forge.gradeFrames["DCBAS".IndexOf(d.grade, StringComparison.Ordinal)], 0, d.id == catalog.entries[0].id, false);
            }
            // Runtime registers these authored cards instead of creating a duplicate list.
            var close = Clone(forge.screen.transform.Find("Close"), root.transform, "Close");
            close.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            Rect(close.GetComponent<RectTransform>(), 447, 285, 66, 66);
            var nav = canvas.transform.Find("BottomNavigation/HitboxContainer/Btn_Research");
            var marker = Image(nav, "ResearchSelected", SpriteAt("Lobby/StatusIcons/Icon_Check.png"), 52, 40, 26, 26);
            c.navigationSelection = marker.gameObject; marker.gameObject.SetActive(false);
            var initial = catalog.entries.OrderByDescending(d => "DCBAS".IndexOf(d.grade, StringComparison.Ordinal)).ThenBy(d => d.id, StringComparer.Ordinal).First();
            c.nameLabel.text = initial.displayName + "  ·  " + initial.grade + "등급  Lv.—";
            c.descriptionLabel.text = initial.description;
            root.SetActive(false); EditorUtility.SetDirty(c);
            ConfigureSale(canvas);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets(); Selection.activeGameObject = root;
        }

        private static void ConfigureSale(GameObject canvas)
        {
            var sale = canvas.GetComponentInChildren<ForgeSellPanel>(true);
            foreach (var go in new[] { sale.previousPage.gameObject, sale.nextPage.gameObject, sale.pageLabel.gameObject })
            { Undo.RecordObject(go, "Remove sale pagination"); go.SetActive(false); EditorUtility.SetDirty(go); }
            var label = sale.selectPage.GetComponentInChildren<TMP_Text>(true);
            Undo.RecordObject(label, "Update sale selection label"); label.text = "현재 목록 전체 선택"; label.enableAutoSizing = true; label.fontSizeMin = 16; EditorUtility.SetDirty(label);
            // Existing viewport and card geometry remain untouched.
            var scroll = sale.inventory.scroll; Undo.RecordObject(scroll, "Connect continuous sale scroll");
            scroll.content = sale.inventory.content; scroll.viewport = sale.inventory.content.parent.GetComponent<RectTransform>();
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; EditorUtility.SetDirty(scroll);
        }
        private static ResearchCardView BuildCard(Sprite frame)
        {
            var image = Image(null, "ResearchScrollCard", panel, 0, 0, 210, 164);
            image.type = UnityEngine.UI.Image.Type.Sliced; image.preserveAspect = false; image.raycastTarget = true;
            var c = image.gameObject.AddComponent<ResearchCardView>(); c.button = image.gameObject.AddComponent<Button>();
            c.frame = Image(c.transform, "GradeFrame", frame, 0, 32, 88, 88);
            c.icon = Image(c.frame.transform, "Icon", null, 0, 0, 64, 64);
            c.title = Label(c.transform, "Name", "스크롤", 0, -23, 195, 25, 21, Color.white);
            c.level = Label(c.transform, "Level", "Lv.—", 0, -44, 180, 22, 19, Color.white);
            c.fragments = Label(c.transform, "Fragments", "0 / —", 0, -65, 184, 22, 19, Color.white);
            c.selected = Image(c.transform, "Selected", SpriteAt("Lobby/StatusIcons/Icon_Check.png"), -82, 61, 28, 28).gameObject;
            c.available = Image(c.transform, "Available", SpriteAt("Lobby/StatusIcons/Icon_Notification.png"), 81, 61, 28, 28).gameObject;
            c.selected.SetActive(false); c.available.SetActive(false);
            return c;
        }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        { var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false); var r = (RectTransform)go.transform; Rect(r, x, y, w, h); return r; }
        private static void Rect(RectTransform r, float x, float y, float w, float h)
        { r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }
        private static Image Image(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        { var r = Rect(parent, name, x, y, w, h); var i = r.gameObject.AddComponent<Image>(); i.sprite = sprite; i.preserveAspect = true; i.raycastTarget = false; return i; }
        private static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color? color = null)
        {
            var r = Rect(parent, name, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = source.font; t.fontSharedMaterial = color.HasValue ? whiteMaterial : source.fontSharedMaterial;
            t.text = value; t.color = color ?? Ink; t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMin = size - 3; t.fontSizeMax = size;
            t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.richText = false; return t;
        }
        private static Button Button(Transform parent, string name, string value, float x, float y, float w, float h, Sprite sprite, float size)
        { var i = Image(parent, name, sprite, x, y, w, h); i.preserveAspect = false; i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); Label(i.transform, "Label", value, 0, 0, w - 18, h - 8, size, Color.white); return b; }
        private static GameObject Clone(Transform sourceTransform, Transform parent, string name)
        { var go = Object.Instantiate(sourceTransform.gameObject, parent, false); go.name = name; return go; }
        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().FirstOrDefault();
    }
}
