using System;
using System.Threading.Tasks;
using Spy.Core;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spy.Networking
{
    /// <summary>
    /// Creates, joins and leaves game sessions (Lobby + Relay via Multiplayer Services).
    /// Starting a session also starts Netcode as host or client.
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        public static SessionManager Instance { get; private set; }

        public ISession ActiveSession { get; private set; }
        public bool IsBusy { get; private set; }

        /// <summary>Last error or disconnect reason, shown on the main menu.</summary>
        public string LastMessage { get; set; }

        bool _leaving;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnEnable()
        {
            if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.OnClientStopped += OnClientStopped;
        }

        void Start()
        {
            // NetworkManager may not have been ready in OnEnable.
            NetworkManager.Singleton.OnClientStopped -= OnClientStopped;
            NetworkManager.Singleton.OnClientStopped += OnClientStopped;
        }

        void OnDisable()
        {
            if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.OnClientStopped -= OnClientStopped;
        }

        public async Task HostAsync()
        {
            await RunAsync(async () =>
            {
                var options = new SessionOptions
                {
                    MaxPlayers = GameInfo.MaxPlayers,
                    IsPrivate = true, // join by code only (public quick-join comes in M8)
                }.WithRelayNetwork();

                SetSession(await MultiplayerService.Instance.CreateSessionAsync(options));
                Debug.Log($"[Session] Hosting {ActiveSession.Code}");

                NetworkManager.Singleton.SceneManager.LoadScene(GameInfo.Scenes.Game, LoadSceneMode.Single);
            });
        }

        public async Task JoinAsync(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) { LastMessage = "Enter a room code."; return; }

            await RunAsync(async () =>
            {
                SetSession(await MultiplayerService.Instance.JoinSessionByCodeAsync(code));
                Debug.Log($"[Session] Joined {ActiveSession.Code}");
                // The host's scene (Game) is synchronised to us automatically by Netcode.
            });
        }

        public async Task LeaveAsync(string reason = null)
        {
            if (_leaving) return;
            _leaving = true;
            try
            {
                var session = ActiveSession;
                SetSession(null);

                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                    NetworkManager.Singleton.Shutdown();

                if (session != null)
                {
                    try { await session.LeaveAsync(); }
                    catch (Exception e) { Debug.LogWarning($"[Session] Leave failed: {e.Message}"); }
                }
            }
            finally
            {
                _leaving = false;
                if (reason != null) LastMessage = reason;
                if (SceneManager.GetActiveScene().name != GameInfo.Scenes.MainMenu)
                    SceneManager.LoadScene(GameInfo.Scenes.MainMenu);
            }
        }

        async Task RunAsync(Func<Task> action)
        {
            if (IsBusy || ActiveSession != null) return;
            IsBusy = true;
            LastMessage = null;
            try
            {
                await action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LastMessage = Friendly(e);
                await LeaveAsync();
            }
            finally
            {
                IsBusy = false;
            }
        }

        void SetSession(ISession session)
        {
            if (ActiveSession != null)
            {
                ActiveSession.RemovedFromSession -= OnRemovedFromSession;
                ActiveSession.Deleted -= OnRemovedFromSession;
            }
            ActiveSession = session;
            if (ActiveSession != null)
            {
                ActiveSession.RemovedFromSession += OnRemovedFromSession;
                ActiveSession.Deleted += OnRemovedFromSession;
            }
        }

        void OnRemovedFromSession() => _ = LeaveAsync("You left the room, or the host closed it.");

        void OnClientStopped(bool wasHost)
        {
            if (_leaving || ActiveSession == null) return;
            var reason = NetworkManager.Singleton.DisconnectReason;
            _ = LeaveAsync(string.IsNullOrEmpty(reason) ? "Disconnected from the host." : reason);
        }

        static string Friendly(Exception e)
        {
            var msg = e is SessionException se ? $"{se.Error}: {se.Message}" : e.Message;
            if (msg.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return "No room with that code.";
            if (msg.Contains("full", StringComparison.OrdinalIgnoreCase))
                return "That room is full.";
            return msg;
        }
    }
}
