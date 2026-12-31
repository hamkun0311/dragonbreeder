using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Scene-authored result view, separate from the Collection viewer's state.
    public sealed class NestHatchResultView : MonoBehaviour
    {
        public Image illustration, placeholderPortrait;
        public GameObject placeholder;
        public TMP_Text heading;
        [Tooltip("Full-screen touch target. The illustration closes when tapped.")]
        public Button closeButton;
        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
        }
        public void Show(DragonBreederDragon dragon, CollectionCatalog catalog, CharacterUiIconCatalog icons)
        {
            if (dragon == null) return;
            string species = DragonCodexHistory.CanonicalSpecies(dragon.speciesId);
            var entry = catalog?.entries?.FirstOrDefault(e => DragonCodexHistory.CanonicalSpecies(e.species) == species && e.stage == "baby");
            var art = entry?.illustration;
            heading.text = "부화 완료\n" + dragon.grade + "등급 " + (entry?.displayName ?? dragon.speciesId) + "  Lv." + dragon.level;
            illustration.sprite = art;
            illustration.gameObject.SetActive(art != null);
            placeholder.SetActive(art == null);
            placeholderPortrait.sprite = entry?.thumbnail ?? icons?.Dragon(dragon.speciesId + "_baby");
            placeholderPortrait.enabled = placeholderPortrait.sprite != null;
            gameObject.SetActive(true);
        }
    }
}
