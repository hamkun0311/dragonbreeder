using System;
using DragonBreeder.Lobby;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    public static class InventoryVirtualGridVerification
    {
        public static object Run()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Run this temporary grid check in Play Mode.");
            var root = new GameObject("Temporary inventory grid check", typeof(RectTransform), typeof(ScrollRect));
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var viewport = (RectTransform)root.transform; viewport.sizeDelta = new Vector2(400, 240);
                var child = new GameObject("Temporary content", typeof(RectTransform), typeof(GridLayoutGroup)); child.transform.SetParent(root.transform, false);
                var content = (RectTransform)child.transform; content.pivot = new Vector2(0, 1); content.sizeDelta = new Vector2(400, 240);
                var scroll = root.GetComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
                var layout = child.GetComponent<GridLayoutGroup>(); layout.cellSize = new Vector2(80, 80); layout.spacing = new Vector2(10, 10); layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount; layout.constraintCount = 4;
                var grid = new InventoryVirtualGrid(content, scroll); int repaints = 0;
                grid.Configure(500, () => repaints++);
                if (grid.PoolSize != 20 || grid.First != 0) throw new Exception("Unexpected initial virtual window.");
                content.anchoredPosition = new Vector2(0, 5000); scroll.onValueChanged.Invoke(Vector2.zero);
                if (grid.First <= 0 || grid.First >= 480) throw new Exception("Middle scroll did not update window.");
                content.anchoredPosition = new Vector2(0, 100000); scroll.onValueChanged.Invoke(Vector2.zero);
                if (grid.First + grid.PoolSize != 500) throw new Exception("Final inventory item is unreachable.");
                var cell = new GameObject("Temporary pooled cell", typeof(RectTransform)); cell.transform.SetParent(content, false);
                grid.Position(19, (RectTransform)cell.transform);
                if (((RectTransform)cell.transform).anchoredPosition.y >= 0) throw new Exception("Invalid cell position.");
                grid.Restore(); if (!layout.enabled) throw new Exception("Sale layout was not restored.");
                return new { items = 500, pooledCells = grid.PoolSize, repaints, passed = true };
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
