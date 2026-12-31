using System;
using TMPro;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [DisallowMultipleComponent]
    public sealed class CurrencyRollingNumber : MonoBehaviour
    {
        public TMP_Text label, outgoing, incoming;
        public GameObject viewport;
        [Range(12, 60)] public float ticksPerSecond = 30;
        [Range(4, 80)] public float rollDistance = 38;
        private double from, displayed;
        private long target, lastGlyph;
        private float elapsed, duration, delay, tickElapsed;
        private bool running, labelWasEnabled;
        private Vector2 outgoingHome, incomingHome;
        public long Target => target;
        public long Displayed => (long)Math.Round(displayed);
        public bool IsAnimating => running;
        private void Awake()
        {
            labelWasEnabled = label != null && label.enabled;
            if (outgoing != null) outgoingHome = outgoing.rectTransform.anchoredPosition;
            if (incoming != null) incomingHome = incoming.rectTransform.anchoredPosition;
            if (viewport != null) viewport.SetActive(false);
        }
        public void Snap(long value)
        {
            target = value; displayed = from = value; lastGlyph = value; running = false;
            if (label != null) { label.text = value.ToString("N0"); label.enabled = labelWasEnabled; }
            if (viewport != null) viewport.SetActive(false);
            if (outgoing != null) outgoing.rectTransform.anchoredPosition = outgoingHome;
            if (incoming != null) incoming.rectTransform.anchoredPosition = incomingHome;
        }
        public void AnimateTo(long value, float seconds, float wait)
        {
            if (value == target && running) return;
            if (value == Displayed) { Snap(value); return; }
            if (running) wait = Mathf.Min(wait, Mathf.Max(0, delay - elapsed));
            from = displayed; target = value; elapsed = 0; duration = Mathf.Max(.05f, seconds); delay = Mathf.Max(0, wait);
            tickElapsed = 1 / Mathf.Max(1, ticksPerSecond); lastGlyph = Displayed; running = true;
        }
        private void Update() => Tick(Time.unscaledDeltaTime);
        public void Tick(float delta)
        {
            if (!running) return;
            elapsed += Mathf.Max(0, delta);
            if (elapsed < delay) return;
            float t = Mathf.Clamp01((elapsed - delay) / duration);
            if (t >= 1) { Snap(target); return; }
            displayed = from + (target - from) * (1 - Math.Pow(1 - t, 3));
            long next = Displayed;
            if (viewport == null || outgoing == null || incoming == null) { if (label != null) label.text = next.ToString("N0"); return; }
            if (!viewport.activeSelf) { viewport.SetActive(true); label.enabled = false; outgoing.text = incoming.text = lastGlyph.ToString("N0"); }
            tickElapsed += delta;
            float period = 1 / Mathf.Max(1, ticksPerSecond);
            if (tickElapsed >= period && next != lastGlyph)
            {
                outgoing.text = lastGlyph.ToString("N0"); incoming.text = next.ToString("N0"); lastGlyph = next; tickElapsed = 0;
            }
            float u = Mathf.Clamp01(tickElapsed / period), direction = target >= from ? 1 : -1;
            outgoing.rectTransform.anchoredPosition = outgoingHome + new Vector2(0, direction * rollDistance * u);
            incoming.rectTransform.anchoredPosition = incomingHome + new Vector2(0, direction * rollDistance * (u - 1));
        }
        private void OnDisable() { if (label != null) Snap(target); }
    }
}
