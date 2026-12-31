using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed class CharacterUiSafeArea : MonoBehaviour
    {
        public RectTransform content;
        public RectTransform header;
        public RectTransform navigation;
        private Rect lastSafe;
        private float lastCanvasScale;
        private Vector2 contentPosition, headerPosition, navigationPosition;
        private Vector3 contentScale;

        private void Awake()
        {
            if (content != null) { contentPosition = content.anchoredPosition; contentScale = content.localScale; }
            if (header != null) headerPosition = header.anchoredPosition;
            if (navigation != null) navigationPosition = navigation.anchoredPosition;
            Apply();
        }

        private void Update()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (lastSafe != Screen.safeArea || canvas != null && !Mathf.Approximately(lastCanvasScale, canvas.scaleFactor)) Apply();
        }

        private void Apply()
        {
            lastSafe = Screen.safeArea;
            Canvas canvas = GetComponent<Canvas>();
            RectTransform canvasRect = transform as RectTransform;
            if (canvas == null || canvasRect == null) return;
            lastCanvasScale = canvas.scaleFactor;
            float factor = Mathf.Max(0.001f, canvas.scaleFactor);
            float left = lastSafe.xMin / factor;
            float right = (Screen.width - lastSafe.xMax) / factor;
            float bottom = lastSafe.yMin / factor;
            float top = (Screen.height - lastSafe.yMax) / factor;
            if (content != null)
            {
                float scale = Mathf.Min((canvasRect.rect.width - left - right) / canvasRect.rect.width,
                    (canvasRect.rect.height - top - bottom) / canvasRect.rect.height);
                content.localScale = contentScale * Mathf.Clamp01(scale);
                content.anchoredPosition = contentPosition + new Vector2((left - right) * 0.5f, (bottom - top) * 0.5f);
            }
            if (header != null) header.anchoredPosition = headerPosition + new Vector2(0, -top);
            if (navigation != null) navigation.anchoredPosition = navigationPosition + new Vector2(0, bottom);
        }
    }
}
