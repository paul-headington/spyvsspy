using Spy.Map;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Networking
{
    /// <summary>
    /// Host-only: spawns a player object for each client once that client has the Game scene loaded.
    /// Player objects are removed automatically by Netcode when a client disconnects.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] NetworkObject playerPrefab;

        int _spawnCount;

        void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            nm.SceneManager.OnSceneEvent += OnSceneEvent;

            // Anyone already connected and synchronised (at minimum, the host).
            foreach (var clientId in nm.ConnectedClientsIds)
                SpawnFor(clientId);
        }

        void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.SceneManager != null)
                nm.SceneManager.OnSceneEvent -= OnSceneEvent;
        }

        void OnSceneEvent(SceneEvent e)
        {
            // Late joiner finished syncing, or a client finished loading the Game scene.
            if (e.SceneEventType == SceneEventType.SynchronizeComplete ||
                e.SceneEventType == SceneEventType.LoadComplete)
                SpawnFor(e.ClientId);
        }

        void SpawnFor(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (!nm.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject != null)
                return;

            var pos = GreyboxMap.Instance != null ? GreyboxMap.Instance.GetSpawnPoint(_spawnCount++) : Vector2.zero;
            var player = Instantiate(playerPrefab, pos, Quaternion.identity);
            player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
            Debug.Log($"[Spawner] Spawned player for client {clientId}");
        }
    }
}
