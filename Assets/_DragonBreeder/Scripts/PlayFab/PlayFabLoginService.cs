using System;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace DragonBreeder.Backend
{
    /// <summary>
    /// Starts a development login without changing the Title scene or its UI flow.
    /// The local Custom ID is stable until this app's PlayerPrefs are cleared.
    /// </summary>
    public sealed class PlayFabLoginService : MonoBehaviour
    {
        private const string TitleId = "1EBC10";
        private const string CustomIdKey = "DragonBreeder.PlayFab.CustomId";
#if UNITY_EDITOR
        private bool devLoginInFlight;
#endif

        public static PlayFabLoginService Instance { get; private set; }
        public static string PlayerId { get; private set; }
        public static bool IsLoggedIn => !string.IsNullOrEmpty(PlayerId);
#if UNITY_EDITOR
        public static bool IsUsingDevelopmentApi => Application.isPlaying && PlayFabSettings.staticSettings.TitleId == DragonBreederDevApi.Title;
#endif

        public event Action<string> LoginSucceeded;
        public event Action<PlayFabError> LoginFailed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInstance()
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return;
#endif
            if (Instance != null) return;
            var gameObject = new GameObject(nameof(PlayFabLoginService));
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<PlayFabLoginService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            Login();
        }

        public void Login()
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return;
#endif
            if (IsLoggedIn) return;

#if UNITY_EDITOR
            if (DragonBreederDevApi.Enabled)
            {
                if (devLoginInFlight) return;
                devLoginInFlight = true;
                PlayFabSettings.staticSettings.TitleId = DragonBreederDevApi.Title;
                StartCoroutine(DragonBreederDevApi.ReadSnapshot(snapshot =>
                {
                    devLoginInFlight = false;
                    if (snapshot?.ok == true && !string.IsNullOrEmpty(snapshot.playerId))
                    {
                        PlayerId = snapshot.playerId;
                        LoginSucceeded?.Invoke(PlayerId);
                    }
                    else
                        Debug.LogWarning("Development API login failed. Check the SSH tunnel and development token.", this);
                }));
                return;
            }
#endif
            PlayFabSettings.staticSettings.TitleId = TitleId;
            var request = new LoginWithCustomIDRequest
            {
                TitleId = TitleId,
                CustomId = GetOrCreateCustomId(),
                CreateAccount = true
            };

            PlayFabClientAPI.LoginWithCustomID(request, OnLoginSuccess, OnLoginError);
        }

        private static string GetOrCreateCustomId()
        {
            string customId = PlayerPrefs.GetString(CustomIdKey, string.Empty);
            if (!string.IsNullOrEmpty(customId)) return customId;

            customId = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(CustomIdKey, customId);
            PlayerPrefs.Save();
            return customId;
        }

        private void OnLoginSuccess(LoginResult result)
        {
            PlayerId = result.PlayFabId;
            Debug.Log($"PlayFab login succeeded. PlayerId: {PlayerId}", this);
            LoginSucceeded?.Invoke(PlayerId);
        }

        private void OnLoginError(PlayFabError error)
        {
            PlayerId = null;
            Debug.LogWarning($"PlayFab login failed: {error.GenerateErrorReport()}", this);
            LoginFailed?.Invoke(error);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                PlayerId = null;
            }
        }
    }
}
