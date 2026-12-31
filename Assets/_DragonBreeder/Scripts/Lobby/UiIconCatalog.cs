using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public enum UiIconKey { Confirm, Cancel, Increase, Decrease, Maximum, ClearQuantity, Inventory, SelectedQuantity, SelectAll, DeselectAll, ClearSelection, Sell, Gold, Mineral, Help, Sort }
    [Serializable]
    public sealed class UiIconEntry
    {
        public UiIconKey key;
        public string description;
        public Sprite sprite;
        public string fallback;
    }
    [CreateAssetMenu(menuName = "DragonBreeder/UI Icon Catalog")]
    public sealed class UiIconCatalog : ScriptableObject
    {
        public UiIconEntry[] entries = Array.Empty<UiIconEntry>();
        private static UiIconCatalog cached;
        public static UiIconCatalog Current => cached != null ? cached : cached = Resources.Load<UiIconCatalog>("UI/UiIconCatalog");
        public UiIconEntry Find(UiIconKey key) => Array.Find(entries, entry => entry != null && entry.key == key);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { cached = null; }
    }
}
