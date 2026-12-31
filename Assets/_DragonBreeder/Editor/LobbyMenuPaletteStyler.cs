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

namespace DragonBreeder.Editor
{
    // One-time authoring pass: only component colors change. Runtime uses the saved UI.
    public static class LobbyMenuPaletteStyler
    {
        readonly struct Theme
        {
            public readonly Color panel, card, ink, border;
            public Theme(string panel, string card, string ink, string border)
            {
                this.panel = Hex(panel); this.card = Hex(card);
                this.ink = Hex(ink); this.border = Hex(border);
            }
        }
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        static Theme Palette(string name) => name switch
        {
            "ForgeScreen" => new Theme("EAD4B8E8", "F7EBDBF7", "302116", "866341"),
            "NestScreen" => new Theme("E2EBDDE8", "F0F5EAF7", "203324", "5C785A"),
            "QuestScreen" => new Theme("DDE7F0EB", "EDF3F9F7", "1D2C40", "586E8A"),
            "ResearchScreen" => new Theme("E9E1F1EB", "F5F0FAF7", "30243E", "78628D"),
            "CollectionScreen" => new Theme("DCE8E1EB", "EDF5EFF7", "21392D", "597C67"),
            "ShopScreen" => new Theme("F0E1DDEB", "FBF0ECF7", "3C262A", "90676C"),
            _ => new Theme("E9ECE8F2", "F6F7F3FA", "25312C", "63756C")
        };

