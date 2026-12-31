using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class NestHatchSlotView : MonoBehaviour
    {
        public Button button;
        public Button hatchButton, skipButton;
        public TMP_Text hatchLabel, hatchCost, skipCost;
        public GameObject hatchGoldIcon;
        public TMP_Text heading, status;
        public Image egg;
        public Outline selection;
        public void Render(int index, bool selected, bool unlocked, bool canUnlock, bool busy, NestJobView job, CharacterUiIconCatalog icons)
        {
            heading.text = (selected ? "▶ 선택 · " : "") + (index + 1) + "번 부화 슬롯\n" +
                (!unlocked ? "잠김" : job == null ? "비어 있음" : job.remainingSeconds <= 0 ? "부화 완료" : "부화 중 · " + job.eggGrade + "등급 알");
            status.text = !unlocked ? "잠김" : job == null ? "+" :
                job.remainingSeconds <= 0 ? "완료" : "";
            button.interactable = !busy && unlocked;
            selection.enabled = selected;
            egg.sprite = job == null ? null : icons?.EggFor(job.eggGrade);
            egg.enabled = egg.sprite != null;
            GradeSlotAppearance.Apply(GetComponent<Image>(), job?.eggGrade, job != null);
        }
    }
}
