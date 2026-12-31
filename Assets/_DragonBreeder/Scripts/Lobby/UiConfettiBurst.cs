using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiConfettiBurst : MaskableGraphic
    {
        [Range(8, 160)] public int particleCount = 72;
        public float speed = 560, gravity = 680, particleSize = 10;
        public Color[] palette = { new Color(1, .22f, .36f), new Color(1, .78f, .15f), new Color(.25f, 1, .55f), new Color(.2f, .7f, 1), new Color(.8f, .35f, 1) };
        [Range(0, 1)] public float authoringPreviewProgress = .35f;
        private float elapsed, duration = .5f;
        private int seed;
        public void Burst(float seconds) { duration = Mathf.Max(.01f, seconds); elapsed = 0; seed++; SetVerticesDirty(); }
        private void Update() { if (Application.isPlaying) { elapsed += Time.unscaledDeltaTime; SetVerticesDirty(); } }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float t = Application.isPlaying ? Mathf.Clamp01(elapsed / duration) : authoringPreviewProgress;
            if (t >= 1 || palette == null || palette.Length == 0) return;
            // An independent RNG keeps presentation from consuming gameplay randomness.
            var random = new System.Random(seed + 731);
            int count = Mathf.Clamp(particleCount, 8, 160);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                float velocity = speed * (.45f + .55f * (float)random.NextDouble());
                float seconds = t * duration;
                var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * velocity * seconds;
                center.y -= gravity * seconds * seconds * .5f;
                float size = particleSize * (.6f + (float)random.NextDouble()) * (1 - t * .6f);
                float spin = angle + seconds * (i % 2 == 0 ? 12 : -12);
                var x = new Vector2(Mathf.Cos(spin), Mathf.Sin(spin)) * size;
                var y = new Vector2(-x.y, x.x) * .5f;
                Color tint = palette[i % palette.Length] * color; tint.a *= 1 - t;
                int start = vh.currentVertCount;
                vh.AddVert(center - x - y, tint, Vector2.zero); vh.AddVert(center - x + y, tint, Vector2.up);
                vh.AddVert(center + x + y, tint, Vector2.one); vh.AddVert(center + x - y, tint, Vector2.right);
                vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
