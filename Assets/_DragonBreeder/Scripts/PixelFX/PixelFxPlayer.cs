using UnityEngine;

namespace DragonBreeder.PixelFX
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PixelFxPlayer : MonoBehaviour
    {
        public Sprite[] frames;
        public float[] durations;
        public bool loop;
        public bool useUnscaledTime = true;
        public int CurrentFrame { get; private set; }
        public int CompletedLoops { get; private set; }
        public bool IsComplete { get; private set; }
        SpriteRenderer target;
        float elapsed;
        void OnEnable() { target = GetComponent<SpriteRenderer>(); Restart(); }
        public void Restart()
        {
            elapsed = 0; CurrentFrame = 0; CompletedLoops = 0; IsComplete = false;
            if (target == null) target = GetComponent<SpriteRenderer>();
            Show();
        }
        void Show() { target.sprite = frames != null && frames.Length > 0 ? frames[CurrentFrame] : null; }
        void Update()
        {
            if (IsComplete || frames == null || frames.Length == 0) return;
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            // Bounded by a clamped delta: long background pauses never run an unbounded loop.
            elapsed = Mathf.Min(elapsed, 1f);
            while (elapsed >= Duration())
            {
                elapsed -= Duration();
                if (++CurrentFrame >= frames.Length)
                {
                    if (!loop) { CurrentFrame = frames.Length - 1; IsComplete = true; target.sprite = null; return; }
                    CurrentFrame = 0; CompletedLoops++;
                }
                Show();
            }
        }
        float Duration() => durations != null && CurrentFrame < durations.Length ? Mathf.Max(.001f, durations[CurrentFrame]) : 1f / 30f;
    }
}
