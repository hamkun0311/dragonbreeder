using System.Collections;
using DragonBreeder.Lobby;
using DragonBreeder.Title;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Backend
{
    /// <summary>Connects existing scenes to PlayerData without editing scene assets.</summary>
    public sealed class DragonBreederSceneBridge : MonoBehaviour
    {
        private static readonly string[] ClassIds = { "warrior", "archer", "wizard", "priest" };
        private static readonly string[] DragonIds =
        {
            "dark", "earth", "fire", "fog", "gold", "ice", "silver", "thunder", "time", "water", "wind"
        };
        private static readonly string[] DragonImageNames =
            { "Img_DragonLeft", "Img_DragonRight", "Img_DragonCenter" };

        private DragonBreederPlayerDataService service;
        private TitleSceneController titleController;
        private Button confirmButton;
        private bool creatingProfile;
        private bool changingScene;
        private bool startRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInstance()
        {
            var gameObject = new GameObject(nameof(DragonBreederSceneBridge));
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<DragonBreederSceneBridge>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(BindWhenReady());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (service != null) service.DataChanged -= OnDataChanged;
            if (confirmButton != null) confirmButton.onClick.RemoveListener(OnTitleConfirmed);
            if (titleController != null) titleController.StartRequested -= OnTitleStarted;
        }

        private IEnumerator BindWhenReady()
        {
            while (DragonBreederPlayerDataService.Instance == null) yield return null;
            service = DragonBreederPlayerDataService.Instance;
            service.DataChanged += OnDataChanged;
            BindScene();
            OnDataChanged();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            changingScene = false;
            BindScene();
            OnDataChanged();
            StartCoroutine(RefreshLobbyAfterStart());
        }

        private void BindScene()
        {
            if (confirmButton != null) confirmButton.onClick.RemoveListener(OnTitleConfirmed);
            if (titleController != null) titleController.StartRequested -= OnTitleStarted;
            titleController = FindFirstObjectByType<TitleSceneController>();
            confirmButton = null;
            if (titleController == null) return;
            titleController.StartRequested += OnTitleStarted;
            foreach (Button button in titleController.GetComponentsInChildren<Button>(true))
            {
                if (button.name != "Btn_Confirm") continue;
                confirmButton = button;
                confirmButton.onClick.AddListener(OnTitleConfirmed);
                break;
            }
        }

        private void OnTitleStarted()
        {
            startRequested = true;
            if (service == null || !service.IsReady)
            {
                DragonBreederStartupGate.Show();
                return;
            }
            if (service.Data.HasProfileDocument)
            {
                EnterExistingProfile();
                return;
            }
            startRequested = false;
            DragonBreederStartupGate.Hide();
            titleController.ShowCharacterSelection();
        }

        private void EnterExistingProfile()
        {
            // Never mistake an existing, unreadable profile for a new account.
            if (changingScene || service == null || !service.IsReady) return;
            DragonBreederStartupGate.Show();
            if (!service.Data.HasProfile) return;
            changingScene = true;
            startRequested = false;
            SceneManager.LoadSceneAsync("Lobby_Scene", LoadSceneMode.Single);
        }

        private void OnTitleConfirmed()
        {
            if (creatingProfile || service == null || !service.IsReady) return;
            if (service.Data.HasProfileDocument)
            {
                EnterExistingProfile();
                return;
            }
            string nickname = titleController.Nickname;
            if (string.IsNullOrEmpty(nickname) || !string.Equals(nickname,
                    FindNicknameInputText(), System.StringComparison.Ordinal)) return;
            creatingProfile = true;
            confirmButton.interactable = false;
            service.CreateProfile(titleController.SelectedIndex, nickname, result =>
            {
                creatingProfile = false;
                if (confirmButton != null) confirmButton.interactable = true;
                if (!result.ok)
                    Debug.LogWarning($"Profile creation failed: {result.code} {result.message}", this);
            });
        }

        private string FindNicknameInputText()
        {
            if (titleController == null) return null;
            TMP_InputField input = titleController.GetComponentInChildren<TMP_InputField>(true);
            return input != null ? input.text : null;
        }

        private void OnDataChanged()
        {
            if (service == null || !service.IsReady) return;
            string sceneName = SceneManager.GetActiveScene().name;
            // Title may also be visible in an additive Editor scene setup.
            if (sceneName == "Title_Scene" || (titleController != null && titleController.gameObject.activeInHierarchy))
            {
                if (service.Data.HasProfileDocument)
                    EnterExistingProfile();
                else
                {
                    DragonBreederStartupGate.Hide();
                    if (startRequested && titleController != null) OnTitleStarted();
                }
                return;
            }
            if (sceneName == "Lobby_Scene")
            {
                if (service.Data.HasProfile) StartCoroutine(RefreshLobbyAfterStart());
                else DragonBreederStartupGate.Hide();
            }
        }

        private IEnumerator RefreshLobbyAfterStart()
        {
            yield return null;
            if (service == null || !service.IsReady || !service.Data.HasProfile ||
                SceneManager.GetActiveScene().name != "Lobby_Scene") yield break;

            DragonBreederPlayerData data = service.Data;
            SetText("Txt_Nickname", data.DisplayName);
            var currency = FindFirstObjectByType<DragonBreeder.Lobby.CurrencyFeedbackPresenter>();
            if (currency != null) currency.Synchronize();
            else { SetText("Txt_Gold", data.Gold.ToString("N0")); SetText("Txt_Ruby", data.Ruby.ToString("N0")); }

            LobbyAnimationPreview preview = FindFirstObjectByType<LobbyAnimationPreview>();
            DragonBreederProfile profile = data.Profile;
            if (preview == null || profile == null)
            {
                DragonBreederStartupGate.Hide();
                yield break;
            }
            int classIndex = System.Array.IndexOf(ClassIds, profile.activeClassId);
            if (classIndex >= 0) preview.SetClass(classIndex);

            DragonBreederLoadoutEntry loadout = data.ActiveLoadout();
            for (int slot = 0; slot < DragonImageNames.Length; slot++)
            {
                GameObject image = FindByName(DragonImageNames[slot]);
                string instanceId = loadout?.dragonIds != null && slot < loadout.dragonIds.Length ?
                    loadout.dragonIds[slot] : null;
                DragonBreederDragon dragon = data.FindDragon(instanceId);
                if (image != null)
                {
                    // Keep the Animator active: the existing preview updates all three
                    // dragon slots even when a loadout slot is empty.
                    CanvasGroup visibility = image.GetComponent<CanvasGroup>();
                    if (visibility == null) visibility = image.AddComponent<CanvasGroup>();
                    visibility.alpha = dragon != null ? 1f : 0f;
                    visibility.blocksRaycasts = dragon != null;
                    visibility.interactable = dragon != null;
                    if (!image.activeSelf) image.SetActive(true);
                }
                if (dragon == null) continue;
                int speciesIndex = System.Array.IndexOf(DragonIds, dragon.speciesId);
                if (speciesIndex < 0) continue;
                preview.SelectDragonSlot(slot);
                preview.SetDragon(speciesIndex);
                if (!long.TryParse(dragon.level, out long level)) level = 1;
                preview.SetStage(level <= 30 ? 0 : level <= 70 ? 1 : 2);
            }
            // Allow the Animator to render the new sprite before uncovering Lobby.
            yield return null;
            DragonBreederStartupGate.Hide();
        }

        private static void SetText(string name, string value)
        {
            GameObject gameObject = FindByName(name);
            TMP_Text text = gameObject != null ? gameObject.GetComponent<TMP_Text>() : null;
            if (text != null) text.text = value ?? string.Empty;
        }

        private static GameObject FindByName(string name)
        {
            foreach (Transform transform in FindObjectsByType<Transform>(FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (transform.name == name && transform.gameObject.scene == SceneManager.GetActiveScene())
                    return transform.gameObject;
            }
            return null;
        }
    }
}
