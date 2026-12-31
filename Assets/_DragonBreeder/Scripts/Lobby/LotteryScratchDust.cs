using System.Collections.Generic;
using DragonBreeder.PixelFX;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LotteryScratchDust : MaskableGraphic
    {
        private const int MaxBursts = 12;
        [SerializeField] private PixelFxPlayer sequence;
        [SerializeField, Min(0.01f)] private float widthInCoatingHeights = 1.05f;

        private struct Burst
        {
            public Vector2 origin;
            public float age;
            public float frameTime;
            public int frame;
        }

        private readonly List<Burst> bursts = new List<Burst>(MaxBursts);

        public override Texture mainTexture =>
            sequence != null && sequence.frames != null && sequence.frames.Length > 0 && sequence.frames[0] != null
                ? sequence.frames[0].texture : base.mainTexture;

        internal void Emit(Vector2 coatingPoint, float spacing)
        {
            if (!isActiveAndEnabled || sequence == null || sequence.frames == null || sequence.frames.Length == 0)
                return;

            Vector2 origin = rectTransform.InverseTransformPoint(transform.parent.TransformPoint(coatingPoint));
            foreach (var burst in bursts)
            {
                if (burst.age < 0.055f && (burst.origin - origin).sqrMagnitude < spacing * spacing)
                    return;
            }

            if (bursts.Count == MaxBursts)
                bursts.RemoveAt(0);
            bursts.Add(new Burst { origin = origin });
            SetVerticesDirty();
        }

        internal void ClearDust()
        {
            if (bursts.Count == 0) return;
            bursts.Clear();
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            ClearDust();
            base.OnDisable();
        }

        private void Update()
        {
            if (bursts.Count == 0) return;
            float delta = Time.unscaledDeltaTime;
            bool framesChanged = false;
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var burst = bursts[i];
                burst.age += delta;
                burst.frameTime += delta;
                while (burst.frame < sequence.frames.Length)
                {
                    float duration = sequence.durations != null && burst.frame < sequence.durations.Length
                        ? Mathf.Max(0.001f, sequence.durations[burst.frame]) : 1f / 30f;
                    if (burst.frameTime < duration) break;
                    burst.frameTime -= duration;
                    burst.frame++;
                    framesChanged = true;
                }

                if (burst.frame == sequence.frames.Length)
                    bursts.RemoveAt(i);
                else
                    bursts[i] = burst;
            }

            if (framesChanged) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (bursts.Count == 0) return;
            Texture texture = mainTexture;
            Color32 tint = color;
            foreach (var burst in bursts)
            {
                Sprite sprite = sequence.frames[burst.frame];
                if (sprite == null) continue;
                Rect frame = sprite.rect;
                float scale = rectTransform.rect.height * widthInCoatingHeights / frame.width;
                Vector2 min = burst.origin - sprite.pivot * scale;
                Vector2 max = min + frame.size * scale;
                int first = mesh.currentVertCount;
                mesh.AddVert(min, tint, new Vector2(frame.xMin / texture.width, frame.yMin / texture.height));
                mesh.AddVert(new Vector2(min.x, max.y), tint, new Vector2(frame.xMin / texture.width, frame.yMax / texture.height));
                mesh.AddVert(max, tint, new Vector2(frame.xMax / texture.width, frame.yMax / texture.height));
                mesh.AddVert(new Vector2(max.x, min.y), tint, new Vector2(frame.xMax / texture.width, frame.yMin / texture.height));
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
