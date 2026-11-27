using Spy.Networking;
using Unity.Netcode;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>Prototype in-game HUD: room code, player count, leave button.</summary>
    public class GameHud : MonoBehaviour
    {
        void OnGUI()
        {
            var sm = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            if (sm == null || nm == null) return;

            DebugGui.Scale();
            GUILayout.BeginArea(new Rect(10, 10, 260, 140), GUI.skin.box);

            var session = sm.ActiveSession;
            if (session != null)
            {
                GUILayout.Label($"Room code: <b><size=20>{session.Code}</size></b>", DebugGui.Rich);
                GUILayout.Label($"Players: {session.PlayerCount}/{session.MaxPlayers}" + (nm.IsHost ? "  (host)" : ""));
            }

            if (GUILayout.Button("Leave", GUILayout.Height(30)))
                _ = sm.LeaveAsync();

            GUILayout.EndArea();

            GUI.Label(new Rect(10, DebugGui.Height - 30, 400, 24), "Move: WASD / arrows / gamepad stick");
        }
    }
}
