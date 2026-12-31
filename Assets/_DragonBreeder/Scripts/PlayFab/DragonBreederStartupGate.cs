using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Backend
{
    /// <summary>
    /// Covers Title before its first rendered frame until the account's profile is known.
    /// This is created at runtime, so the existing Title and Lobby scenes stay untouched.
    /// </summary>
    public sealed class DragonBreederStartupGate : MonoBehaviour
    {
        private static DragonBreederStartupGate instance;
        private GameObject cover;
        private GameObject fallbackCover;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInstance()
        {
            if (instance != null) return;
            var host = new GameObject(nameof(DragonBreederStartupGate));
            DontDestroyOnLoad(host);
            host.AddComponent<DragonBreederStartupGate>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            CreateCover();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (cover != null) cover.SetActive(false);
            cover = null;
            foreach(var root in scene.GetRootGameObjects()) {
                var authored=root.GetComponentInChildren<StartupLoadingCover>(true);
                if(authored!=null){cover=authored.gameObject;break;}
            }
            if(cover==null) cover=fallbackCover;
            if (scene.name == "Title_Scene" || scene.name == "Lobby_Scene") Show();
            else Hide();
        }

        public static void Show()
        {
            if (instance == null || instance.cover == null) return;
            instance.cover.SetActive(true);
        }

        public static void Hide()
        {
            if (instance != null && instance.cover != null) instance.cover.SetActive(false);
        }

        private void CreateCover()
        {
            var prefab=Resources.Load<StartupLoadingCover>("UI/StartupLoadingCover");
            if(prefab==null)return;
            fallbackCover=Instantiate(prefab,transform,false).gameObject;
            cover=fallbackCover; cover.SetActive(false);
        }
#if UNITY_EDITOR
        public static GameObject CreateAuthoringCover()
        {
            var host=new GameObject("Startup cover authoring");
            var gate=host.AddComponent<DragonBreederStartupGate>();
            gate.BuildAuthoringCover();
            var result=gate.cover;result.transform.SetParent(null,false);
            result.AddComponent<StartupLoadingCover>();
            DestroyImmediate(host);result.SetActive(false);return result;
        }
        private void BuildAuthoringCover()
        {
            cover = new GameObject("LoadingCover", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            cover.transform.SetParent(transform, false);
            var canvas = cover.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var scaler = cover.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(cover.transform, false);
            var backgroundRect = background.GetComponent<RectTransform>();
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;
            var image = background.GetComponent<Image>();
            DragonBreeder.UI.LoadingScreenSettings.ApplyStartupBackground(image);

            var label = new GameObject("LoadingText", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(background.transform, false);
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0.1f, 0.4f);
            labelRect.anchorMax = new Vector2(0.9f, 0.6f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var text = label.GetComponent<TextMeshProUGUI>();
            text.text = "Loading...";
            text.fontSize = 38f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
        }
#endif
    }
}
