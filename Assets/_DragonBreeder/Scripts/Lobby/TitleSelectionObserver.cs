using DragonBreeder.Title;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonBreeder.Lobby
{
    public sealed class TitleSelectionObserver : MonoBehaviour
    {
        private static int selectedIndex = -1;
        private TitleSceneController titleController;

        public static bool TryGetSelectedIndex(out int index)
        {
            index = selectedIndex;
            return index >= 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            selectedIndex = -1;
            var observer = new GameObject(nameof(TitleSelectionObserver));
            DontDestroyOnLoad(observer);
            observer.AddComponent<TitleSelectionObserver>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindTitleController();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            FindTitleController();
        }

        private void FindTitleController()
        {
            titleController = FindFirstObjectByType<TitleSceneController>();
            CaptureSelection();
        }

        private void Update()
        {
            CaptureSelection();
        }

        private void CaptureSelection()
        {
            if (titleController != null)
            {
                int current = titleController.SelectedIndex;
                if (selectedIndex == current) return;
                selectedIndex = current;
                PlayerPrefs.SetInt("LobbyPreview.Class", current);
                PlayerPrefs.Save();
            }
        }
    }
}
