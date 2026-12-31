using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ResearchCardView : MonoBehaviour
    {
        public Button button;
        public Image frame, icon;
        public TMP_Text title, level, fragments;
        public GameObject selected, available;

        public void Render(ResearchDefinition definition, ResearchState state, Sprite border,
            long owned, bool isSelected, bool canResearch)
        {
            GradeSlotAppearance.BindFrame(frame, border);
            icon.sprite = definition.icon;
            icon.enabled = definition.icon != null;
            title.text = definition.displayName;
            level.text = state == null ? "Lv.—" : state.maxLevel ? "MAX" : "Lv." + state.level;
            fragments.text = state != null && state.hasQuote ? owned.ToString("N0") + " / " + state.requiredFragments.ToString("N0") : owned.ToString("N0") + " / —";
            AuthoredGraphicStates.Apply(fragments, state != null && state.hasQuote && owned < state.requiredFragments ? "Insufficient" : null);
            selected.SetActive(isSelected);
            available.SetActive(canResearch);
            GradeEffectController.Apply(frame, definition.grade, true);
        }
    }
}
