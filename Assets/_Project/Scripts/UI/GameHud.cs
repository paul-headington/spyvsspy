using System.Linq;
using Spy.Core;
using Spy.Map;
using Spy.MiniGames;
using Spy.Missions;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.UI
{
    /// <summary>
    /// Prototype in-game HUD (IMGUI until the UI pass): room info (an icon once the match starts), match phase and timer,
    /// your next step (the full mission is in the briefcase on the map page), a marker over your next step's place, the Use prompt, progress bar, messages, world events
    /// (the VIP, the blackout's darkness), briefing and results, your inventory, and the city map (M).
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        static GUIStyle _centre, _big;
        static GUIStyle Centre => _centre ??= new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.MiddleCenter };
        static GUIStyle Big => _big ??= new GUIStyle(Centre) { fontSize = 26 };
        static GUIStyle _icon;
        static GUIStyle IconStyle => _icon ??= new GUIStyle(GUI.skin.button) { richText = true };
        static Texture2D _darkness;

        InputAction _map, _close, _room;
        /// <summary>Whether the room menu is open while a match is on (in the lobby it's always open).</summary>
        public static bool RoomMenuOpen { get; set; }

        void OnEnable()
        {
            _map = new InputAction("Map", InputActionType.Button);
            _map.AddBinding("<Keyboard>/m");
            _map.AddBinding("<Gamepad>/select");
            _map.Enable();
            _close = new InputAction("Close", InputActionType.Button, "<Keyboard>/escape");
            _close.AddBinding("<Gamepad>/buttonEast");
            _close.Enable();
            _room = new InputAction("Room", InputActionType.Button, "<Keyboard>/tab");
            _room.AddBinding("<Gamepad>/start");
            _room.Enable();
        }

        void OnDisable()
        {
            _map?.Dispose();
            _close?.Dispose();
            _room?.Dispose();
            RoomMenuOpen = false;
            CityMap.IsOpen = false;
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            bool inGame = nm != null && nm.IsListening && PlayerTravel.Local != null;
            if (!inGame) { CityMap.IsOpen = false; MiniGameRunner.Reset(); return; }
            MiniGameRunner.Tick(PlayerMission.Local, Time.deltaTime);
            if (!Application.isFocused) return;
            if (_map.WasPressedThisFrame()) CityMap.Toggle();
            else if (CityMap.IsOpen && _close.WasPressedThisFrame()) CityMap.IsOpen = false;
            else if (MiniGameRunner.Active && _close.WasPressedThisFrame()) PlayerMission.Local?.RequestCancel();
            else if (RoomMenuOpen && _close.WasPressedThisFrame()) RoomMenuOpen = false;
            if (_room.WasPressedThisFrame()) RoomMenuOpen = !RoomMenuOpen;
            // Back in the lobby the menu is open anyway; start the next match with it tucked away.
            var local = PlayerMission.Local;
            if (local == null || local.Phase == MatchPhase.Lobby) RoomMenuOpen = false;
        }

        void OnGUI()
        {
            var sm = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return;

            DebugGui.Scale();
            var mission = PlayerMission.Local;
            var match = MatchManager.Instance;

            if (WorldState.HasLocal(WorldFlags.Blackout)) DrawDarkness();
            DrawRoomBox(sm, nm, mission, match);
            if (mission != null)
            {
                DrawStepMarker(mission);
                DrawNextStep(mission);
                DrawPhaseBanner(mission);
                if (MiniGameRunner.Active) MiniGameRunner.Draw(mission);
                else DrawBusyBar(mission, nm);
                InventoryBar.Draw(mission);
                if (!string.IsNullOrEmpty(mission.Message))
                    GUI.Label(new Rect(DebugGui.Width / 2 - 260, DebugGui.Height - 165, 520, 44), $"<b>{mission.Message}</b>", Centre);
                if (mission.HasMission && !CityMap.IsOpen &&
                    (mission.Phase == MatchPhase.Briefing || (mission.Phase == MatchPhase.Hunt && mission.NewOrdersReason != null)))
                    DrawBriefing(mission, match);
                if (mission.Phase == MatchPhase.Results) DrawResults(mission);
            }
            DrawPrompt();

            GUI.Label(new Rect(10, DebugGui.Height - 30, 900, 24), "Move: WASD / arrows / stick    Run: Shift (stands out)    Use: E (doors, search, mission steps)    Gadget: G    Map & mission: M    Room: Tab");
            if (CityMap.IsOpen) CityMap.Draw(mission);
        }

        /// <summary>Once a match starts the room menu shrinks to an icon in the top-left (Tab or a click opens it).</summary>
        public static bool RoomMenuMinimised(PlayerMission m) => m != null && m.Phase != MatchPhase.Lobby && !RoomMenuOpen;

        static void DrawRoomBox(SessionManager sm, NetworkManager nm, PlayerMission mission, MatchManager match)
        {
            if (RoomMenuMinimised(mission))
            {
                if (GUI.Button(new Rect(10, 10, 46, 40), new GUIContent("<size=20>☰</size>", "Room menu (Tab)"), IconStyle))
                    RoomMenuOpen = true;
                GUI.Label(new Rect(10, 50, 46, 16), "<size=10>Tab</size>", Centre);
                return;
            }
            GUILayout.BeginArea(new Rect(10, 10, 260, 200), GUI.skin.box);
            var session = sm != null ? sm.ActiveSession : null;
            if (session != null)
            {
                GUILayout.Label($"Room code: <b><size=20>{session.Code}</size></b>", DebugGui.Rich);
                GUILayout.Label($"Players: {session.PlayerCount}/{session.MaxPlayers}" + (nm.IsHost ? "  (host)" : ""));
            }

            var travel = PlayerTravel.Local;
            if (travel != null && travel.TryGetComponent(out AreaMember area))
                GUILayout.Label($"Location: <b>{Area.NameOf(area.CurrentArea)}</b>", DebugGui.Rich);

            if (nm.IsHost && match != null && mission != null && mission.Phase == MatchPhase.Lobby &&
                GUILayout.Button("Start match", GUILayout.Height(30)))
                match.ServerStartMatch(out _);

            if (sm != null && GUILayout.Button("Leave", GUILayout.Height(30)))
                _ = sm.LeaveAsync();
            GUILayout.EndArea();

            // During a match it can be tucked away again (or press Tab / Esc).
            if (mission != null && mission.Phase != MatchPhase.Lobby && GUI.Button(new Rect(244, 12, 22, 20), "–"))
                RoomMenuOpen = false;
        }

        static void DrawPhaseBanner(PlayerMission m)
        {
            string text = m.Phase switch
            {
                MatchPhase.Lobby => "Waiting for the host to start the match",
                MatchPhase.Briefing => $"Briefing… the hunt starts in {Remaining(m.PhaseEndsAt)}",
                MatchPhase.Hunt => $"Hunt  {Remaining(m.PhaseEndsAt)}",
                _ => "Match over",
            };
            GUI.Label(new Rect(DebugGui.Width / 2 - 200, 10, 400, 30), $"<b><size=18>{text}</size></b>", Centre);

            if (m.Phase != MatchPhase.Hunt) return;
            // Public news everyone can see.
            string news = WorldState.HasLocal(WorldFlags.VipPresent)
                ? $"The VIP is in the plaza ({Remaining(WorldState.NextVipChange)} left)"
                : WorldState.NextVipChange > 0 ? $"The VIP visits the plaza in {Remaining(WorldState.NextVipChange)}" : "";
            if (news.Length > 0) GUI.Label(new Rect(DebugGui.Width / 2 - 220, 36, 440, 24), news, Centre);

            string blackout = BlackoutCountdown(m);
            if (blackout != null) GUI.Label(new Rect(DebugGui.Width / 2 - 260, 58, 520, 46), blackout, Centre);
        }

        /// <summary>
        /// While the lights are out: how long until they come back. Turns red in the last 10 seconds, and nags the spy
        /// whose next step needs the dark.
        /// </summary>
        public static string BlackoutCountdown(PlayerMission m)
        {
            if (!WorldState.HasLocal(WorldFlags.Blackout)) return null;
            var nm = NetworkManager.Singleton;
            double left = WorldState.BlackoutEndsAt > 0 && nm != null ? WorldState.BlackoutEndsAt - nm.ServerTime.Time : -1;
            string when = left >= 0 ? $"lights back in {Remaining(WorldState.BlackoutEndsAt)}" : "the lights are out";
            bool needsDark = m != null && PlayerInteract.CurrentStep(m)?.requires == WorldFlags.Blackout;
            bool hurry = left >= 0 && left <= 10;
            // Pulse in the last seconds.
            bool bright = !hurry || Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.5f;
            string colour = hurry ? (bright ? "#ff5a4f" : "#a8302a") : "#ffe28a";
            string text = $"<b><size=18><color={colour}>BLACKOUT: {when}</color></size></b>";
            if (needsDark) text += $"\n<size=13><color={colour}>Get away before they do!</color></size>";
            return text;
        }

        /// <summary>
        /// Your full mission lives in the briefcase on the map page (M); on the HUD there's just a reminder of the next
        /// step in the top-right.
        /// </summary>
        static void DrawNextStep(PlayerMission m)
        {
            if (!m.HasMission || m.Phase != MatchPhase.Hunt || CityMap.IsOpen) return;
            var step = PlayerInteract.CurrentStep(m);
            string text = step == null ? "Mission complete" : $"Next: <b>{step.verb}</b>";
            var r = new Rect(DebugGui.Width - 330, 10, 320, 44);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(r.x + 8, r.y + 2, r.width - 16, 22), text, DebugGui.Rich);
            GUI.Label(new Rect(r.x + 8, r.y + 22, r.width - 16, 20), "<size=11><i>M: map and mission briefcase</i></size>", DebugGui.Rich);
        }

        /// <summary>A label over your next step's place when it's in your area and on screen.</summary>
        static void DrawStepMarker(PlayerMission m)
        {
            var interact = PlayerInteract.Local;
            var cam = Camera.main;
            if (interact == null || cam == null || !interact.StepPosition.HasValue || m.Phase != MatchPhase.Hunt) return;
            if (!m.TryGetComponent(out AreaMember area) || area.CurrentArea != interact.StepArea) return;
            var step = PlayerInteract.CurrentStep(m);
            if (step == null) return;

            var screen = cam.WorldToScreenPoint((Vector3)interact.StepPosition.Value + Vector3.up * 0.9f);
            if (screen.z < 0) return;
            float s = DebugGui.ScaleFactor;
            var r = new Rect(screen.x / s - 90, (Screen.height - screen.y) / s - 24, 180, 24);
            GUI.Label(r, $"<b><color=#ff8a80>▼ {step.verb}</color></b>", Centre);
        }

        static void DrawBusyBar(PlayerMission m, NetworkManager nm)
        {
            if (!m.IsBusy) return;
            double span = m.BusyEndsAt - m.BusyStartedAt;
            float t = span > 0 ? Mathf.Clamp01((float)((nm.ServerTime.Time - m.BusyStartedAt) / span)) : 1f;
            var rect = new Rect(DebugGui.Width / 2 - 120, DebugGui.Height - 115, 240, 22);
            GUI.Box(rect, GUIContent.none);
            var old = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * t, rect.height - 4), Texture2D.whiteTexture);
            GUI.color = old;
            string what = !string.IsNullOrEmpty(m.BusyLabel) ? m.BusyLabel + "…" :
                          m.Busy == Activity.Searching ? "Searching…" : (PlayerInteract.CurrentStep(m)?.verb ?? "Working") + "…";
            GUI.Label(rect, what, Centre);
        }

        static void DrawPrompt()
        {
            var interact = PlayerInteract.Local;
            if (interact == null || interact.Prompt == null) return;
            var rect = new Rect(DebugGui.Width / 2 - 150, DebugGui.Height - 110, 300, 40);
            if (GUI.Button(rect, $"[E] {interact.Prompt}")) interact.Use();
        }

        /// <summary>The blackout: everything dark except a small pool of light around you.</summary>
        static void DrawDarkness()
        {
            var cam = Camera.main;
            var player = PlayerTravel.Local;
            if (cam == null || player == null) return;
            _darkness ??= MakeDarkness();

            float s = DebugGui.ScaleFactor;
            var centre = cam.WorldToScreenPoint(player.transform.position);
            float radius = Mathf.Abs(cam.WorldToScreenPoint(player.transform.position + Vector3.right * 4f).x - centre.x) / s;
            var c = new Vector2(centre.x / s, (Screen.height - centre.y) / s);
            var hole = new Rect(c.x - radius, c.y - radius, radius * 2, radius * 2);
            float W = DebugGui.Width, H = DebugGui.Height;

            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.92f);
            GUI.DrawTexture(new Rect(0, 0, W, Mathf.Max(0, hole.yMin)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, hole.yMax, W, Mathf.Max(0, H - hole.yMax)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, hole.yMin, Mathf.Max(0, hole.xMin), hole.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(hole.xMax, hole.yMin, Mathf.Max(0, W - hole.xMax), hole.height), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.DrawTexture(hole, _darkness);
        }

        static Texture2D MakeDarkness()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                byte a = (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d)) * 0.92f * 255);
                px[y * size + x] = new Color32(0, 0, 0, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static void DrawBriefing(PlayerMission m, MatchManager match)
        {
            var def = match != null && match.Catalog != null ? match.Catalog.Mission(m.MissionId) : null;
            var rect = new Rect(DebugGui.Width / 2 - 270, DebugGui.Height / 2 - 120, 540, 220);
            GUI.Box(rect, GUIContent.none);
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            string why = m.Phase == MatchPhase.Hunt ? m.NewOrdersReason : null;
            if (why != null)
            {
                GUILayout.Label($"<color=#ff8a80><b>Mission failed.</b> {why}</color>", DebugGui.Rich);
                GUILayout.Label($"<b><size=22>New orders: {def?.title ?? "a new mission"}</size></b>", DebugGui.Rich);
            }
            else
                GUILayout.Label($"<b><size=22>{def?.title ?? "Your mission"}</size></b>", DebugGui.Rich);
            GUILayout.Label(def?.briefing ?? "", DebugGui.Rich);
            GUILayout.Label(why != null
                ? "Start from the first step. You keep anything you carry that the new mission uses; it's all in your briefcase (M)."
                : "Find the four items on your list, then carry out the steps in order. " +
                  "Other spies want some of the same things, and anyone nearby can see you at work. Tell no one.", DebugGui.Rich);
            GUILayout.EndArea();
        }

        static void DrawResults(PlayerMission m)
        {
            var rect = new Rect(DebugGui.Width / 2 - 260, DebugGui.Height / 2 - 80, 520, 160);
            GUI.Box(rect, GUIContent.none);
            string title = m.YouWon ? "Mission accomplished!" : m.WinnerName == "Nobody" ? "Nobody wins" : $"{m.WinnerName} wins";
            GUI.Label(new Rect(rect.x, rect.y + 20, rect.width, 40), $"<b>{title}</b>", Big);
            GUI.Label(new Rect(rect.x + 20, rect.y + 70, rect.width - 40, 40), m.ResultReason ?? "", Centre);
            GUI.Label(new Rect(rect.x, rect.y + 115, rect.width, 30), $"Back to the lobby in {Remaining(m.PhaseEndsAt)}", Centre);
        }

        static string Remaining(double endsAt)
        {
            var nm = NetworkManager.Singleton;
            if (endsAt <= 0 || nm == null) return "";
            int s = Mathf.Max(0, Mathf.CeilToInt((float)(endsAt - nm.ServerTime.Time)));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
