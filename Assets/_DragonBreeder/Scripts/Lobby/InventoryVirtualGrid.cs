using System;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Uses the authored grid metrics; only the runtime content and pooled cells move.
    public sealed class InventoryVirtualGrid
    {
        private readonly RectTransform content;
        private readonly ScrollRect scroll;
        private readonly GridLayoutGroup grid;
        private readonly ContentSizeFitter fitter;
        private readonly bool originalGridEnabled, originalFitterEnabled;
        private Action render;
        private int count, columns, first;
        private bool active;
        public int First => first;
        public int PoolSize { get; private set; }
        public InventoryVirtualGrid(RectTransform content, ScrollRect scroll)
        {
            this.content = content; this.scroll = scroll;
            grid = content.GetComponent<GridLayoutGroup>(); fitter = content.GetComponent<ContentSizeFitter>();
            originalGridEnabled = grid != null && grid.enabled; originalFitterEnabled = fitter != null && fitter.enabled;
            if (scroll != null) scroll.onValueChanged.AddListener(OnScroll);
        }
        public void Configure(int total, Action repaint)
        {
            count = total; render = repaint;
            if (grid == null || scroll == null || grid.startCorner != GridLayoutGroup.Corner.UpperLeft || grid.startAxis != GridLayoutGroup.Axis.Horizontal)
            { active = false; first = 0; PoolSize = total; render(); return; }
            active = true; grid.enabled = false; if (fitter != null) fitter.enabled = false;
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? Math.Max(1, grid.constraintCount) :
                Math.Max(1, Mathf.FloorToInt((content.rect.width - grid.padding.horizontal + grid.spacing.x) / Math.Max(1, grid.cellSize.x + grid.spacing.x)));
            int rows = (total + columns - 1) / columns;
            float height = grid.padding.vertical + rows * grid.cellSize.y + Math.Max(0, rows - 1) * grid.spacing.y;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            PoolSize = Math.Min(total, columns * (Mathf.CeilToInt(viewport.rect.height / Math.Max(1, grid.cellSize.y + grid.spacing.y)) + 2));
            UpdateFirst(); render();
        }
        private void OnScroll(Vector2 ignored)
        {
            if (!active) return;
            int previous = first; UpdateFirst(); if (previous != first) render?.Invoke();
        }
        private void UpdateFirst()
        {
            float offset = Math.Max(0, content.anchoredPosition.y - grid.padding.top);
            int row = Mathf.FloorToInt(offset / Math.Max(1, grid.cellSize.y + grid.spacing.y));
            int maxRow = Math.Max(0, (count - PoolSize + columns - 1) / columns);
            first = Math.Min(row, maxRow) * columns;
        }
        public void Position(int index, RectTransform cell)
        {
            if (!active) return;
            int absolute = first + index;
            cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0, 1);
            cell.sizeDelta = grid.cellSize;
            float used = columns * grid.cellSize.x + (columns - 1) * grid.spacing.x;
            int horizontalAlignment = (int)grid.childAlignment % 3;
            float extra = Math.Max(0, content.rect.width - grid.padding.horizontal - used) * horizontalAlignment / 2f;
            cell.anchoredPosition = new Vector2(grid.padding.left + extra + absolute % columns * (grid.cellSize.x + grid.spacing.x),
                -grid.padding.top - absolute / columns * (grid.cellSize.y + grid.spacing.y));
        }
        public void Restore()
        {
            active = false; first = 0; if (grid != null) grid.enabled = originalGridEnabled; if (fitter != null) fitter.enabled = originalFitterEnabled;
        }
    }
}
