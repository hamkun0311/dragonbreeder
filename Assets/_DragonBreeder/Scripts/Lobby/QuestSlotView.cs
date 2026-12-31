using System;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class QuestSlotView : MonoBehaviour
    {
        public Button selectButton, claimButton, adButton, unlockButton;
        public Image frame, portrait, progress;
        public TMP_Text heading, dragonInfo, timer, gold, lockTitle, unlockCost;
        public GameObject lockedPanel;

        public void Render(int index, DragonBreederQuestSlot state, DragonBreederDragon dragon,
            QuestScreenController owner, bool ready, bool busy, bool ads)
        {
            bool unlocked = state.unlocked;
            lockedPanel.SetActive(!unlocked);
            foreach (var item in new Component[] { heading, frame, dragonInfo, timer, gold, claimButton, adButton })
                item.gameObject.SetActive(unlocked);
            progress.transform.parent.gameObject.SetActive(unlocked);
            heading.text = "슬롯 " + (index + 1);
            selectButton.interactable = unlocked && ready && !busy;
            GradeSlotAppearance.BindFrame(frame, owner.Frame(dragon?.grade));
            GradeSlotAppearance.Apply(frame, dragon?.grade, dragon != null);
            portrait.sprite = owner.Icon(dragon);
            portrait.enabled = portrait.sprite != null;
            dragonInfo.text = dragon == null ? (string.IsNullOrEmpty(state.dragonId) ? "드래곤 배치" : "드래곤 정보 확인 중") : owner.DragonName(dragon) + " · Lv." + dragon.level;
            double seconds = Math.Max(0, Math.Min(QuestRules.MaxSeconds, state.productionSeconds));
            long hourly = string.IsNullOrEmpty(state.dragonId) ? 0 : Math.Max(0, state.hourlyGold);
            timer.text = "시간당 골드 " + hourly.ToString("N0");
            progress.fillAmount = (float)(seconds / QuestRules.MaxSeconds);
            gold.text = Math.Max(0, state.accruedGold).ToString("N0");
            claimButton.interactable = ready && !busy && unlocked && state.accruedGold > 0;
            adButton.interactable = claimButton.interactable && ads;
            lockTitle.text = "슬롯 " + (index + 1) + " 잠김";
            long cost = state.unlockCost > 0 ? state.unlockCost : QuestRules.UnlockCost(index);
            unlockCost.text = "해금  " + cost.ToString("N0") + " G";
            unlockButton.interactable = ready && !busy && owner.CanUnlock(index, cost);
        }
    }
}
