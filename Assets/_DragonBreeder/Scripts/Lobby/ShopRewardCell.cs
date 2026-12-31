using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ShopRewardCell : MonoBehaviour
    {
        public Image frame, icon;
        public TMP_Text nameLabel, quantity;
        public Button button;
        public void Render(ShopReward reward, Sprite border, bool large = false)
        {
            GradeSlotAppearance.BindFrame(frame, border); icon.sprite = reward.icon; icon.enabled = icon.sprite != null;
            nameLabel.text = reward.name; quantity.text = "×" + reward.quantity.ToString("N0");
            GradeEffectController.Apply(frame, reward.grade, true);
        }
    }
}
