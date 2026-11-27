using Spy.Core;
using Spy.Networking;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>Prototype main menu (IMGUI). Replaced by UI Toolkit menus in the M5 art pass.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        string _name;
        string _code = "";

        void Start() => _name = LocalProfile.Name;

        void OnGUI()
        {
            var sm = SessionManager.Instance;
            DebugGui.Scale();

            GUILayout.BeginArea(new Rect(0, 0, DebugGui.Width, DebugGui.Height));
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(360));

            GUILayout.Label("<size=28><b>SPY</b></size>  <size=12>prototype</size>", DebugGui.Rich);
            GUILayout.Space(10);

            if (sm == null || !ServicesBootstrap.IsReady)
            {
                GUILayout.Label("Services not started. Press Play from the Bootstrap scene.");
            }
            else
            {
                GUI.enabled = !sm.IsBusy;

                GUILayout.Label("Name");
                _name = GUILayout.TextField(_name ?? "", LocalProfile.MaxNameLength);

                GUILayout.Space(10);
                if (GUILayout.Button("Host game", GUILayout.Height(40)))
                {
                    SaveName();
                    _ = sm.HostAsync();
                }

                GUILayout.Space(10);
                GUILayout.Label("Room code");
                GUILayout.BeginHorizontal();
                _code = GUILayout.TextField(_code, 8).ToUpperInvariant();
                if (GUILayout.Button("Join", GUILayout.Width(90), GUILayout.Height(28)))
                {
                    SaveName();
                    _ = sm.JoinAsync(_code);
                }
                GUILayout.EndHorizontal();

                GUI.enabled = true;

                GUILayout.Space(10);
                if (sm.IsBusy) GUILayout.Label("Connecting...");
                else if (!string.IsNullOrEmpty(sm.LastMessage)) GUILayout.Label($"<color=#ff8080>{sm.LastMessage}</color>", DebugGui.Rich);
            }

            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.EndArea();
        }

        void SaveName()
        {
            LocalProfile.Name = _name;
            _name = LocalProfile.Name;
        }
    }
}
