using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class CollectionIllustrationView : MonoBehaviour
    {
        public Image illustration, placeholderPortrait;
        public GameObject placeholder;
        public TMP_Text heading;
        [Tooltip("Full-screen touch target. The illustration closes when tapped.")]
        public Button closeButton;

        public void Show(CollectionEntry entry)
        {
            heading.text = "No." + entry.number.ToString("000") + "  " + entry.displayName;
            bool hasArt = entry.illustration != null;
            illustration.sprite = entry.illustration;
           
            illustration.gameObject.SetActive(hasArt);
            placeholder.SetActive(!hasArt);
            placeholderPortrait.sprite = entry.thumbnail;
            placeholderPortrait.enabled = entry.thumbnail != null;
            gameObject.SetActive(true);
        }
    }
}
