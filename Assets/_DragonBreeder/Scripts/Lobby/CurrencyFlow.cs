using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DragonBreeder.Lobby
{
    // Presentation context only. No balances, gameplay random state or requests are changed here.
    public static class CurrencyFlow
    {
        public sealed class Origin
        {
            public readonly Vector2 normalized;
            public Origin(Vector2 normalized) { this.normalized = normalized; }
        }
        public sealed class Change
        {
            public int goldBefore, rubyBefore, goldAfter, rubyAfter;
            public Origin origin;
            public string[] codexForms;
        }
        private sealed class Scope : IDisposable
        {
            private readonly Origin previous;
            public Scope(Origin value) { previous = Current; Current = value; }
            public void Dispose() { Current = previous; }
        }
        public static Origin Current { get; private set; }
        public static event Action<Change> Applied;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Current = null; Applied = null; }
        public static IDisposable Use(Origin origin) => new Scope(origin ?? Current);
        public static IDisposable Use(Component anchor) => Use(Capture(anchor));
        public static Origin Capture(Component anchor)
        {
            var rect = anchor == null ? null : anchor.transform as RectTransform;
            var canvas = rect == null ? null : rect.GetComponentInParent<Canvas>()?.rootCanvas;
            var root = canvas == null ? null : canvas.transform as RectTransform;
            if (root == null || root.rect.width <= 0 || root.rect.height <= 0) return null;
            var point = root.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            return new Origin(new Vector2((point.x - root.rect.xMin) / root.rect.width, (point.y - root.rect.yMin) / root.rect.height));
        }
        public static Origin CaptureSelected() => Capture(EventSystem.current?.currentSelectedGameObject?.GetComponent<RectTransform>());
        public static Action Preserve(Action action)
        {
            var origin = Current;
            return () => { using (Use(origin)) action(); };
        }
        public static void Notify(int goldBefore, int rubyBefore, int goldAfter, int rubyAfter, Origin origin, string[] codexForms)
        {
            if (goldBefore == goldAfter && rubyBefore == rubyAfter) return;
            try { Applied?.Invoke(new Change { goldBefore = goldBefore, rubyBefore = rubyBefore, goldAfter = goldAfter,
                rubyAfter = rubyAfter, origin = origin, codexForms = codexForms }); }
            catch (Exception error) { Debug.LogException(error); } // presentation must never interrupt a transaction
        }
    }
}
