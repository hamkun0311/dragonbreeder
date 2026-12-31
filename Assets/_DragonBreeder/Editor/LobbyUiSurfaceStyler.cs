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
    // Changes presentation components only. Never rebuilds or repositions an existing layout.
    public static class LobbyUiSurfaceStyler
    {
        const string PalettePath = "Assets/_DragonBreeder/Resources/UI/GradeSlotPalette.asset";
        static readonly string[] Screens = { "ForgeScreen", "NestScreen", "QuestScreen", "ResearchScreen", "CollectionScreen", "ShopScreen", "SharedOperationDialog" };
        static readonly string[] Prefabs = {
            "Assets/_DragonBreeder/Prefabs/Character/EquipmentInventoryCell.prefab",
            "Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab",
            "Assets/_DragonBreeder/Prefabs/Laboratory/ResearchScrollCard.prefab",
            "Assets/_DragonBreeder/Prefabs/Collection/CollectionDragonCard.prefab",
            "Assets/_DragonBreeder/Prefabs/Shop/ShopProductCard.prefab",
            "Assets/_DragonBreeder/Prefabs/Shop/ShopRewardCell.prefab",
            "Assets/_DragonBreeder/Prefabs/Shop/ShopReceiptView.prefab",
            "Assets/_DragonBreeder/Resources/UI/OperationDialogEditable.prefab",
            "Assets/_DragonBreeder/Resources/UI/OperationDialog.prefab"
        };

        public static string ApplyToLoadedLobby()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Lobby_Scene.unity")
                throw new InvalidOperationException("The current Lobby must be open in Edit Mode.");
            var backup = File.ReadAllText("Temp/UiRefresh/backup-path.txt");
            if (!File.Exists(backup + "/Lobby_Scene.loaded-before.unity"))
                throw new InvalidOperationException("Back up the loaded scene and prefabs first.");
            var palette = AssetDatabase.LoadAssetAtPath<GradeSlotPalette>(PalettePath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<GradeSlotPalette>();
                var source = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_DragonBreeder/Art/UI/Common/Slots/slot_empty.png");
                // Share the original texture; only add a fixed-width, nine-slice border.
                var slot = Sprite.Create(source.texture, source.rect, Vector2.one * .5f,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.one * 20);
                slot.name = "slot_empty";
                AssetDatabase.CreateAsset(slot, "Assets/_DragonBreeder/Resources/UI/EmptySlotFrame.asset");
                palette.emptySlot = slot;
                AssetDatabase.CreateAsset(palette, PalettePath);
            }
            var canvas = scene.GetRootGameObjects().First(g => g.name == "Canvas_Lobby");
            var layout = LayoutSnapshot(canvas);
            int count = 0;
            foreach (string path in Prefabs)
            {
                if (!File.Exists(backup + "/" + path)) throw new InvalidOperationException("Missing prefab backup: " + path);
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var before = LayoutSnapshot(prefab);
                    int changed = Style(prefab, palette);
                    AssertLayout(prefab, before);
                    if (changed > 0) PrefabUtility.SaveAsPrefabAsset(prefab, path);
                    count += changed;
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            foreach (string name in Screens)
            {
                var target = canvas.transform.Find(name);
                if (target != null) count += Style(target.gameObject, palette);
            }
            // Forge, Nest and Quest clone these authored shared pickers at runtime.
            foreach (var picker in canvas.GetComponentsInChildren<EquipmentSelectionPopup>(true))
                count += Style(picker.gameObject, palette);
            foreach (var picker in canvas.GetComponentsInChildren<DragonSelectionPopup>(true))
                count += Style(picker.gameObject, palette);
            // Inventory popup templates are shared with the character menu. Limit this
            // pass to slots so its unrelated panels and buttons keep their appearance.
            foreach (var image in canvas.GetComponentsInChildren<Image>(true))
                if (IsSlot(image.sprite)) StyleSlot(image, palette);
            AssertLayout(canvas, layout);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Lobby.");
            AssetDatabase.SaveAssets();
            return "Styled " + count + " surfaces; RectTransforms, sibling order, active states and layout components preserved.";
        }

        static Dictionary<int, string> LayoutSnapshot(GameObject root) => root.GetComponentsInChildren<RectTransform>(true)
            .ToDictionary(r => r.GetInstanceID(), r => EditorJsonUtility.ToJson(r) + "|" + r.gameObject.activeSelf);

        static void AssertLayout(GameObject root, Dictionary<int, string> before)
        {
            var after = LayoutSnapshot(root);
            if (before.Count != after.Count || before.Any(p => !after.TryGetValue(p.Key, out var value) || value != p.Value))
                throw new InvalidOperationException("Unexpected layout change; do not save.");
        }

        static bool IsSlot(Sprite sprite) => sprite != null &&
            new[] { "slot_empty", "slot_D", "slot_C", "slot_B", "slot_A", "slot_S", "EmptySlotFrame" }
                .Contains(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sprite)));

        static int Style(GameObject root, GradeSlotPalette palette)
        {
            int count = 0;
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                string file = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(image.sprite));
                bool shopAction = file == "tab_selected" && image.GetComponent<Button>() != null &&
                    new[] { "Info", "Refresh", "Buy", "InstantReveal", "Confirm", "Again" }.Contains(image.name);
                if (file == "parchment_large") { Surface(image, true, ColorFor("panel")); count++; }
                else if (file == "blue_button" || file == "gold_button" || file == "red_button" || shopAction)
                {
                    Surface(image, false, ColorFor(shopAction ? "blue_button" : file));
                    var button = image.GetComponent<Button>();
                    if (button != null)
                    {
                        // Native Color Tint works with any width/height. Interaction
                        // state never swaps a stretched art sprite back onto the Image.
                        button.transition = Selectable.Transition.ColorTint;
                        var colors = button.colors;
                        colors.normalColor = Color.white;
                        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f);
                        colors.pressedColor = new Color(.76f, .76f, .76f);
                        colors.selectedColor = new Color(1.08f, 1.08f, 1.08f);
                        colors.disabledColor = new Color(.72f, .72f, .72f, .48f);
                        colors.colorMultiplier = 1;
                        colors.fadeDuration = .12f;
                        button.colors = colors;
                    }
                    foreach (var text in image.GetComponentsInChildren<TMP_Text>(true)) text.color = new Color(1f, .98f, .93f);
                    count++;
                }
                else if (IsSlot(image.sprite)) { StyleSlot(image, palette); count++; }
            }
            return count;
        }

        static Color ColorFor(string role) => role switch
        {
            "blue_button" => new Color(.14f, .36f, .57f),
            "gold_button" => new Color(.60f, .40f, .14f),
            "red_button" => new Color(.63f, .25f, .24f),
            _ => new Color(.96f, .93f, .86f)
        };

        static void Surface(Image image, bool panel, Color fill)
        {
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.overrideSprite = null;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = panel ? .65f : .8f;
            image.color = fill;
            var shadow = image.GetComponents<Shadow>().FirstOrDefault(s => s.GetType() == typeof(Shadow));
            if (shadow == null) shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.12f, .09f, .06f, panel ? .20f : .24f);
            shadow.effectDistance = new Vector2(0, panel ? -5 : -3);
            shadow.useGraphicAlpha = true;
            var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = panel ? new Color(.57f, .46f, .29f, .85f) : new Color(fill.r * .55f, fill.g * .55f, fill.b * .55f, .85f);
            outline.effectDistance = Vector2.one * (panel ? 1.5f : 1f);
            outline.useGraphicAlpha = true;
        }

        static void StyleSlot(Image image, GradeSlotPalette palette)
        {
            string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(image.sprite));
            var view = image.GetComponent<GradeSlotAppearance>();
            if (view == null)
            {
                view = image.gameObject.AddComponent<GradeSlotAppearance>();
            }
            if (name != "EmptySlotFrame")
            {
                view.previewGrade = name.Length == 6 ? name.Substring(5) : "";
                view.previewOccupied = !string.IsNullOrEmpty(view.previewGrade);
            }
            view.palette = palette;
            GradeSlotAppearance.Apply(image, view.previewGrade, view.previewOccupied);
        }
    }
}
