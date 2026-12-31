using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class CollectionCardView : MonoBehaviour
    {
        public Button button;
        public Image portrait;
        public Image rubyRewardIcon;
        public TMP_Text numberLabel, nameLabel;
        public void Render(CollectionEntry entry, bool discovered, bool adultRewardPaid = false)
        {
            portrait.sprite = entry.thumbnail;
            portrait.enabled = portrait.sprite != null;
            if (!AuthoredGraphicStates.Apply(portrait, discovered ? null : "Undiscovered") && !discovered) portrait.enabled = false;
            if(discovered && entry.thumbnail==null)portrait.enabled=false;
            numberLabel.text = "No." + entry.number.ToString("000");
            nameLabel.text = discovered ? entry.displayName : "???";
            button.interactable = discovered;
            if (rubyRewardIcon != null) rubyRewardIcon.gameObject.SetActive(entry.stage == "adult" && !adultRewardPaid);
        }
    }
}
