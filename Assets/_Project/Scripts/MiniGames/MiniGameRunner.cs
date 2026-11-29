using Spy.Missions;
using Spy.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.MiniGames
{
    /// <summary>
    /// The local player's mini-game. When the host starts one of your actions as a game (see
    /// <see cref="PlayerMission.BusyGame"/>), this builds it from the host's seed, feeds it keyboard or gamepad input
    /// every frame, draws it in a panel and tells the host once you've finished. Walking is off while it's open (the
    /// arrows play the game); Esc gives up. Ticked and drawn by <see cref="GameHud"/>.
    /// </summary>
    public static class MiniGameRunner
    {
        public static MiniGame Current { get; private set; }
        /// <summary>A game is open (movement keys belong to it).</summary>
        public static bool Active => Current != null;
        /// <summary>Tests: a perfect player plays every game.</summary>
        public static bool Autoplay { get; set; }

        static double _startedAt;
        static bool _reported;

        public static void Tick(PlayerMission m, float dt)
        {
            bool playing = m != null && m.IsBusy && m.BusyGame != MiniGameKind.None && m.BusyGame != MiniGameKind.Auto;
            if (!playing) { Current = null; return; }
            if (Current == null || _startedAt != m.BusyStartedAt)
            {
                Current = MiniGame.Create(m.BusyGame, m.BusySeed, m.BusySize);
                _startedAt = m.BusyStartedAt;
                _reported = false;
                if (Current == null) return;
            }
            if (!Current.Done && !CityMap.IsOpen)
                Current.Tick(dt, Autoplay ? Current.AutoInput() : ReadInput());
            if (Current.Done && !_reported)
            {
                _reported = true;
                m.RequestFinishGame();
            }
        }

        public static void Reset()
        {
            Current = null;
            _reported = false;
        }

        static MiniGameInput ReadInput()
        {
            var input = new MiniGameInput();
            if (!Application.isFocused) return input;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            Vector2 held = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) input.Pressed = Vector2Int.up;
                else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) input.Pressed = Vector2Int.down;
                else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) input.Pressed = Vector2Int.left;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) input.Pressed = Vector2Int.right;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) held.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) held.y -= 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) held.x -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) held.x += 1;
                input.Use = kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                if (input.Pressed == Vector2Int.zero)
                {
                    if (pad.dpad.up.wasPressedThisFrame) input.Pressed = Vector2Int.up;
                    else if (pad.dpad.down.wasPressedThisFrame) input.Pressed = Vector2Int.down;
                    else if (pad.dpad.left.wasPressedThisFrame) input.Pressed = Vector2Int.left;
                    else if (pad.dpad.right.wasPressedThisFrame) input.Pressed = Vector2Int.right;
                }
                held += pad.leftStick.ReadValue() + pad.dpad.ReadValue();
                input.Use |= pad.buttonSouth.wasPressedThisFrame;
            }
            input.Held = Vector2.ClampMagnitude(held, 1f);
            return input;
        }

        // ---------- Drawing ----------

        static GUIStyle _title;
        static GUIStyle TitleStyle => _title ??= new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.MiddleCenter, wordWrap = false };

        /// <summary>The game panel, low in the middle of the screen so you can still see who's watching.</summary>
        public static void Draw(PlayerMission m)
        {
            if (Current == null || m == null) return;
            var panel = new Rect(DebugGui.Width / 2 - 230, DebugGui.Height - 400, 460, 280);
            var old = GUI.color;
            GUI.color = new Color(0.1f, 0.11f, 0.14f, 0.92f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = old;

            string heading = !string.IsNullOrEmpty(m.BusyLabel) ? m.BusyLabel : Current.Title;
            GUI.Label(new Rect(panel.x, panel.y + 6, panel.width, 26), $"<b><size=18>{heading}</size></b>", TitleStyle);
            GUI.Label(new Rect(panel.x, panel.y + 30, panel.width, 20), $"<size=12><color=#cfd6de>{Current.Instructions}</color></size>", TitleStyle);

            var area = new Rect(panel.x + 10, panel.y + 54, panel.width - 20, 180);
            Current.Draw(area);

            // Progress along the bottom.
            var bar = new Rect(panel.x + 20, panel.yMax - 38, panel.width - 40, 10);
            GUI.color = new Color(0.05f, 0.05f, 0.06f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Current.Progress, bar.height), Texture2D.whiteTexture);
            GUI.color = old;

            string foot = Current.Done ? "<color=#7fe08a><b>Done!</b></color>"
                        : Current.Flash != null ? $"<color=#ff8a80><b>{Current.Flash}</b></color>"
                        : "<color=#8a9098>Esc: give up</color>";
            GUI.Label(new Rect(panel.x, panel.yMax - 26, panel.width, 22), $"<size=13>{foot}</size>", TitleStyle);
        }
    }
}
