using UnityEngine;

namespace DragonBreeder.Title
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class TitleContentFitter : MonoBehaviour
    {
        [SerializeField] private RectTransform canvasRect;
        private RectTransform content;
        private Rect lastSafeArea;
        private Vector2Int lastScreen;
        private Vector2 lastCanvasSize;

        private void Awake() => content = (RectTransform)transform;
        private void OnEnable() => Apply();

        private void Update()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size != lastScreen || Screen.safeArea != lastSafeArea || canvasRect.rect.size != lastCanvasSize) Apply();
        }

        private void Apply()
        {
            if (content == null) content = (RectTransform)transform;
            if (canvasRect == null || Screen.width <= 0 || Screen.height <= 0) return;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastSafeArea = Screen.safeArea;
            lastCanvasSize = canvasRect.rect.size;
            float safeWidth = canvasRect.rect.width * lastSafeArea.width / Screen.width;
            float safeHeight = canvasRect.rect.height * lastSafeArea.height / Screen.height;
            float scale = Mathf.Min(1f, safeWidth / 1080f, safeHeight / 1920f);
            content.localScale = new Vector3(scale, scale, 1f);
            content.anchoredPosition = new Vector2(
                (lastSafeArea.center.x / Screen.width - 0.5f) * canvasRect.rect.width,
                (lastSafeArea.center.y / Screen.height - 0.5f) * canvasRect.rect.height);
        }
    }
}
