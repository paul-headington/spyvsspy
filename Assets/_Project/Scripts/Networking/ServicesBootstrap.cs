using System;
using System.Threading.Tasks;
using Spy.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spy.Networking
{
    /// <summary>
    /// First thing that runs: initialises Unity Gaming Services, signs in anonymously,
    /// then loads the main menu. Lives in the Bootstrap scene and persists.
    /// </summary>
    public class ServicesBootstrap : MonoBehaviour
    {
        public static bool IsReady { get; private set; }

        string _error;

        void Awake() => DontDestroyOnLoad(gameObject);

        async void Start()
        {
            try
            {
                await InitializeAsync();
                IsReady = true;
                SceneManager.LoadScene(GameInfo.Scenes.MainMenu);
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }
        }

        static async Task InitializeAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Initialized) return;

            var options = new InitializationOptions();
#if UNITY_EDITOR
            // Each editor / Multiplayer Play Mode instance needs its own anonymous player,
            // otherwise they all sign in as the same player and can't join each other.
            options.SetProfile("ed" + Guid.NewGuid().ToString("N").Substring(0, 12));
#endif
            await UnityServices.InitializeAsync(options);

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            Debug.Log($"[Services] Signed in as {AuthenticationService.Instance.PlayerId}");
        }

        void OnGUI()
        {
            if (IsReady) return;
            var rect = new Rect(20, 20, Screen.width - 40, 60);
            GUI.Label(rect, _error == null
                ? "Connecting to services..."
                : $"Could not connect to Unity services:\n{_error}");
        }
    }
}
