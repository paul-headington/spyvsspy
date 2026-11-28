using Spy.Map;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>Prototype in-game HUD: room code, player count, current area, door prompt, leave button.</summary>
    public class GameHud : MonoBehaviour
    {
        void OnGUI()
        {
            var sm = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            if (sm == null || nm == null) return;

            DebugGui.Scale();
            GUILayout.BeginArea(new Rect(10, 10, 260, 160), GUI.skin.box);

            var session = sm.ActiveSession;
            if (session != null)
            {
                GUILayout.Label($"Room code: <b><size=20>{session.Code}</size></b>", DebugGui.Rich);
                GUILayout.Label($"Players: {session.PlayerCount}/{session.MaxPlayers}" + (nm.IsHost ? "  (host)" : ""));
            }

            var travel = PlayerTravel.Local;
            if (travel != null && travel.TryGetComponent(out AreaMember area))
                GUILayout.Label($"Location: <b>{Area.NameOf(area.CurrentArea)}</b>", DebugGui.Rich);

            if (GUILayout.Button("Leave", GUILayout.Height(30)))
                _ = sm.LeaveAsync();

            GUILayout.EndArea();

            DrawDoorPrompt(travel);

            GUI.Label(new Rect(10, DebugGui.Height - 30, 500, 24), "Move: WASD / arrows / stick    Use door: E");
        }

        static void DrawDoorPrompt(PlayerTravel travel)
        {
            var door = travel != null ? travel.NearDoor : null;
            if (door == null) return;

            var rect = new Rect(DebugGui.Width / 2 - 110, DebugGui.Height - 110, 220, 40);
            if (GUI.Button(rect, $"[E] {door.Prompt}")) travel.TryUseDoor();
        }
    }
}
