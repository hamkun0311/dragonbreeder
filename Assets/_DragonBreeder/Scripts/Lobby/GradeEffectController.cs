using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // All graphics are authored children. Runtime changes only state and animation progress.
    [DisallowMultipleComponent]
    public sealed class GradeEffectController : MonoBehaviour
    {
        [Min(.01f)] public float shineSpeed = 2f;
        [Min(0)] public float delayBetween = 3f;
        [SerializeField] private RectTransform bounds, shine;
        [SerializeField] private Image shineImage;
        [SerializeField] private GameObject effectMask;
        private bool owned;
        private float elapsed;
        private Vector2 origin;
        private bool captured;

        public static void Apply(Image frame, string grade, bool isOwned, Transform overlayHost = null)
        {
            GradeSlotAppearance.Apply(frame, grade, isOwned);
            if (!Application.isPlaying || frame == null) return;
            frame.GetComponent<GradeEffectController>()?.SetGradeEffect(grade, isOwned);
        }
        public void SetGradeEffect(string grade, bool isOwned)
        {
            bool restarting = !owned && isOwned;
            owned = isOwned;
            if (effectMask == null || shineImage == null || shine == null) return;
            if (!captured) { origin = shine.anchoredPosition; captured = true; }
            effectMask.SetActive(owned && isActiveAndEnabled);
            AuthoredGraphicStates.Apply(shineImage, grade?.Trim().ToUpperInvariant());
            if (restarting) elapsed = 0;
        }
        private void OnEnable() { elapsed = 0; if (effectMask != null) effectMask.SetActive(owned); }
        private void OnDisable()
        {
            if (captured && shine != null) shine.anchoredPosition = origin;
            if (effectMask != null) effectMask.SetActive(false);
        }
        private void LateUpdate()
        {
            if (!owned || shine == null || bounds == null) return;
            float duration = 1f / Mathf.Max(.01f, shineSpeed);
            elapsed = (elapsed + Time.unscaledDeltaTime) % (duration + Mathf.Max(0, delayBetween));
            var group = effectMask.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = elapsed < duration ? 1 : 0;
            if (elapsed >= duration) return;
            float angle = shine.localEulerAngles.z * Mathf.Deg2Rad;
            Vector2 size = shine.rect.size;
            float reach = (bounds.rect.width + size.x * Mathf.Abs(Mathf.Cos(angle)) + size.y * Mathf.Abs(Mathf.Sin(angle))) * .5f;
            shine.anchoredPosition = origin + new Vector2(Mathf.Lerp(-reach, reach, elapsed / duration), 0);
        }
    }
}
