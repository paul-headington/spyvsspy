using System;
using System.Collections;
using NUnit.Framework;
using Spy.Core;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Spy.Tests
{
    /// <summary>
    /// Loads the real Bootstrap scene (without signing in to services), starts a local host
    /// (direct transport, no Relay) and loads the Game scene.
    /// </summary>
    public abstract class HostTestBase
    {
        protected NetworkManager Net => NetworkManager.Singleton;
        protected NetworkObject HostPlayer => Net.LocalClient.PlayerObject;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Stop ServicesBootstrap before Start() so it doesn't sign in or switch scenes.
            void Strip(Scene s, LoadSceneMode _)
            {
                foreach (var sb in Object.FindObjectsByType<ServicesBootstrap>())
                    Object.DestroyImmediate(sb);
            }
            SceneManager.sceneLoaded += Strip;
            SceneManager.LoadScene(GameInfo.Scenes.Bootstrap);
            yield return null;
            SceneManager.sceneLoaded -= Strip;
            Assert.That(NetworkManager.Singleton, Is.Not.Null, "Bootstrap scene has no NetworkManager");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.Shutdown();
                yield return new WaitUntil(() => !NetworkManager.Singleton.ShutdownInProgress);
                Object.Destroy(NetworkManager.Singleton.gameObject);
            }
            if (SessionManager.Instance != null) Object.Destroy(SessionManager.Instance.gameObject);
            yield return null;
        }

        /// <summary>Starts the host and waits until the Game scene and the host's player are ready.</summary>
        protected IEnumerator StartHostInGame()
        {
            Assert.That(Net.StartHost(), Is.True, "Host failed to start");
            Net.SceneManager.LoadScene(GameInfo.Scenes.Game, LoadSceneMode.Single);
            yield return WaitFor(() => HostPlayer != null, "host player to spawn");
            HostPlayer.GetComponent<PlayerController>().enabled = false; // tests drive movement directly
        }

        /// <summary>Places the host's player at a position (bypassing input).</summary>
        protected IEnumerator MoveHostTo(Vector2 pos)
        {
            var rb = HostPlayer.GetComponent<Rigidbody2D>();
            rb.linearVelocity = Vector2.zero;
            rb.position = pos;
            HostPlayer.transform.position = pos;
            yield return new WaitForFixedUpdate();
        }

        protected static IEnumerator WaitFor(Func<bool> condition, string what, float timeout = 10f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }
    }
}
