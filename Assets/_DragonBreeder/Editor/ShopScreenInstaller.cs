using System;
using System.Collections.Generic;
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
    // Adds the shop to the currently loaded scene; never rebuilds existing menus.
    public static class ShopScreenInstaller
    {
        const string Art = "Assets/_DragonBreeder/Art/UI/";
        const string Folder = "Assets/_DragonBreeder/Prefabs/Shop";
        const string Recovery = "Docs/ShopMenu/20261024_Implementation";
        static TMP_Text fontSource;
        static Sprite buttonSprite, gold, ruby;
        static readonly Color Ink = new Color(.19f, .105f, .035f);

        [MenuItem("DragonBreeder/UI/Add Shop Screen")]
        public static void Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity") throw new InvalidOperationException("Loaded Lobby in Edit Mode required.");
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            if (canvas.GetComponent<ShopScreenController>() || canvas.transform.Find("ShopScreen") || Directory.Exists(Folder)) throw new InvalidOperationException("Shop exists; existing UI was not rebuilt.");
            if (!File.Exists(Recovery + "/Lobby.loaded.before.unity.snapshot")) throw new IOException("Back up the loaded scene first.");
            var research = canvas.GetComponent<ResearchScreenController>(); var forge = canvas.GetComponent<ForgeScreenController>();
            fontSource = research.cardPrefab.title; buttonSprite = forge.selectedTabSprite;
            gold = canvas.transform.Find("Header/Currencies/Img_Gold/Image").GetComponent<Image>().sprite;
            ruby = canvas.transform.Find("Header/Currencies/Img_Ruby/Image").GetComponent<Image>().sprite;
            foreach (string file in Directory.GetFiles(Art + "Shop", "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (File.Exists(path + ".meta")) File.Copy(path + ".meta", Recovery + "/" + Path.GetFileName(path) + ".meta.snapshot", true);
                AssetDatabase.ImportAsset(path); var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            }
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var catalog = BuildCatalog(); AssetDatabase.CreateAsset(catalog, Folder + "/ShopCatalog.asset");
            var card = BuildCard(); var cardPrefab = PrefabUtility.SaveAsPrefabAsset(card.gameObject, Folder + "/ShopProductCard.prefab"); Object.DestroyImmediate(card.gameObject);
            var reward = BuildReward(forge.emptySlotFrame); var rewardPrefab = PrefabUtility.SaveAsPrefabAsset(reward.gameObject, Folder + "/ShopRewardCell.prefab"); Object.DestroyImmediate(reward.gameObject);
            var receipt = BuildReceipt(research.screen.transform.Find("Close"), rewardPrefab.GetComponent<ShopRewardCell>(), forge.emptySlotFrame, forge.gradeFrames);
            var receiptPrefab = PrefabUtility.SaveAsPrefabAsset(receipt.gameObject, Folder + "/ShopReceiptView.prefab"); Object.DestroyImmediate(receipt.gameObject);
            var root = Rect(canvas.transform, "ShopScreen", 0, 0, 1080, 1920); Stretch(root); Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Shop Screen");
            Image(root, "Salesclerk", SpriteAt("Shop/Character/Salesclerk.png"), 0, 540, 540, 540);
            Clone(research.screen.transform.Find("Parchment"), root, "Parchment").GetComponent<Image>().raycastTarget = false;
            var bg = Clone(forge.forgeBackground.transform, forge.forgeBackground.transform.parent, "Shop_Background");
            bg.GetComponent<Image>().sprite = SpriteAt("Shop/Background/Background.png"); bg.GetComponent<Image>().raycastTarget = false; bg.SetActive(false);
            var c = Undo.AddComponent<ShopScreenController>(canvas);
            c.screen = root.gameObject; c.shopBackground = bg; c.catalog = catalog; c.cardPrefab = cardPrefab.GetComponent<ShopProductCard>();
            c.contextRoots = new[] { canvas.transform.Find("LobbyContent").gameObject, canvas.GetComponent<CharacterScreenController>().panel, forge.screen,
                canvas.GetComponent<NestScreenController>().screen, canvas.GetComponent<QuestScreenController>().screen, research.screen, canvas.GetComponent<CollectionScreenController>().screen };
            c.tabSprite = forge.tabSprite; c.selectedTabSprite = forge.selectedTabSprite; c.goldIcon = gold; c.rubyIcon = ruby;
            c.tabs = new Button[4]; c.tabImages = new Image[4];
            string[] names = { "만물상자", "복권", "재화", "특별 상품" };
            Sprite[] tabIcons = { Atlas(9, 10), Atlas(3, 17), ruby, Atlas(0, 10) };
            for (int i = 0; i < 4; i++)
            {
                c.tabs[i] = Button(root, "Tab_" + i, names[i], -345 + 230 * i, 280, 230, 78, 23); c.tabImages[i] = c.tabs[i].GetComponent<Image>();
                var label = c.tabs[i].GetComponentInChildren<TMP_Text>().rectTransform; label.anchoredPosition = new Vector2(24, 0); label.sizeDelta = new Vector2(160, 65);
                Image(c.tabs[i].transform, "Icon", tabIcons[i], -77, 0, 45, 45);
            }
            Label(root, "Title", "상점", 0, 195, 680, 60, 43);
            var close = Clone(research.screen.transform.Find("Close"), root, "Close"); close.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            c.sectionLabel = Label(root, "Section", "", 0, 130, 850, 42, 26);
            c.currencySwitch = Rect(root, "CurrencySwitch", 0, 58, 880, 50).gameObject;
            c.goldTab = Button(c.currencySwitch.transform, "Gold", "골드", -215, 0, 400, 50, 26);
            c.rubyTab = Button(c.currencySwitch.transform, "Ruby", "루비", 215, 0, 400, 50, 26);
            c.infoRow = Rect(root, "ProductInfo", 0, 58, 880, 50).gameObject;
            c.infoButton = Button(c.infoRow.transform, "Info", "상품 · 확률 안내", 0, 0, 400, 50, 24);
            var viewport = Rect(root, "ScrollViewport", 0, -294, 900, 612);
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = new Color(1, 1, 1, .01f); viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Content", 0, 0, 0, 0); content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1); content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(10, 10, 10, 10); layout.spacing = 12;
            layout.childControlHeight = layout.childControlWidth = true; layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            c.content = content; c.scroll = viewport.gameObject.AddComponent<ScrollRect>(); c.scroll.content = content; c.scroll.viewport = viewport;
            c.scroll.horizontal = false; c.scroll.movementType = ScrollRect.MovementType.Clamped; c.scroll.scrollSensitivity = 45;
            foreach (var p in catalog.products) { var go = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, content); go.name = p.id; go.GetComponent<ShopProductCard>().Render(p, null, gold, ruby, false); go.SetActive(p.category == ShopCategory.Chest); }
            c.statusLabel = Label(root, "Status", "상품 정보를 준비 중입니다.", -140, -650, 590, 60, 22);
            c.refreshButton = Button(root, "Refresh", "상태 확인", 310, -650, 240, 50, 23);
            var view = (GameObject)PrefabUtility.InstantiatePrefab(receiptPrefab, root); view.name = "Receipt"; Stretch(view.GetComponent<RectTransform>());
            c.receiptView = view.GetComponent<ShopReceiptView>(); view.GetComponent<Canvas>().overrideSorting = true; view.GetComponent<Canvas>().sortingOrder = 600; view.SetActive(false);
            Button(canvas.transform.Find("Header/Currencies/Img_Gold"), "Shop_GoldShortcut", "+", -54, -25, 24, 24, 24);
            Button(canvas.transform.Find("Header/Currencies/Img_Ruby"), "Shop_RubyShortcut", "+", -50, -23, 24, 24, 24);
            c.currencySwitch.SetActive(false); root.gameObject.SetActive(false); EditorUtility.SetDirty(c);
            EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets(); Selection.activeGameObject = root.gameObject;
        }
        static ShopCatalog BuildCatalog()
        {
            var list = new List<ShopProduct>(); var chest = Atlas(9, 10); var ticket = Atlas(3, 17); var gift = Atlas(0, 10);
            Action<string, string, string, ShopCategory, ShopCurrency, long, Sprite, int, bool, bool> add = (id, name, description, category, currency, price, icon, draws, rubyPage, once) => list.Add(new ShopProduct {
                id = id, displayName = name, description = description, category = category, priceCurrency = currency, referencePrice = price,
                referenceCashPrice = currency == ShopCurrency.Cash ? "₩" + price.ToString("N0") : "", icon = icon, drawCount = draws, rubyPage = rubyPage, oneTime = once });
            add("chest_daily", "매일 무료 만물상자", "광고 시청 후 1회 열기 · 하루 1회", ShopCategory.Chest, ShopCurrency.Advertisement, 0, chest, 1, false, false);
            add("chest_one", "고대 유물 만물상자 1회", "장비 · 순정 알 · 광석 · 스크롤 조각", ShopCategory.Chest, ShopCurrency.Ruby, 60, chest, 1, false, false);
            add("chest_eleven", "고대 유물 만물상자 10+1회", "총 11개 획득 · A등급 이상 1개 확정", ShopCategory.Chest, ShopCurrency.Ruby, 500, chest, 11, false, false);
            add("lottery_bronze", "동빛 행운 복권", "최고 15,000 골드 · 긁어서 당첨 확인", ShopCategory.Lottery, ShopCurrency.Gold, 500, ticket, 0, false, false);
            add("lottery_silver", "은빛 대박 복권", "최고 100,000 골드 · 긁어서 당첨 확인", ShopCategory.Lottery, ShopCurrency.Gold, 3000, ticket, 0, false, false);
            add("lottery_gold", "황금 신화 복권", "최고 500,000 골드 · 긁어서 당첨 확인", ShopCategory.Lottery, ShopCurrency.Gold, 15000, ticket, 0, false, false);
            add("gold_ad", "광고 보상 3,000 골드", "하루 3회 · 루비 광고와 횟수 별도", ShopCategory.Currency, ShopCurrency.Advertisement, 0, gold, 0, false, false);
            long[] goldAmounts = { 5000, 15000, 40000, 100000 }; long[] goldCosts = { 20, 50, 100, 200 };
            for (int i = 0; i < 4; i++) add("gold_" + goldAmounts[i], goldAmounts[i].ToString("N0") + " 골드", "루비로 골드 구매", ShopCategory.Currency, ShopCurrency.Ruby, goldCosts[i], gold, 0, false, false);
            add("ruby_ad", "광고 보상 5 루비", "하루 3회 · 골드 광고와 횟수 별도", ShopCategory.Currency, ShopCurrency.Advertisement, 0, ruby, 0, true, false);
            long[] rubyAmounts = { 80, 250, 500, 1200 }; long[] rubyCosts = { 1100, 3300, 5500, 12000 };
            for (int i = 0; i < 4; i++) add("ruby_" + rubyAmounts[i], rubyAmounts[i].ToString("N0") + " 루비", "상품별 첫 구매 시 지급량 2배", ShopCategory.Currency, ShopCurrency.Cash, rubyCosts[i], ruby, 0, true, false);
            add("starter", "스타터 패키지", "300 루비 + 11회 뽑기권 + 10,000 골드\n계정당 1회", ShopCategory.Special, ShopCurrency.Cash, 3300, gift, 0, false, true);
            add("ruby_pass", "루비 패스", "즉시 300 + 매일 20 × 30일 = 총 900 루비\n이용 중 중복 구매 불가", ShopCategory.Special, ShopCurrency.Cash, 5500, ruby, 0, false, false);
            add("ad_removal", "광고 제거 패스", "영구 광고 제거 + 500 루비\n무료 보상 횟수 제한은 유지", ShopCategory.Special, ShopCurrency.Cash, 9900, gift, 0, false, true);
            var catalog = ScriptableObject.CreateInstance<ShopCatalog>(); catalog.products = list.ToArray(); return catalog;
        }
        static ShopProductCard BuildCard()
        {
            var paper = Paper(null, "ShopProductCard", 0, 0, 880, 156); paper.raycastTarget = true;
            paper.gameObject.AddComponent<LayoutElement>().preferredHeight = 156;
            var c = paper.gameObject.AddComponent<ShopProductCard>(); c.icon = Image(paper.transform, "Icon", null, -365, 18, 96, 96);
            c.title = Label(paper.transform, "Name", "", -66, 35, 460, 34, 28);
            c.description = Label(paper.transform, "Description", "", -60, -6, 480, 60, 21);
            c.priceIcon = Image(paper.transform, "Currency", null, 245, 34, 30, 30);
            c.price = Label(paper.transform, "Price", "", 327, 34, 135, 36, 26);
            c.buyButton = Button(paper.transform, "Buy", "구매", 315, -34, 184, 54, 24); c.actionLabel = c.buyButton.GetComponentInChildren<TMP_Text>();
            c.notice = Label(paper.transform, "Notice", "", -30, -60, 500, 28, 18);
            c.badge = Label(paper.transform, "Badge", "", -360, -55, 150, 25, 17); return c;
        }
        static ShopRewardCell BuildReward(Sprite frame)
        {
            var paper = Paper(null, "ShopRewardCell", 0, 0, 180, 190); paper.raycastTarget = true;
            var c = paper.gameObject.AddComponent<ShopRewardCell>(); c.button = paper.gameObject.AddComponent<Button>();
            c.frame = Image(paper.transform, "Frame", frame, 0, 25, 120, 120); c.icon = Image(paper.transform, "Icon", null, 0, 25, 90, 90);
            c.nameLabel = Label(paper.transform, "Name", "", 0, -48, 170, 35, 22); c.quantity = Label(paper.transform, "Quantity", "", 0, -72, 170, 30, 22); return c;
        }
        static ShopReceiptView BuildReceipt(Transform closeSource, ShopRewardCell rewardPrefab, Sprite emptyFrame, Sprite[] gradeFrames)
        {
            var root = Rect(null, "ShopReceiptView", 0, 0, 1080, 1920); Stretch(root); var canvas = root.gameObject.AddComponent<Canvas>(); root.gameObject.AddComponent<GraphicRaycaster>();
            var settings = new SerializedObject(canvas); settings.FindProperty("m_OverrideSorting").boolValue = true; settings.FindProperty("m_SortingOrder").intValue = 600; settings.ApplyModifiedPropertiesWithoutUndo();
            var backdrop = Image(root, "Backdrop", null, 0, 0, 1080, 1920); Stretch(backdrop.rectTransform); backdrop.color = new Color(0, 0, 0, .94f); backdrop.raycastTarget = true;
            Paper(root, "Parchment", 0, -20, 960, 1280);
            var v = root.gameObject.AddComponent<ShopReceiptView>(); v.rewardPrefab = rewardPrefab; v.emptyFrame = emptyFrame; v.gradeFrames = gradeFrames;
            v.title = Label(root, "Title", "", 0, 560, 800, 60, 40); v.message = Label(root, "Message", "", 0, 465, 800, 90, 24);
            var dismiss = Clone(closeSource, root, "Dismiss"); dismiss.GetComponent<RectTransform>().anchoredPosition = new Vector2(405, 555); dismiss.GetComponent<RectTransform>().sizeDelta = new Vector2(70, 70);
            v.dismissButton = dismiss.GetComponent<Button>(); v.dismissButton.onClick = new Button.ButtonClickedEvent();
            v.openingPanel = Rect(root, "Opening", 0, 0, 1080, 1920).gameObject; Stretch(v.openingPanel.GetComponent<RectTransform>());
            v.openingIcon = Image(v.openingPanel.transform, "Chest", Atlas(9, 10), 0, 60, 280, 280);
            var skipImage = Image(v.openingPanel.transform, "Skip", null, 0, 0, 850, 700); skipImage.color = Color.clear; skipImage.raycastTarget = true; v.skipOpening = skipImage.gameObject.AddComponent<Button>();
            Stretch(skipImage.rectTransform);
            Label(skipImage.transform, "Hint", "터치하여 건너뛰기", 0, -240, 750, 50, 28);
            v.rewardPanel = Rect(root, "Rewards", 0, 20, 850, 780).gameObject;
            v.rewardsContent = Rect(v.rewardPanel.transform, "Content", 0, 30, 820, 660); var grid = v.rewardsContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4; grid.cellSize = new Vector2(180, 190); grid.spacing = new Vector2(12, 12); grid.padding = new RectOffset(20, 20, 10, 10); grid.childAlignment = TextAnchor.UpperCenter;
            v.detailLabel = Label(v.rewardPanel.transform, "Detail", "", 0, -360, 800, 70, 24);
            v.lotteryPanel = Rect(root, "Lottery", 0, 0, 850, 700).gameObject;
            v.lotteryPrize = Label(v.lotteryPanel.transform, "Prize", "", 0, 0, 720, 240, 64);
            var coating = Rect(v.lotteryPanel.transform, "ScratchCoating", 0, 0, 760, 340); v.scratch = coating.gameObject.AddComponent<LotteryScratchSurface>(); v.scratch.color = new Color(.7f, .72f, .75f, 1);
            v.lotteryHint = Label(v.lotteryPanel.transform, "Hint", "", 0, -250, 800, 85, 24);
            v.revealButton = Button(v.lotteryPanel.transform, "InstantReveal", "바로 공개", 0, -340, 350, 60, 27);
            v.closeButton = Button(root, "Confirm", "확인", -215, -570, 370, 80, 30); v.againButton = Button(root, "Again", "다시 구매", 215, -570, 370, 80, 30); return v;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.pivot = Vector2.one * .5f; }
        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        { var go = new GameObject(name, typeof(RectTransform)); if (parent) go.transform.SetParent(parent, false); var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r; }
        static Image Image(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        { var r = Rect(parent, name, x, y, w, h); var i = r.gameObject.AddComponent<Image>(); i.sprite = sprite; i.preserveAspect = true; i.raycastTarget = false; return i; }
        static Image Paper(Transform parent, string name, float x, float y, float w, float h)
        { var image = Image(parent, name, SpriteAt("Character/Panels/parchment_large.png"), x, y, w, h); image.type = UnityEngine.UI.Image.Type.Sliced; image.preserveAspect = false; image.pixelsPerUnitMultiplier = 5; return image; }
        static TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color? color = null)
        { var r = Rect(parent, name, x, y, w, h); var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = fontSource.font; t.fontSharedMaterial = fontSource.fontSharedMaterial; t.text = value; t.color = color ?? Ink; t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMin = size - 3; t.fontSizeMax = size; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.richText = false; return t; }
        static Button Button(Transform parent, string name, string text, float x, float y, float w, float h, float size)
        { var image = Image(parent, name, buttonSprite, x, y, w, h); image.type = UnityEngine.UI.Image.Type.Sliced; image.preserveAspect = false; image.raycastTarget = true; var b = image.gameObject.AddComponent<Button>(); Label(image.transform, "Label", text, 0, 0, w - 10, h - 8, size, Color.white); return b; }
        static GameObject Clone(Transform source, Transform parent, string name) { var go = Object.Instantiate(source.gameObject, parent, false); go.name = name; return go; }
        static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().FirstOrDefault();
        static Sprite Atlas(int column, int row) => AssetDatabase.LoadAllAssetsAtPath(Art + "Common/Items/spritesheet_48x48.png").OfType<Sprite>().FirstOrDefault(s => Mathf.RoundToInt(s.rect.x) == column * 48 && Mathf.RoundToInt(s.rect.y) == s.texture.height - (row + 1) * 48) ?? gold;
    }
}
