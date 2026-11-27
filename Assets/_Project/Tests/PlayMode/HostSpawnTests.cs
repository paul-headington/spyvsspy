using System.Collections;
using NUnit.Framework;
using Spy.Core;
using Spy.Map;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>
    /// Starts a local host (direct transport, no Relay) from the real Bootstrap scene,
    /// loads the Game scene and checks the host's player spawns correctly.
    /// </summary>
    public class HostSpawnTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Load Bootstrap but stop ServicesBootstrap before Start() so it doesn't sign in or switch scenes.
            void Strip(Scene s, LoadSceneMode _)
            {
                foreach (var sb in Object.FindObjectsByType<ServicesBootstrap>(FindObjectsSortMode.None))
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

        [UnityTest]
        public IEnumerator HostSpawnsPlayerWithNameColourAndCollision()
        {
            var nm = NetworkManager.Singleton;
            Assert.That(nm.StartHost(), Is.True, "Host failed to start");

            nm.SceneManager.LoadScene(GameInfo.Scenes.Game, LoadSceneMode.Single);

            float timeout = Time.realtimeSinceStartup + 10f;
            yield return new WaitUntil(() =>
                Time.realtimeSinceStartup > timeout ||
                (nm.LocalClient.PlayerObject != null &&
                 nm.LocalClient.PlayerObject.GetComponent<PlayerIdentity>().DisplayName.Value.Length > 0));

            var player = nm.LocalClient.PlayerObject;
            Assert.That(player, Is.Not.Null, "Host player was not spawned");
            Assert.That(player.IsOwner, Is.True);
            Assert.That(GreyboxMap.Instance, Is.Not.Null, "Map not built");

            var id = player.GetComponent<PlayerIdentity>();
            Assert.That(id.DisplayName.Value.ToString(), Is.Not.Empty);
            Assert.That(id.ColorIndex.Value, Is.EqualTo(0), "First player should get the first colour");
            Assert.That(PlayerIdentity.All.Count, Is.EqualTo(1));

            // Walls stop players: push hard toward the map edge and make sure we stay inside.
            player.GetComponent<PlayerController>().enabled = false; // stop input overriding velocity
            var rb = player.GetComponent<Rigidbody2D>();
            float startX = player.transform.position.x;
            for (int i = 0; i < 200; i++)
            {
                rb.linearVelocity = Vector2.left * 20f;
                yield return new WaitForFixedUpdate();
            }
            float x = player.transform.position.x;
            Assert.That(x, Is.LessThan(startX - 5f), "Player didn't move (blocked at spawn?)");
            Assert.That(x, Is.GreaterThan(-20f), "Player escaped the map");
        }
    }
}
