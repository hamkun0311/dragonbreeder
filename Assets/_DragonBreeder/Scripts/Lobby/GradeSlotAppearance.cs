using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Saved on slot templates. The Image and its RectTransform remain directly editable.
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class GradeSlotAppearance : MonoBehaviour
    {
        public GradeSlotPalette palette;
        [Tooltip("Editor preview; live inventory bindings supply the grade in Play Mode.")]
        public string previewGrade;
        public bool previewOccupied;

        public static void BindFrame(Image frame, Sprite fallback)
        {
            if(frame!=null && frame.GetComponent<AuthoredGraphicStates>()==null)frame.sprite=fallback;
        }

        public static void Apply(Image frame, string grade, bool occupied)
        {
            if (frame == null) return;
            var view = frame.GetComponent<GradeSlotAppearance>();
            if (view != null && Application.isPlaying)
            {
                view.previewGrade = grade;
                view.previewOccupied = occupied;
            }
            AuthoredGraphicStates.Apply(frame, occupied ? grade?.Trim().ToUpperInvariant() : "Empty");
        }
    }
}
