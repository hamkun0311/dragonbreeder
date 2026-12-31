using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ForgeResultFeedback : MonoBehaviour
    {
        public UiConfettiBurst successBurst;
        public Image failureDim;
        public DragonBreeder.PixelFX.PixelFxUiSequence successPixelFx, failurePixelFx;
        [Min(.01f)] public float successDuration = .5f, failureDuration = .35f;
        [Min(0)] public float shakePixels = 12, shakeFrequency = 32;
        private Transform shakeTarget;
        private Vector3 restPosition;
        private Color dimColor;
        private float elapsed;
        private bool running, success, capturedAppearance;
        private Canvas overlayCanvas;
        private bool overlayActive, previousOverride;
        private int previousSortingOrder;

        private void CaptureAppearance() { if (!capturedAppearance) { if(failureDim!=null)dimColor=failureDim.color; capturedAppearance=true; } }
        private void Awake() { CaptureAppearance(); Stop(); }
        private void OnDisable() => Stop();
        public static void PlayFor(ForgeScreenController forge, bool succeeded)
            => PlayFor(forge, forge.screen.transform, succeeded);

        public static void PlayFor(Component context, Transform target, bool succeeded, int? overlaySortingOrder = null)
        {
            var canvas = context.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) return;
            var feedback = MenuUiRegistry.For(context)?.feedback ?? canvas.GetComponentInChildren<ForgeResultFeedback>(true);
            if (feedback == null) {
                var prefab = Resources.Load<ForgeResultFeedback>("UI/ForgeResultFeedback");
                if (prefab == null) return;
                feedback = Instantiate(prefab, canvas.transform, false);
            }
            feedback.Play(target, succeeded, overlaySortingOrder);
        }
        public void Play(Transform target, bool succeeded, int? overlaySortingOrder = null)
        {
            Stop();
            // First activation can invoke Awake/Stop. Finish it before arming playback.
            gameObject.SetActive(true);
            if (!isActiveAndEnabled) return;
            if (overlaySortingOrder.HasValue) {
                overlayCanvas = GetComponent<Canvas>();
                if (overlayCanvas == null) overlayCanvas = gameObject.AddComponent<Canvas>();
                previousOverride = overlayCanvas.overrideSorting; previousSortingOrder = overlayCanvas.sortingOrder;
                overlayCanvas.overrideSorting = true; overlayCanvas.sortingOrder = overlaySortingOrder.Value; overlayActive = true;
            }
            shakeTarget = target; if (target != null) restPosition = target.localPosition;
            success = succeeded; elapsed = 0; running = true;
            transform.SetAsLastSibling();
            if (successBurst != null) { successBurst.gameObject.SetActive(success && successPixelFx == null); if (success && successPixelFx == null) successBurst.Burst(successDuration); }
            if (successPixelFx != null) { successPixelFx.gameObject.SetActive(success); if (success) successPixelFx.Sample(0); }
            if (failurePixelFx != null) { failurePixelFx.gameObject.SetActive(!success); if (!success) failurePixelFx.Sample(0); }
            if (failureDim != null) { failureDim.gameObject.SetActive(!success); failureDim.color = new Color(dimColor.r, dimColor.g, dimColor.b, 0); }
        }
        private void Update() => Tick(Time.unscaledDeltaTime);
        internal void Tick(float deltaTime)
        {
            if (!running) return;
            if (shakeTarget == null || !shakeTarget.gameObject.activeInHierarchy) { Stop(); return; }
            elapsed += deltaTime;
            float duration = Mathf.Max(.01f, success ? successDuration : failureDuration);
            float t = Mathf.Clamp01(elapsed / duration);
            var sequence = success ? successPixelFx : failurePixelFx;
            if (sequence != null) sequence.Sample(t);
            if (!success) {
                float strength = shakePixels * (1 - t);
                shakeTarget.localPosition = restPosition + new Vector3(Mathf.Sin(elapsed * shakeFrequency * 2 * Mathf.PI), Mathf.Sin(elapsed * shakeFrequency * 2.7f * Mathf.PI) * .6f) * strength;
                if (failureDim != null) { var tint = dimColor; tint.a *= Mathf.Sin(Mathf.PI * t); failureDim.color = tint; }
            }
            if (t >= 1) Stop();
        }
        public void Stop()
        {
            CaptureAppearance();
            if (overlayActive && overlayCanvas != null) { overlayCanvas.overrideSorting = previousOverride; overlayCanvas.sortingOrder = previousSortingOrder; }
            overlayActive = false;
            if (running && shakeTarget != null) shakeTarget.localPosition = restPosition;
            running = false; shakeTarget = null;
            if (successBurst != null) successBurst.gameObject.SetActive(false);
            if (successPixelFx != null) successPixelFx.gameObject.SetActive(false);
            if (failurePixelFx != null) failurePixelFx.gameObject.SetActive(false);
            if (failureDim != null) { failureDim.gameObject.SetActive(false); if (Application.isPlaying) failureDim.color = dimColor; }
        }
    }
}
