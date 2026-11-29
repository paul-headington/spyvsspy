using System.Linq;
using Spy.Missions;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>
    /// Your secret mission, written on the papers in an open briefcase beside the city map: the title and briefing on
    /// the sheet clipped in the lid, and the items to find (with hints) and the steps on the dossier in the base.
    /// </summary>
    public static class MissionBriefcase
    {
        // The art (Resources/UI/Briefcase.png, 896×1152) and its two paper sheets, in pixels from the top-left.
        const float ArtW = 896, ArtH = 1152;
        static readonly Rect LidPaper = Rect.MinMaxRect(209, 185, 682, 494);
        static readonly Rect BasePaper = Rect.MinMaxRect(89, 605, 809, 1026);

        public const float Aspect = ArtW / ArtH;

        static Texture2D _art;
        static bool _loaded;
        public static Texture2D Art
        {
            get
            {
                if (!_loaded) { _art = Resources.Load<Texture2D>("UI/Briefcase"); _loaded = true; }
                return _art;
            }
        }

        static GUIStyle _ink, _title;
        static GUIStyle Ink => _ink ??= new GUIStyle(DebugGui.Rich) { fontSize = 11, normal = { textColor = new Color(0.17f, 0.13f, 0.09f) } };
        static GUIStyle Title => _title ??= new GUIStyle(Ink) { fontSize = 15, alignment = TextAnchor.UpperCenter };

        const string Done = "#2e7d32", Held = "#a35f00", Now = "#b3261e", Faded = "#8a7f70";

        /// <summary>Draws the briefcase filling <paramref name="r"/> (which should have the art's shape).</summary>
        public static void Draw(Rect r, PlayerMission m)
        {
            if (Art != null) GUI.DrawTexture(r, Art, ScaleMode.StretchToFill);
            else GUI.Box(r, GUIContent.none);

            var catalog = MatchManager.Instance != null ? MatchManager.Instance.Catalog : null;
            var def = m != null && m.HasMission && catalog != null ? catalog.Mission(m.MissionId) : null;

            var lid = Inset(Place(LidPaper, r), 10, 8);
            var paper = Inset(Place(BasePaper, r), 12, 10);

            if (def == null)
            {
                GUI.Label(lid, "<b>No mission yet</b>\n\nWait for the host to start the match.", Title);
                return;
            }

            GUILayout.BeginArea(lid);
            GUILayout.Label($"<color={Now}><b>TOP SECRET</b></color>", Title);
            GUILayout.Label($"<b><size=16>{def.title}</size></b>", Title);
            GUILayout.Label(def.briefing, Ink);
            GUILayout.EndArea();

            GUILayout.BeginArea(paper);
            GUILayout.Label("<b>Find</b>", Ink);
            for (int i = 0; i < m.MissionItems.Length; i++)
            {
                int item = m.MissionItems[i];
                bool used = m.Used.Contains(item), carried = m.Carried.Contains(item);
                string box = used ? $"<color={Done}>✔</color>" : carried ? $"<color={Held}>●</color>" : "○";
                string hint = i < m.Hints.Length ? m.Hints[i] : "";
                GUILayout.BeginHorizontal();
                GUILayout.Label(box, Ink, GUILayout.Width(14));
                Icon(catalog.ItemIcon(item), used);
                GUILayout.Label($"<b>{catalog.ItemName(item)}</b>  <i><color={Faded}>{hint}</color></i>", Ink);
                GUILayout.EndHorizontal();
            }
            foreach (var thing in m.Made)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<color={Held}>●</color>", Ink, GUILayout.Width(14));
                Icon(catalog.MadeIcon(thing), false);
                GUILayout.Label($"<b>{thing}</b>  <i><color={Faded}>made, in your bag</color></i>", Ink);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4);
            GUILayout.Label("<b>Then</b>", Ink);
            for (int i = 0; i < def.steps.Count; i++)
            {
                var s = def.steps[i];
                string place = MatchManager.StepPlace(s.site, s.kind, m.DropPointId);
                string line = s.verb + (place == "anywhere" ? "" : $" <i>at {place}</i>");
                GUILayout.Label(i < m.StepIndex ? $"<color={Done}>✔</color> <color={Faded}>{line}</color>" :
                                i == m.StepIndex ? $"<color={Now}>▶ <b>{line}</b></color>" : $"   {line}", Ink);
            }
            GUILayout.EndArea();
        }

        /// <summary>A small item icon in a row of the dossier (faded once used).</summary>
        static void Icon(Sprite icon, bool faded)
        {
            var r = GUILayoutUtility.GetRect(18, 18, GUILayout.Width(18), GUILayout.Height(18));
            if (icon == null) return;
            var old = GUI.color;
            if (faded) GUI.color = new Color(1, 1, 1, 0.4f);
            GUI.DrawTexture(r, icon.texture, ScaleMode.ScaleToFit);
            GUI.color = old;
        }

        /// <summary>A rectangle on the art (in art pixels) placed onto the briefcase as drawn on screen.</summary>
        static Rect Place(Rect art, Rect onScreen)
        {
            float sx = onScreen.width / ArtW, sy = onScreen.height / ArtH;
            return new Rect(onScreen.x + art.x * sx, onScreen.y + art.y * sy, art.width * sx, art.height * sy);
        }

        static Rect Inset(Rect r, float x, float y) => new(r.x + x, r.y + y, r.width - 2 * x, r.height - 2 * y);
    }
}
