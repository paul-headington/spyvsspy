using UnityEngine;

namespace Spy.UI
{
    /// <summary>Helpers for the prototype IMGUI screens: DPI-independent scaling and a rich-text style.</summary>
    public static class DebugGui
    {
        const float ReferenceHeight = 720f;

        public static float ScaleFactor => Mathf.Max(1f, Screen.height / ReferenceHeight);
        public static float Width => Screen.width / ScaleFactor;
        public static float Height => Screen.height / ScaleFactor;

        static GUIStyle _rich;
        public static GUIStyle Rich => _rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

        public static void Scale() => GUI.matrix = Matrix4x4.Scale(new Vector3(ScaleFactor, ScaleFactor, 1f));
    }
}
