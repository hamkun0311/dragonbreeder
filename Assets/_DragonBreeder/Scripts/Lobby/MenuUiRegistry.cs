using System;
using UnityEngine;
using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    public enum MenuUiKey { Character, Forge, Nest, Quest, Research, Collection, Shop }

    // Scene-owned references. Each menu has independent authoring objects.
    public sealed class MenuUiRegistry : MonoBehaviour
    {
        [Serializable] public sealed class Entry
        {
            public MenuUiKey menu;
            public Transform root;
            public OperationDialog dialog;
            public EquipmentSelectionPopup equipment, enchantEquipment, upgradeEquipment;
            public DragonSelectionPopup dragon;
            public ForgeResultFeedback feedback;
            public CharacterLoadoutLoadingOverlay loading;
        }
        public Entry[] menus = Array.Empty<Entry>();
        private DragonBreederPlayerDataService syncService;
        private CharacterLoadoutLoadingOverlay activeLoading;
        private MenuUiKey lastVisibleMenu;
        private void OnEnable()
        {
            syncService = DragonBreederPlayerDataService.Instance;
            if (syncService == null) return;
            syncService.LocalSyncStarted += ShowSync;
            syncService.LocalSyncResponded += HideSync;
        }
        private void OnDisable()
        {
            if (syncService != null) {
                syncService.LocalSyncStarted -= ShowSync;
                syncService.LocalSyncResponded -= HideSync;
            }
            syncService = null;
            HideSync();
        }
        private void LateUpdate()
        {
            foreach (var entry in menus)
                if (entry.root != null && entry.root.gameObject.activeInHierarchy) lastVisibleMenu = entry.menu;
        }
        private void ShowSync(MenuUiKey? source)
        {
            var shopDialog = Find(MenuUiKey.Shop)?.dialog;
            if (shopDialog != null && shopDialog.gameObject.activeInHierarchy && shopDialog.State == OperationDialogState.Processing) {
                // The shop processing dialog already covers its pre-purchase save.
                // Keep that presentation for the quote, purchase and acknowledgment.
                HideSync();
                return;
            }
            var loading = Find(source ?? lastVisibleMenu)?.loading;
            if (loading == null) return;
            if (activeLoading != null && activeLoading != loading) activeLoading.Hide();
            activeLoading = loading;
            activeLoading.Show();
        }
        private void HideSync()
        {
            if (activeLoading != null) activeLoading.Hide();
            activeLoading = null;
        }
        private void Awake()
        {
            foreach (var entry in menus) {
                if (entry.root != null) {
                    var templates = entry.root.Find("Templates");
                    if (templates != null) templates.gameObject.SetActive(false);
                    var captions = entry.root.Find("TabTextTemplates");
                    if (captions != null) captions.gameObject.SetActive(false);
                }
                if (entry.equipment != null) entry.equipment.gameObject.SetActive(false);
                if (entry.enchantEquipment != null) entry.enchantEquipment.gameObject.SetActive(false);
                if (entry.upgradeEquipment != null) entry.upgradeEquipment.gameObject.SetActive(false);
                if (entry.dragon != null) entry.dragon.gameObject.SetActive(false);
                if (entry.loading != null) entry.loading.gameObject.SetActive(false);
                if (entry.feedback != null) { entry.feedback.Stop(); entry.feedback.gameObject.SetActive(false); }
            }
        }
        public Entry Find(MenuUiKey key) => Array.Find(menus, entry => entry.menu == key);
        public static Entry For(Canvas canvas, MenuUiKey key) => canvas == null ? null :
            canvas.rootCanvas.GetComponentInChildren<MenuUiRegistry>(true)?.Find(key);
        public static Entry For(Component context)
        {
            if (context == null) return null;
            var owner = context.GetComponentInParent<MenuUiOwner>(true);
            if (owner != null) return For(context.GetComponentInParent<Canvas>(), owner.menu);
            string name = context.GetType().Name;
            var key = name.Contains("Forge") ? MenuUiKey.Forge : name.Contains("Nest") ? MenuUiKey.Nest :
                name.Contains("Quest") ? MenuUiKey.Quest : name.Contains("Research") ? MenuUiKey.Research :
                name.Contains("Collection") ? MenuUiKey.Collection : name.Contains("Shop") ? MenuUiKey.Shop : MenuUiKey.Character;
            return For(context.GetComponentInParent<Canvas>(), key);
        }
    }
}
