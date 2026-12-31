using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class EquipmentInventoryCellView : MonoBehaviour
    {
        public Button button;
        public Image frame;
        public Image icon;
        public TMP_Text enhancement;
        public GameObject selectedBadge;
        public GameObject lockedBadge;
        [SerializeField] private GameObject saleSelectedBadge;
        [SerializeField] private GameObject resourceVisual;
        [SerializeField] private NestEggGraphic eggGraphic;
        [SerializeField] private TMP_Text mineralGraphic, resourceKind, resourceQuantity;

        public void SetSaleIndicators(bool saleSelected, bool equipped)
        {
            if (saleSelectedBadge != null) saleSelectedBadge.SetActive(saleSelected);
            if (selectedBadge != null) selectedBadge.SetActive(equipped);
        }

        public void HideSaleIndicator()
        {
            if (saleSelectedBadge != null) saleSelectedBadge.SetActive(false);
        }

        public void Set(Sprite frameSprite, Sprite iconSprite, string level, bool selected, bool locked, string grade = null)
        {
            if (resourceVisual != null) resourceVisual.SetActive(false);
            enhancement.gameObject.SetActive(true);
            GradeSlotAppearance.BindFrame(frame, frameSprite);
            icon.sprite = iconSprite;
            icon.enabled = iconSprite != null;
            enhancement.text = level;
            selectedBadge.SetActive(selected);
            if (lockedBadge != null) lockedBadge.SetActive(locked);
            GradeEffectController.Apply(frame, grade, true, transform);
        }

        public void SetSaleResource(Sprite frameSprite, ForgeSaleItem item, Sprite resourceSprite = null)
        {
            Set(frameSprite, resourceSprite, "", false, false, item.grade);
            if (resourceVisual == null) return;
            resourceVisual.SetActive(true);
            enhancement.gameObject.SetActive(false);
            bool eggItem = item.kind == ForgeSaleItemType.Egg;
            eggGraphic.gameObject.SetActive(eggItem && resourceSprite == null);
            mineralGraphic.gameObject.SetActive(!eggItem && resourceSprite == null);
            AuthoredGraphicStates.Apply(eggGraphic, item.grade?.ToUpperInvariant());
            AuthoredGraphicStates.Apply(mineralGraphic, item.grade?.ToUpperInvariant());
            resourceKind.gameObject.SetActive(false);
            SetSaleQuantity(0, item.quantity);
        }

        public void SetSaleQuantity(int selectedQuantity, int stock)
        {
            if (resourceQuantity != null) resourceQuantity.text = selectedQuantity > 0
                ? selectedQuantity.ToString("N0") + " / " + stock.ToString("N0") : "×" + stock.ToString("N0");
        }

#if UNITY_EDITOR
        public void BakeAuthoringVisuals()
        {
            // Keep the existing lower-right marker for equipped status. Sale
            // checks sit just outside the upper-left edge, clear of the grade.
            if (saleSelectedBadge == null && selectedBadge != null)
            {
                saleSelectedBadge = Instantiate(selectedBadge, transform);
                saleSelectedBadge.name = "SaleSelected";
                var rect = saleSelectedBadge.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(1, 1);
                rect.anchoredPosition = new Vector2(-4, -4);
                rect.sizeDelta = new Vector2(28, 28);
                foreach (Graphic graphic in saleSelectedBadge.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            if (resourceVisual == null)
            {
                resourceVisual = new GameObject("SaleResource", typeof(RectTransform));
                resourceVisual.transform.SetParent(transform, false);
                var rect = (RectTransform)resourceVisual.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var egg = new GameObject("Egg", typeof(RectTransform), typeof(CanvasRenderer), typeof(NestEggGraphic));
                egg.transform.SetParent(resourceVisual.transform, false);
                var eggRect = (RectTransform)egg.transform;
                eggRect.anchorMin = eggRect.anchorMax = new Vector2(0.5f, 0.5f);
                eggRect.anchoredPosition = new Vector2(0, 5);
                eggRect.sizeDelta = new Vector2(48, 64);
                eggGraphic = egg.GetComponent<NestEggGraphic>();
                eggGraphic.raycastTarget = false;
                mineralGraphic = ResourceLabel("Mineral", "◆", 8, 68, 66, 60);
                resourceKind = ResourceLabel("Kind", "", -28, 105, 25, 18);
                resourceQuantity = ResourceLabel("Quantity", "", -51, 115, 26, 20);
                resourceQuantity.enableAutoSizing = true;
                resourceQuantity.fontSizeMin = 12;
                resourceQuantity.fontSizeMax = 20;
            }
            saleSelectedBadge?.SetActive(false);
            resourceVisual.SetActive(false);
        }

        private TMP_Text ResourceLabel(string name, string value, float y, float width, float height, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(resourceVisual.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0, y);
            rect.sizeDelta = new Vector2(width, height);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = enhancement.font;
            text.fontSharedMaterial = enhancement.fontSharedMaterial;
            text.text = value;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
#endif
    }
}