        public static string ApplyToLoadedLobby()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("Edit Mode Lobby required.");
            string backup = File.ReadAllText("Temp/UiMenuTint/backup-path.txt").Trim();
            if (!File.Exists(backup + "/Lobby_Scene.loaded-before.unity")) throw new IOException("Back up the current loaded scene first.");
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            var geometry = Snapshot(canvas);
            var templates = new Dictionary<string, string> {
                { "Assets/_DragonBreeder/Prefabs/Character/EquipmentInventoryCell.prefab", "Shared" },
                { "Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab", "QuestScreen" },
                { "Assets/_DragonBreeder/Prefabs/Laboratory/ResearchScrollCard.prefab", "ResearchScreen" },
                { "Assets/_DragonBreeder/Prefabs/Collection/CollectionDragonCard.prefab", "CollectionScreen" },
                { "Assets/_DragonBreeder/Prefabs/Shop/ShopProductCard.prefab", "ShopScreen" },
                { "Assets/_DragonBreeder/Prefabs/Shop/ShopRewardCell.prefab", "ShopScreen" },
                { "Assets/_DragonBreeder/Prefabs/Shop/ShopReceiptView.prefab", "ShopScreen" },
                { "Assets/_DragonBreeder/Resources/UI/OperationDialogEditable.prefab", "Shared" },
                { "Assets/_DragonBreeder/Resources/UI/OperationDialog.prefab", "Shared" }
            };
            foreach (var pair in templates)
            {
                if (!File.Exists(backup + "/" + pair.Key)) throw new IOException("Missing prefab backup: " + pair.Key);
                var root = PrefabUtility.LoadPrefabContents(pair.Key);
                try
                {
                    var before = Snapshot(root);
                    Style(root, Palette(pair.Value));
                    AssertSame(root, before);
                    PrefabUtility.SaveAsPrefabAsset(root, pair.Key);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (var name in new[] { "ForgeScreen", "NestScreen", "QuestScreen", "ResearchScreen", "CollectionScreen", "ShopScreen", "SharedOperationDialog" })
            {
                var screen = canvas.transform.Find(name);
                if (screen != null) Style(screen.gameObject, Palette(name));
            }
            // These editable shared templates are cloned by Forge/Nest/Quest.
            foreach (var popup in canvas.GetComponentsInChildren<EquipmentSelectionPopup>(true)) Style(popup.gameObject, Palette("Shared"));
            foreach (var popup in canvas.GetComponentsInChildren<DragonSelectionPopup>(true)) Style(popup.gameObject, Palette("Shared"));
            AssertSame(canvas, geometry);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Lobby.");
            AssetDatabase.SaveAssets();
            return "Menu colors, panel-only transparency and text contrast saved; layouts and font materials preserved.";
        }

        static Dictionary<int, string> Snapshot(GameObject root) => root.GetComponentsInChildren<RectTransform>(true)
            .ToDictionary(t => t.GetInstanceID(), t => EditorJsonUtility.ToJson(t) + "|" + t.gameObject.activeSelf);
        static void AssertSame(GameObject root, Dictionary<int, string> before)
        {
            var after = Snapshot(root);
            if (before.Count != after.Count || before.Any(p => !after.TryGetValue(p.Key, out var value) || value != p.Value))
                throw new InvalidOperationException("Layout or active state changed. Do not save.");
        }

        static bool Card(Image image) => image.GetComponent<QuestSlotView>() != null || image.GetComponent<ResearchCardView>() != null ||
            image.GetComponent<CollectionCardView>() != null || image.GetComponent<ShopProductCard>() != null;
        static bool OptionRow(Transform t) => t.name.StartsWith("Option_", StringComparison.Ordinal) &&
            t.parent != null && (t.parent.name == "EnhancementResultOptions" || t.parent.name == "EnchantResultOptions");
        static bool InsideSlot(GradeSlotAppearance slot, TMP_Text text)
        {
            if (slot == null) return false;
            var rect = slot.GetComponent<RectTransform>();
            var center = rect.InverseTransformPoint(text.rectTransform.TransformPoint(text.rectTransform.rect.center));
            return rect.rect.Contains(new Vector2(center.x, center.y));
        }

        static void Style(GameObject root, Theme theme)
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.GetComponent<GradeSlotAppearance>() != null) continue;
                bool panel = image.name == "Parchment" || image.name == "SelectedScrollPanel";
                if (panel)
                {
                    image.color = theme.panel;
                    var outline = image.GetComponent<Outline>();
                    if (outline != null) { var c = theme.border; c.a = .10f; outline.effectColor = c; }
                    foreach (var shadow in image.GetComponents<Shadow>().Where(s => s.GetType() == typeof(Shadow)))
                        shadow.effectColor = new Color(theme.ink.r, theme.ink.g, theme.ink.b, .12f);
                }
                else if (Card(image) || OptionRow(image.transform))
                    image.color = OptionRow(image.transform) ? Hex("FCFAF5FA") : theme.card;
                else if (image.name == "Locked") image.color = new Color(theme.ink.r, theme.ink.g, theme.ink.b, .86f);
                else if (image.sprite == null && image.color.a > .1f &&
                    (new[] { "StatPanel", "CostPanel", "Details", "UpgradeMainArea", "UpgradeMaterialsArea", "UpgradeResultArea", "Viewport", "NumberBadge" }.Contains(image.name) ||
                    image.name.EndsWith("Box", StringComparison.Ordinal) || image.name == "Fill" && image.transform.parent.name.EndsWith("Box", StringComparison.Ordinal)))
                {
                    image.color = theme.card;
                }
                var button = image.GetComponent<Button>();
                if (button != null && image.sprite != null && image.sprite.name == "UISprite" && !Card(image))
                {
                    // Gold buttons and disabled states need enough contrast for white text.
                    if (image.color.r > image.color.g * 1.25f && image.color.g > image.color.b * 1.5f) image.color = Hex("805519FF");
                    var colors = button.colors;
                    colors.disabledColor = new Color(.64f, .68f, .72f, 1f);
                    button.colors = colors;
                }
            }
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.color.a < .01f) continue;
                if (text.GetComponentInParent<CollectionIllustrationView>(true) != null) continue;
                var slot = text.GetComponentInParent<GradeSlotAppearance>(true);
                var button = text.GetComponentInParent<Button>(true);
                bool darkButton = button != null && button.image != null && !Card(button.image) &&
                    (button.image.color.grayscale < .42f || AssetDatabase.GetAssetPath(button.image.sprite).Contains("/Tab/"));
                bool woodTitle = text.name == "Title" && text.transform.parent.Find("TitleWood") != null;
                bool darkOverlay = text.GetComponentsInParent<Image>(true).Any(i => i.name == "Locked");
                bool slotOverlay = text.name == "ForgeMineralGlyph" || text.name == "SelectedEnhancement";
                if (InsideSlot(slot, text) || slotOverlay || darkButton || woodTitle || darkOverlay)
                    text.color = Hex("FFF9EDFF");
                else
                {
                    Color c = text.color;
                    bool semantic = c.g > c.r * 1.4f && c.g > c.b * 1.3f || c.r > .4f && c.r > c.g * 1.8f && c.r > c.b * 1.8f && c.g < .28f;
                    // Keep the required black research/collection/option labels and warnings.
                    if (c.r + c.g + c.b < .01f || semantic) { c.a = 1; text.color = c; }
                    else text.color = theme.ink;
                }
            }
        }
    }
}
