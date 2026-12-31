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
    // Additive authoring only: reads current UI sources and creates new objects.
    public static class CollectionScreenInstaller
    {
        private const string Art = "Assets/_DragonBreeder/Art/UI/";
        private const string Folder = "Assets/_DragonBreeder/Prefabs/Collection";
        private const string Recovery = "Docs/CollectionMenu/20261024_Implementation";
        private static TMP_Text fontSource;
        private static readonly Color Ink = new Color(.19f, .105f, .035f);

        [MenuItem("DragonBreeder/UI/Add Collection Screen")]
        public static void Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("Use the loaded Lobby scene in Edit Mode.");
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            if (canvas.GetComponent<CollectionScreenController>() != null || canvas.transform.Find("CollectionScreen") != null || Directory.Exists(Folder))
                throw new InvalidOperationException("Collection already exists; existing UI was not rebuilt.");
            if (!File.Exists(Recovery + "/Lobby.loaded.before.unity.snapshot")) throw new IOException("Back up the loaded scene first.");
            var forge = canvas.GetComponent<ForgeScreenController>();
            var research = canvas.GetComponent<ResearchScreenController>();
            fontSource = research.cardPrefab.title;
            foreach (string file in Directory.GetFiles(Art + "Collection", "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (File.Exists(path + ".meta")) File.Copy(path + ".meta", Recovery + "/" + Path.GetFileName(path) + ".meta.snapshot", true);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var rows = File.ReadAllLines("Data/Dragon_Master.csv").Skip(1).Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split(',')).ToArray();
            if (rows.Length != 33) throw new InvalidDataException("Expected the 33 canonical forms.");
            var catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
            catalog.entries = rows.Select(fields => {
                string species = DragonBreeder.Backend.DragonCodexHistory.CanonicalSpecies(fields[1]);
                var thumbnail = forge.icons.Dragon(species + "_" + fields[3]);
                if (thumbnail == null && species == "lightning") thumbnail = forge.icons.Dragon("thunder_" + fields[3]);
                if (thumbnail == null) throw new InvalidDataException("Missing thumbnail: " + fields[0]);
                return new CollectionEntry { id = fields[0], species = species, stage = fields[3], displayName = fields[5],
                    number = int.Parse(fields[9]), thumbnail = thumbnail, illustration = null };
            }).OrderBy(e => e.number).ToArray();
            AssetDatabase.CreateAsset(catalog, Folder + "/CollectionCatalog.asset");
            var template = BuildCard();
            var cardPrefab = PrefabUtility.SaveAsPrefabAsset(template.gameObject, Folder + "/CollectionDragonCard.prefab");
            Object.DestroyImmediate(template.gameObject);

            var root = new GameObject("CollectionScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(root, "Add Collection Screen"); root.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)root.transform; Stretch(rect);
            Image(root.transform, "Collector", SpriteAt("Collection/Character/Collecter.png"), 0, 540, 540, 540);
            Clone(research.screen.transform.Find("Parchment"), root.transform, "Parchment").GetComponent<Image>().raycastTarget = false;
            var bg = Clone(forge.forgeBackground.transform, forge.forgeBackground.transform.parent, "Collection_Background");
            bg.GetComponent<Image>().sprite = SpriteAt("Collection/Background/Background.png"); bg.GetComponent<Image>().raycastTarget = false; bg.SetActive(false);
            var controller = Undo.AddComponent<CollectionScreenController>(canvas);
            controller.screen = root; controller.collectionBackground = bg; controller.forge = forge; controller.research = research;
            controller.character = canvas.GetComponent<CharacterScreenController>(); controller.nest = canvas.GetComponent<NestScreenController>(); controller.quest = canvas.GetComponent<QuestScreenController>();
            controller.catalog = catalog; controller.cardPrefab = cardPrefab.GetComponent<CollectionCardView>();
            Label(root.transform, "Title", "드래곤 도감", 0, 195, 680, 60, 43);
            Label(root.transform, "Instruction", "드래곤의 모습을 모아 도감을 완성하세요.", 0, 130, 860, 42, 25);
            controller.progressLabel = Label(root.transform, "CollectionProgress", "발견 0 / 33", 0, 74, 800, 36, 27);
            var viewport = Rect(root.transform, "ScrollViewport", 0, -300, 900, 650);
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = new Color(1, 1, 1, .01f); hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Content", 0, 0, 0, 0);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(210, 205); grid.spacing = new Vector2(12, 12); grid.padding = new RectOffset(12, 12, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.content = content; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
            controller.content = content; controller.scroll = scroll;
            foreach (var entry in catalog.entries)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, content); go.name = entry.id;
                go.GetComponent<CollectionCardView>().Render(entry, false);
            }
            Label(root.transform, "Hint", "획득한 드래곤을 눌러 크게 감상하세요.", 0, -660, 850, 32, 23);
            var close = Clone(research.screen.transform.Find("Close"), root.transform, "Close");
            close.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            var viewerTemplate = BuildViewer(research.screen.transform.Find("Close"));
            var viewerPrefab = PrefabUtility.SaveAsPrefabAsset(viewerTemplate.gameObject, Folder + "/CollectionIllustrationViewer.prefab");
            Object.DestroyImmediate(viewerTemplate.gameObject);
            var viewerInstance = (GameObject)PrefabUtility.InstantiatePrefab(viewerPrefab, root.transform);
            viewerInstance.name = "IllustrationViewer"; Stretch(viewerInstance.GetComponent<RectTransform>()); viewerInstance.SetActive(false);
            viewerInstance.GetComponent<Canvas>().overrideSorting = true; viewerInstance.GetComponent<Canvas>().sortingOrder = 500;
            controller.viewer = viewerInstance.GetComponent<CollectionIllustrationView>();
            var nav = canvas.transform.Find("BottomNavigation/HitboxContainer/Btn_Bestiary");
            controller.navigationSelection = Image(nav, "CollectionSelected", SpriteAt("Lobby/StatusIcons/Icon_Check.png"), 52, 40, 26, 26).gameObject;
            controller.navigationSelection.SetActive(false);
            root.SetActive(false); EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets(); Selection.activeGameObject = root;
        }

        private static CollectionCardView BuildCard()
        {
            var image = Image(null, "CollectionDragonCard", SpriteAt("Character/Panels/parchment_large.png"), 0, 0, 210, 205);
            image.type = UnityEngine.UI.Image.Type.Sliced; image.preserveAspect = false; image.pixelsPerUnitMultiplier = 5; image.raycastTarget = true;
            var card = image.gameObject.AddComponent<CollectionCardView>(); card.button = image.gameObject.AddComponent<Button>();
            card.button.transition = Selectable.Transition.None; // Keep silhouette and parchment colors unchanged when locked.
            card.portrait = Image(image.transform, "Portrait", null, 0, 28, 136, 136);
            card.numberLabel = Label(image.transform, "Number", "No.001", 0, -52, 194, 25, 21);
            card.nameLabel = Label(image.transform, "Name", "???", 0, -80, 194, 27, 23);
            card.numberLabel.color = card.nameLabel.color = Color.black;
            return card;
        }

        private static CollectionIllustrationView BuildViewer(Transform closeSource)
        {
            var root = new GameObject("CollectionIllustrationViewer", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            Stretch((RectTransform)root.transform);
            var canvas = root.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = 500;
            var canvasSettings = new SerializedObject(canvas);
            canvasSettings.FindProperty("m_OverrideSorting").boolValue = true;
            canvasSettings.FindProperty("m_SortingOrder").intValue = 500;
            canvasSettings.ApplyModifiedPropertiesWithoutUndo();
            var backdrop = Image(root.transform, "Backdrop", null, 0, 0, 1080, 1920); Stretch(backdrop.rectTransform);
            backdrop.color = Color.black; backdrop.raycastTarget = true;
            var view = root.AddComponent<CollectionIllustrationView>();
            view.illustration = Image(root.transform, "Illustration", null, 0, 0, 980, 1560);
            var art = view.illustration.rectTransform; Stretch(art); art.offsetMin = new Vector2(50, 150); art.offsetMax = new Vector2(-50, -160);
            view.illustration.gameObject.SetActive(false);
            var placeholder = Rect(root.transform, "Placeholder", 0, 0, 800, 800); view.placeholder = placeholder.gameObject;
            view.placeholderPortrait = Image(placeholder, "DragonThumbnail", null, 0, 100, 340, 340);
            Label(placeholder, "PendingArt", "일러스트 준비 중", 0, -180, 760, 60, 36, Color.white);
            view.heading = Label(root.transform, "Heading", "", 0, 0, 920, 65, 34, Color.white);
            var heading = view.heading.rectTransform; heading.anchorMin = heading.anchorMax = new Vector2(.5f, 0); heading.anchoredPosition = new Vector2(0, 100);
            var close = Clone(closeSource, root.transform, "Close"); var cr = close.GetComponent<RectTransform>();
            cr.anchorMin = cr.anchorMax = cr.pivot = Vector2.one; cr.sizeDelta = new Vector2(85, 85); cr.anchoredPosition = new Vector2(-52, -100);
            view.closeButton = close.GetComponent<Button>(); view.closeButton.onClick = new Button.ButtonClickedEvent();
            return view;
        }

        private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; rect.pivot = Vector2.one * .5f; }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r;
        }
        private static Image Image(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        { var r = Rect(parent, name, x, y, w, h); var image = r.gameObject.AddComponent<Image>(); image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; return image; }
        private static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color? color = null)
        {
            var r = Rect(parent, name, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = fontSource.font; t.fontSharedMaterial = fontSource.fontSharedMaterial;
            t.text = value; t.color = color ?? Ink; t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMin = size - 3; t.fontSizeMax = size;
            t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.richText = false; return t;
        }
        private static GameObject Clone(Transform source, Transform parent, string name)
        { var go = Object.Instantiate(source.gameObject, parent, false); go.name = name; return go; }
        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().FirstOrDefault();
    }
}
