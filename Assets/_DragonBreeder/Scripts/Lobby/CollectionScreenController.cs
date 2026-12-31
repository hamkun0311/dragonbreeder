using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DragonBreeder.Lobby
{
    // Bind navigation after the older screen controllers have registered theirs.
    [DefaultExecutionOrder(200)]
    public sealed class CollectionScreenController : MonoBehaviour
    {
        public GameObject screen, collectionBackground, navigationSelection;
        public ForgeScreenController forge;
        public CharacterScreenController character;
        public NestScreenController nest;
        public QuestScreenController quest;
        public ResearchScreenController research;
        public CollectionCatalog catalog;
        public CollectionCardView cardPrefab;
        public RectTransform content;
        public ScrollRect scroll;
        public TMP_Text progressLabel;
        public CollectionIllustrationView viewer;
        private readonly Dictionary<string, CollectionCardView> cards = new Dictionary<string, CollectionCardView>();
        private DragonBreederPlayerDataService service;
        private string viewedId;
        private float viewerScrollPosition;

        private void Awake()
        {
            screen.SetActive(false); collectionBackground.SetActive(false); navigationSelection.SetActive(false);
            viewer.gameObject.SetActive(false);
            viewer.closeButton.onClick.AddListener(CloseViewer);
            Wire(screen.transform.Find("Close")?.GetComponent<Button>(), Close);
            foreach (var card in content.GetComponentsInChildren<CollectionCardView>(true)) BindCard(card.name, card);
        }
        private void Start()
        {
            Wire(Navigation("Bestiary"), Open);
            foreach (string name in new[] { "Character", "Forge", "Nest", "Quest", "Research" }) Wire(Navigation(name), Close);
        }
        private Button Navigation(string name) => transform.Find("BottomNavigation/HitboxContainer/Btn_" + name)?.GetComponent<Button>();
        private static void Wire(Button button, UnityEngine.Events.UnityAction action) { if (button != null) button.onClick.AddListener(action); }
        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) { service.DataChanged += Refresh; service.CodexRewardGranted += ShowRewardNotice; }
        }
        private void OnDisable() { if (service != null) { service.DataChanged -= Refresh; service.CodexRewardGranted -= ShowRewardNotice; } service = null; }
        private void ShowRewardNotice(int ruby)
        {
            if (screen.activeInHierarchy && ruby > 0) progressLabel.text += "  루비 +" + ruby;
        }
        private void Update()
        {
            if (!screen.activeInHierarchy || GetComponent<ShopScreenController>()?.IsOpen == true) return;
#if ENABLE_INPUT_SYSTEM
            bool back = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
#else
            bool back = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (!back) return;
            if (viewer.gameObject.activeSelf) CloseViewer(); else Close();
        }
        private void BindCard(string id, CollectionCardView card)
        {
            if (cards.ContainsKey(id) || !catalog.entries.Any(e => e.id == id)) return;
            cards.Add(id, card); card.button.onClick.AddListener(() => OpenIllustration(id));
        }
        public bool IsDiscovered(string id) => service?.Data?.DiscoveredDragonForms?.Contains(id) == true;
        public void Open()
        {
            LobbyPanelMessage.Reset(screen);
            CloseViewer();
            research?.Close(); quest?.Close(); nest?.Close(); forge.Close(); character.Close();
            forge.lobbyContent.SetActive(false); forge.normalBackground.SetActive(false);
            collectionBackground.SetActive(true); screen.SetActive(true); navigationSelection.SetActive(true);
            viewer.gameObject.SetActive(false); viewedId = null;
            scroll.enabled = true;
            Refresh();
        }
        public void Close()
        {
            if (!screen.activeSelf) return;
            service?.FlushLocalChanges(menu: MenuUiKey.Collection);
            viewer.gameObject.SetActive(false); viewedId = null; scroll.enabled = true;
            screen.SetActive(false); collectionBackground.SetActive(false); navigationSelection.SetActive(false);
            bool other = forge.screen.activeSelf || nest.screen.activeSelf || quest.screen.activeSelf || research.screen.activeSelf;
            forge.normalBackground.SetActive(!other);
            forge.lobbyContent.SetActive(!other && !character.panel.activeSelf);
        }
        public void Refresh()
        {
            if (!screen.activeSelf) return;
            int discovered = 0;
            foreach (var entry in catalog.entries.OrderBy(e => e.number))
            {
                if (!cards.TryGetValue(entry.id, out var card))
                {
                    card = Instantiate(cardPrefab, content); card.name = entry.id; BindCard(entry.id, card);
                }
                bool known = IsDiscovered(entry.id);
                bool paid = (service?.Data?.CodexRewards?.paidAdultForms ?? Array.Empty<string>()).Contains(entry.id);
                card.Render(entry, known, paid); if (known) discovered++;
            }
            progressLabel.text = "발견 " + discovered + " / " + catalog.entries.Length;
            if (viewedId != null && !IsDiscovered(viewedId)) CloseViewer();
        }
        public void OpenIllustration(string id)
        {
            var entry = catalog.entries.FirstOrDefault(e => e.id == id);
            if (!screen.activeInHierarchy || entry == null || !IsDiscovered(id)) return;
            if (!viewer.gameObject.activeSelf) viewerScrollPosition = scroll.verticalNormalizedPosition;
            scroll.StopMovement(); scroll.enabled = false;
            viewedId = id; viewer.Show(entry);
        }
        public void CloseViewer()
        {
            if (!viewer.gameObject.activeSelf) return;
            viewer.gameObject.SetActive(false); viewedId = null; scroll.enabled = true;
            scroll.verticalNormalizedPosition = viewerScrollPosition;
        }
    }
}
