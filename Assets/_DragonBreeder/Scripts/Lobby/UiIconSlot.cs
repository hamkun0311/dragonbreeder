using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Runtime presentation only. Binding never changes button actions or layout.
    // Missing art keeps a concise, usable label; assigning a sprite replaces it.
    public sealed class UiIconSlot : MonoBehaviour
    {
        public UiIconKey key;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image icon;
        public bool preserveIconLayout;
        [Tooltip("Use catalog artwork even when this scene's Image has an assigned sprite.")]
        public bool useCatalogSprite;
        private Sprite authoredSprite;
        private bool capturedSprite;
        private Image existingImage;
        private bool iconOnly, imageOnly, bound, previousLabelActive;
        private Sprite originalSprite;
        private Sprite itemSprite;
        private bool useItemSprite;
        private string value, fallback;

        public static UiIconSlot Button(Button target, TMP_Text text, UiIconKey key, string fallback)
            => Bind(target.gameObject, text, key, true, null, fallback);
        public static UiIconSlot Inline(TMP_Text target, UiIconKey key, string value, string fallbackPrefix = "")
            => Bind(target.gameObject, target, key, false, value, fallbackPrefix);
        public static UiIconSlot InlineItem(TMP_Text target, Sprite sprite, string value)
        {
            var slot = Inline(target, UiIconKey.Mineral, value);
            slot.itemSprite = sprite; slot.useItemSprite = true; slot.Render(); return slot;
        }
        public static void ExistingImage(Image target, UiIconKey key)
        {
            var slot = target.GetComponent<UiIconSlot>(); if (slot == null) slot = target.gameObject.AddComponent<UiIconSlot>();
            if (!slot.bound) slot.originalSprite = target.sprite;
            slot.existingImage = target; slot.key = key; slot.imageOnly = true; slot.bound = true; slot.enabled = true; slot.Render();
        }
        private static UiIconSlot Bind(GameObject target, TMP_Text text, UiIconKey key, bool iconOnly, string value, string fallback)
        {
            var slot = target.GetComponent<UiIconSlot>(); if (slot == null) slot = target.AddComponent<UiIconSlot>();
            if (!slot.bound) slot.previousLabelActive = text.gameObject.activeSelf;
            slot.label = text; slot.key = key; slot.iconOnly = iconOnly; slot.imageOnly = false; slot.value = value; slot.fallback = fallback;
            slot.useItemSprite = false; slot.itemSprite = null;
            slot.bound = true; slot.enabled = true; slot.Render(); return slot;
        }
        public static void Clear(GameObject target)
        {
            var slot = target != null ? target.GetComponent<UiIconSlot>() : null;
            if (slot == null || !slot.bound) return;
            if (slot.imageOnly) { if (slot.existingImage != null) slot.existingImage.sprite = slot.originalSprite; }
            else if (slot.icon != null) slot.icon.gameObject.SetActive(false);
            if (slot.label != null) slot.label.gameObject.SetActive(slot.previousLabelActive);
            slot.bound = false; slot.enabled = false;
            slot.useItemSprite = false; slot.itemSprite = null;
        }
        void LateUpdate() { if (bound) Render(); }
        private void Render()
        {
            var entry = UiIconCatalog.Current?.Find(key); var sprite = entry?.sprite;
            if (imageOnly) { if (existingImage != null) existingImage.sprite = !useCatalogSprite && originalSprite != null ? originalSprite : sprite != null ? sprite : originalSprite; return; }
            if (label == null) return;
            if (icon == null) { label.gameObject.SetActive(true); label.text = string.IsNullOrEmpty(value) ? fallback : value; return; }
            if (!capturedSprite) { authoredSprite = icon.sprite; capturedSprite = true; }
            if (!useCatalogSprite && authoredSprite != null) sprite = authoredSprite;
            if (useItemSprite) sprite = itemSprite;
            icon.sprite = sprite; icon.gameObject.SetActive(sprite != null);
            if (iconOnly)
            {
                label.gameObject.SetActive(sprite == null);
                label.text = entry != null && !string.IsNullOrEmpty(entry.fallback) ? entry.fallback : fallback;

            }
            else
            {
                string prefix = !useItemSprite && entry != null && !string.IsNullOrEmpty(entry.fallback) ? entry.fallback : fallback;
                label.text = sprite != null || string.IsNullOrEmpty(prefix) ? value : prefix + " " + value;

            }
        }
    }
}
