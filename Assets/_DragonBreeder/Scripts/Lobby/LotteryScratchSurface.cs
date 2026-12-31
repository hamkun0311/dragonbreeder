using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Mesh-based alpha coating. Brushing removes real coating cells; there is no
    // client RNG and the already-authoritative prize stays underneath the mesh.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LotteryScratchSurface : MaskableGraphic, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const int Columns = 64, Rows = 32;
        [SerializeField] private LotteryScratchDust scratchDust;
        private readonly bool[] erased = new bool[Columns * Rows];
        private int erasedCount;
        private Vector2? previous;
        private bool revealed;
        public event Action Revealed;
        public float Coverage => (float)erasedCount / erased.Length;
        public bool IsRevealed => revealed;
        public void ResetSurface()
        { scratchDust?.ClearDust(); Array.Clear(erased, 0, erased.Length); erasedCount = 0; previous = null; revealed = false; raycastTarget = true; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (revealed) return;
            Rect r = rectTransform.rect; float w = r.width / Columns, h = r.height / Rows;
            for (int y = 0; y < Rows; y++) for (int x = 0; x < Columns; x++)
            {
                if (erased[y * Columns + x]) continue;
                float left = r.xMin + x * w, bottom = r.yMin + y * h;
                Color tintColor = color; float shade = (x + y) % 5 == 0 ? .88f : 1f;
                tintColor.r *= shade; tintColor.g *= shade; tintColor.b *= shade;
                Color32 tint = tintColor; int i = vh.currentVertCount;
                vh.AddVert(new Vector3(left, bottom), tint, Vector2.zero); vh.AddVert(new Vector3(left, bottom + h), tint, Vector2.up);
                vh.AddVert(new Vector3(left + w, bottom + h), tint, Vector2.one); vh.AddVert(new Vector3(left + w, bottom), tint, Vector2.right);
                vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
            }
        }
        public void OnPointerDown(PointerEventData e) { previous = null; Stroke(e); }
        public void OnBeginDrag(PointerEventData e) => Stroke(e);
        public void OnDrag(PointerEventData e) => Stroke(e);
        public void OnEndDrag(PointerEventData e) { previous = null; }
        private void Stroke(PointerEventData e)
        {
            if (revealed || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out Vector2 point)) return;
            if (!rectTransform.rect.Contains(point)) { previous = null; return; }
            ScratchLocalPoint(point); previous = point;
        }
        public void ScratchLocalPoint(Vector2 point)
        {
            if (revealed || !rectTransform.rect.Contains(point)) return;
            Rect r = rectTransform.rect; float radius = Mathf.Min(r.width, r.height) * .12f;
            float cellWidth = r.width / Columns, cellHeight = r.height / Rows;
            float radiusSquared = radius * radius;
            int countBeforeStroke = erasedCount;
            Vector2 from = previous ?? point; int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, point) / Mathf.Max(1, radius * .5f)));
            for (int step = 0; step <= steps; step++)
            {
                Vector2 p = Vector2.Lerp(from, point, (float)step / steps);
                int minX = Mathf.Max(0, Mathf.FloorToInt((p.x - radius - r.xMin) / cellWidth));
                int maxX = Mathf.Min(Columns - 1, Mathf.CeilToInt((p.x + radius - r.xMin) / cellWidth));
                int minY = Mathf.Max(0, Mathf.FloorToInt((p.y - radius - r.yMin) / cellHeight));
                int maxY = Mathf.Min(Rows - 1, Mathf.CeilToInt((p.y + radius - r.yMin) / cellHeight));
                int countBeforeStep = erasedCount;
                Vector2 clearedCenter = Vector2.zero;
                for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                {
                    int index = y * Columns + x; if (erased[index]) continue;
                    Vector2 cell = new Vector2(r.xMin + (x + .5f) * r.width / Columns, r.yMin + (y + .5f) * r.height / Rows);
                    if ((cell - p).sqrMagnitude > radiusSquared) continue;
                    erased[index] = true; erasedCount++;
                    clearedCenter += cell;
                }
                int cleared = erasedCount - countBeforeStep;
                if (cleared > 0)
                    scratchDust?.Emit(clearedCenter / cleared, radius * .8f);
            }
            if (Coverage >= .3f) Reveal();
            else if (erasedCount != countBeforeStroke) SetVerticesDirty();
        }
        public void Reveal(bool notify = true)
        { if (revealed) return; revealed = true; raycastTarget = false; previous = null; SetVerticesDirty(); if (notify) Revealed?.Invoke(); }
    }
}
