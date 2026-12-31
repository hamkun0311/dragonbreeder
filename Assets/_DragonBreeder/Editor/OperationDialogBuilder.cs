using System;
using System.IO;
using System.Linq;
using DragonBreeder.Lobby;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DragonBreeder.Editor
{
    public static class OperationDialogBuilder
    {
        public const string PrefabPath = "Assets/_DragonBreeder/Resources/UI/OperationDialog.prefab";
        private static TMP_Text darkText, whiteText;
        private const string Art = "Assets/_DragonBreeder/Art/UI/";

        [MenuItem("DragonBreeder/UI/Create Shared Operation Dialog")]
        public static void CreatePrefab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
            if (File.Exists(PrefabPath)) throw new InvalidOperationException("The shared dialog already exists. Edit its prefab directly.");
            var forge = Object.FindFirstObjectByType<ForgeScreenController>();
            if (forge == null) throw new InvalidOperationException("Use the current lobby scene as the art source.");
            darkText = forge.screen.transform.Find("ForgeTitle").GetComponent<TMP_Text>();
            whiteText = forge.screen.transform.Find("Panel_Enhance/Btn_enhance").GetComponentInChildren<TMP_Text>(true);
            var root = new GameObject("OperationDialog", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(OperationDialog));
            root.SetActive(false);
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 2000;
                Stretch((RectTransform)root.transform);
                var backdrop = Picture(root.transform, "InputBlocker", null, 0, 0, 1080, 1920);
                Stretch(backdrop.rectTransform);
                backdrop.color = new Color(0.035f, 0.018f, 0.01f, 0.76f);
                backdrop.raycastTarget = true;
                var panel = Picture(root.transform, "Panel", forge.screen.transform.Find("Parchment").GetComponent<Image>().sprite, 0, 0, 880, 1000);
                panel.type = Image.Type.Sliced;
                panel.preserveAspect = false;
                panel.raycastTarget = true;
                var dialog = root.GetComponent<OperationDialog>();
                dialog.titleLabel = Text(panel.transform, "Title", "최종 확인", 0, 335, 740, 70, 40);
                dialog.stateLabel = Text(panel.transform, "State", "최종 확인", 0, 270, 740, 40, 25);
                var divider = Picture(panel.transform, "Divider", null, 0, 230, 720, 2);
                divider.color = new Color(0.55f, 0.3f, 0.07f, 0.45f);
                var scroll = new GameObject("DetailsScroll", typeof(RectTransform), typeof(ScrollRect));
                scroll.transform.SetParent(panel.transform, false);
                Rect((RectTransform)scroll.transform, 0, -20, 720, 430);
                var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
                viewport.transform.SetParent(scroll.transform, false);
                Stretch((RectTransform)viewport.transform);
                var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                content.transform.SetParent(viewport.transform, false);
                var contentRect = (RectTransform)content.transform;
                contentRect.anchorMin = new Vector2(0, 1);
                contentRect.anchorMax = Vector2.one;
                contentRect.pivot = new Vector2(0.5f, 1);
                contentRect.anchoredPosition = Vector2.zero;
                contentRect.sizeDelta = Vector2.zero;
                var layout = content.GetComponent<VerticalLayoutGroup>();
                layout.spacing = 24;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
                layout.childForceExpandWidth = true;
                content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                dialog.detailsLabel = Section(content.transform, "Details", "대상과 작업 내용", new Color(0.2f, 0.1f, 0.035f));
                dialog.consumptionLabel = Section(content.transform, "Consumption", "소모 / 획득", new Color(0.32f, 0.2f, 0.055f));
                dialog.riskLabel = Section(content.transform, "Risk", "진행 전 확인", new Color(0.68f, 0.1f, 0.045f));
                dialog.scroll = scroll.GetComponent<ScrollRect>();
                dialog.scroll.viewport = (RectTransform)viewport.transform;
                dialog.scroll.content = contentRect;
                dialog.scroll.horizontal = false;
                dialog.scroll.vertical = true;
                dialog.scroll.movementType = ScrollRect.MovementType.Clamped;
                dialog.scroll.scrollSensitivity = 40;
                // A transparent viewport graphic receives drag/scroll events even in blank areas.
                var input = viewport.AddComponent<Image>();
                input.color = Color.clear;
                input.raycastTarget = true;
                dialog.noticeLabel = Text(panel.transform, "Notice", "진행할 내용을 확인해 주세요.", 0, -275, 740, 60, 24);
                dialog.noticeLabel.color = new Color(0.52f, 0.16f, 0.06f);
                dialog.cancelButton = Button(panel.transform, "Cancel", "취소", -190, -360, "red_button.png");
                dialog.confirmButton = Button(panel.transform, "Confirm", "진행", 190, -360, "blue_button.png");
                dialog.cancelLabel = dialog.cancelButton.GetComponentInChildren<TMP_Text>();
                dialog.confirmLabel = dialog.confirmButton.GetComponentInChildren<TMP_Text>();
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        private static TMP_Text Section(Transform parent, string name, string value, Color color)
        {
            var text = Text(parent, name, value, 0, 0, 720, 100, 28);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = color;
            // Preferred height is supplied by TMP to the parent's layout group.
            text.raycastTarget = false;
            return text;
        }

        private static Button Button(Transform parent, string name, string value, float x, float y, string file)
        {
            var image = Picture(parent, name, SpriteAt("Common/Buttons/" + file), x, y, 320, 100);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            Text(image.transform, "Label", value, 0, 0, 290, 70, 35, true);
            return button;
        }

        private static TMP_Text Text(Transform parent, string name, string value, float x, float y, float w, float h, float size, bool white = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Rect((RectTransform)go.transform, x, y, w, h);
            var text = go.GetComponent<TextMeshProUGUI>();
            var source = white ? whiteText : darkText;
            text.font = source.font;
            text.fontSharedMaterial = source.fontSharedMaterial;
            text.fontSize = size;
            text.color = white ? Color.white : new Color(0.2f, 0.1f, 0.035f);
            text.alignment = TextAlignmentOptions.Center;
            text.richText = false;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static Image Picture(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Rect((RectTransform)go.transform, x, y, w, h);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static void Rect(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static Sprite SpriteAt(string path) => AssetDatabase.LoadAllAssetsAtPath(Art + path).OfType<Sprite>().First();
    }
}
