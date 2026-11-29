using System.Collections.Generic;
using System.Linq;
using Spy.Appearance;
using Spy.Core;
using Spy.Items;
using Spy.Map;
using Spy.Missions;
using Spy.Networking;
using Spy.Player;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>
    /// The city map you open with M (or Select on a gamepad). It's a picture of the city with no people on it, marked
    /// with where you are, your next step's place, and the places your item hints point to. Hints only name a
    /// building or an alley, so the map marks that place, never the exact hiding spot. Anything inside a building is
    /// marked at its street door. Your mission papers sit beside it in an open briefcase (<see cref="MissionBriefcase"/>).
    /// </summary>
    public static class CityMap
    {
        public enum MarkerKind { You, Step, Item, Building }

        public struct Marker
        {
            public MarkerKind kind;
            public Vector2 position;   // in the city
            public string label;
            public Sprite icon;        // items: drawn on the pin
        }

        const int PixelsPerTile = 5;

        public static bool IsOpen { get; set; }
        public static Texture2D Picture { get; private set; }
        public static Rect PictureBounds { get; private set; }

        /// <summary>Opens (taking a fresh picture of the city) or closes the map.</summary>
        public static void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen) Render();
        }

        /// <summary>Where a point in any area shows on the city map: interiors map to their street door.</summary>
        public static Vector2? ToCity(Vector2 position, int areaId)
        {
            if (areaId == Area.City) return position;
            foreach (var door in Door.All)
                if (door.AreaId == areaId && door.Target != null && door.Target.AreaId == Area.City)
                    return door.Target.Position;
            return null;
        }

        /// <summary>Everything the map marks for this spy, using only what they already know.</summary>
        public static List<Marker> MarkersFor(PlayerMission m)
        {
            var markers = new List<Marker>();

            foreach (var door in Door.All.OrderBy(d => d.Id))
                if (door.AreaId == Area.City && door.Target != null && door.Target.AreaId != Area.City)
                    markers.Add(new Marker { kind = MarkerKind.Building, position = door.Position, label = Area.NameOf(door.Target.AreaId) });

            if (m == null) return markers;

            if (m.TryGetComponent(out AreaMember member))
            {
                var you = ToCity(m.transform.position, member.CurrentArea);
                if (you.HasValue) markers.Add(new Marker { kind = MarkerKind.You, position = you.Value, label = "You" });
            }

            if (!m.HasMission || m.Phase != MatchPhase.Hunt) return markers;

            var interact = m.GetComponent<PlayerInteract>();
            var step = PlayerInteract.CurrentStep(m);
            if (step != null && interact != null && interact.StepPosition.HasValue)
            {
                var at = ToCity(interact.StepPosition.Value, interact.StepArea);
                if (at.HasValue) markers.Add(new Marker { kind = MarkerKind.Step, position = at.Value, label = step.verb });
            }

            var catalog = MatchManager.Instance != null ? MatchManager.Instance.Catalog : null;
            for (int i = 0; i < m.MissionItems.Length && i < m.Hints.Length; i++)
            {
                int item = m.MissionItems[i];
                if (m.Carried.Contains(item) || m.Used.Contains(item)) continue;
                var place = PlaceOf(m.Hints[i]);
                if (!place.HasValue) continue;
                markers.Add(new Marker
                {
                    kind = MarkerKind.Item, position = place.Value,
                    label = catalog != null ? catalog.ItemName(item) : "Item",
                    icon = catalog != null ? catalog.ItemIcon(item) : null,
                });
            }
            return markers;
        }

        /// <summary>The middle of the place a hint names (a building's door, or an alley), if it names one.</summary>
        public static Vector2? PlaceOf(string hint)
        {
            if (string.IsNullOrEmpty(hint)) return null;
            var spots = HidingSpot.All.Where(s => s.Hint == hint).ToList();
            if (spots.Count == 0) return null;
            if (spots[0].AreaId != Area.City) return ToCity(spots[0].Position, spots[0].AreaId);
            var sum = Vector2.zero;
            foreach (var s in spots) sum += s.Position;
            return sum / spots.Count;
        }

        /// <summary>
        /// Photographs the city from above, without any characters on it and with every building solid. Done each time the
        /// map opens, so it shows what's changed (the blown vault, the townhouse door).
        /// </summary>
        public static Texture2D Render()
        {
            var city = Area.Get(Area.City);
            if (city == null) return null;
            var rect = city.Bounds;
            int w = Mathf.RoundToInt(rect.width * PixelsPerTile), h = Mathf.RoundToInt(rect.height * PixelsPerTile);

            // Hide everyone, and put faded buildings back to solid, just for the photo.
            var hidden = new List<Renderer>();
            foreach (var c in Object.FindObjectsByType<CharacterAppearance>())
                foreach (var r in c.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            var faded = new List<(SpriteRenderer r, Color c)>();
            foreach (var b in Object.FindObjectsByType<BuildingArt>())
                if (b.TryGetComponent(out SpriteRenderer sr) && sr.color.a < 1f)
                {
                    faded.Add((sr, sr.color));
                    sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f);
                }

            var go = new GameObject("CityMapCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = RenderTexture.GetTemporary(w, h, 24);
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = rect.height / 2f;
                cam.aspect = rect.width / rect.height;
                cam.transform.position = new Vector3(rect.center.x, rect.center.y, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
                if (Camera.main != null) cam.cullingMask = Camera.main.cullingMask;
                cam.targetTexture = rt;
                cam.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                if (Picture == null || Picture.width != w || Picture.height != h)
                {
                    if (Picture != null) Object.Destroy(Picture);
                    Picture = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                }
                Picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                Picture.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;
                PictureBounds = rect;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(go);
                foreach (var r in hidden) if (r != null) r.enabled = true;
                foreach (var (r, c) in faded) if (r != null) r.color = c;
            }
            return Picture;
        }

        // ---------------- Drawing (IMGUI, inside GameHud's scaled OnGUI) ----------------

        static GUIStyle _tag, _title;
        static GUIStyle Tag => _tag ??= new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 11 };
        static GUIStyle Title => _title ??= new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };

        static readonly Color YouColour = new(0.35f, 0.85f, 1f);
        static readonly Color StepColour = new(1f, 0.42f, 0.38f);
        static readonly Color ItemColour = new(1f, 0.84f, 0.29f);

        public static void Draw(PlayerMission m)
        {
            if (Picture == null) return;

            float W = DebugGui.Width, H = DebugGui.Height;
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
            GUI.color = old;

            // Your briefcase on the right, with your mission papers in it.
            float bh = Mathf.Min(H - 60, (W * 0.42f) / MissionBriefcase.Aspect), bw = bh * MissionBriefcase.Aspect;
            var briefcase = new Rect(W - 16 - bw, (H - bh) / 2f, bw, bh);

            // The map fills the rest, keeping its shape, leaving room for the title and the key.
            float aspect = PictureBounds.width / PictureBounds.height;
            float left = 20, right = briefcase.x - 20;
            float maxW = right - left, maxH = H - 130;
            float mw = Mathf.Min(maxW, maxH * aspect), mh = mw / aspect;
            var map = new Rect(left + (maxW - mw) / 2f, 50 + (maxH - mh) / 2f, mw, mh);
            MissionBriefcase.Draw(briefcase, m);
            GUI.Box(new Rect(map.x - 4, map.y - 4, map.width + 8, map.height + 8), GUIContent.none);
            GUI.DrawTexture(map, Picture, ScaleMode.StretchToFill);
            GUI.Label(new Rect(map.x, map.y - 38, map.width, 30), "<b>City map</b>", Title);

            var markers = MarkersFor(m);
            // Buildings first (underneath), then items, the step, and you on top.
            foreach (var kind in new[] { MarkerKind.Building, MarkerKind.Item, MarkerKind.Step, MarkerKind.You })
            {
                // Several items in the same place share one pin with all their names.
                foreach (var group in markers.Where(k => k.kind == kind).GroupBy(k => k.position))
                {
                    var p = ToScreen(group.Key, map);
                    string label = string.Join(", ", group.Select(g => g.label));
                    DrawPin(kind, p, label);
                    if (kind == MarkerKind.Item) DrawIcons(p, group.Select(g => g.icon).ToList());
                }
            }

            string key = "<color=#5ad8ff>●</color> You    <color=#ff6b61>●</color> Next step    <color=#ffd54a>●</color> Hint for an item you still need\n" +
                         "Anything inside a building is marked at its door";
            var under = new Rect(map.x, map.yMax + 10, map.width, 22);
            var wrapped = new GUIStyle(Tag) { wordWrap = true };
            GUI.Label(new Rect(under.x, under.y, under.width, 40), key, wrapped);
            GUI.Label(new Rect(under.x, under.y + 40, under.width, 22), "M / Esc to close", Tag);
        }

        static Vector2 ToScreen(Vector2 world, Rect map)
        {
            var b = PictureBounds;
            float u = Mathf.InverseLerp(b.xMin, b.xMax, world.x), v = Mathf.InverseLerp(b.yMin, b.yMax, world.y);
            return new Vector2(map.x + u * map.width, map.yMax - v * map.height);
        }

        static void DrawPin(MarkerKind kind, Vector2 p, string label)
        {
            switch (kind)
            {
                case MarkerKind.Building:
                    Shadowed(new Rect(p.x - 60, p.y + 2, 120, 16), $"<b>{label}</b>", Color.white);
                    break;
                case MarkerKind.Item:
                    Dot(p, 28, ItemColour);   // a yellow disc behind the item icons
                    Shadowed(new Rect(p.x - 100, p.y - 32, 200, 16), label, ItemColour);
                    break;
                case MarkerKind.Step:
                    Dot(p, 14, StepColour);
                    Dot(p, 6, Color.white);
                    Shadowed(new Rect(p.x - 110, p.y - 26, 220, 16), $"<b>▼ {label}</b>", StepColour);
                    break;
                case MarkerKind.You:
                    // Pulses so it's easy to find.
                    float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
                    Dot(p, 13 * pulse, Color.white);
                    Dot(p, 9, YouColour);
                    break;
            }
        }

        /// <summary>The items' icons in a little row on their pin.</summary>
        static void DrawIcons(Vector2 p, List<Sprite> icons)
        {
            const float size = 22;
            float x = p.x - icons.Count * size / 2f;
            foreach (var icon in icons)
            {
                if (icon != null) GUI.DrawTexture(new Rect(x, p.y - size / 2f, size, size), icon.texture, ScaleMode.ScaleToFit);
                x += size;
            }
        }

        static void Dot(Vector2 centre, float size, Color colour)
        {
            var old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(new Rect(centre.x - size / 2f, centre.y - size / 2f, size, size), PlaceholderSprites.Circle.texture);
            GUI.color = old;
        }

        static void Shadowed(Rect r, string text, Color colour)
        {
            var old = GUI.contentColor;
            GUI.contentColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, Tag);
            GUI.contentColor = colour;
            GUI.Label(r, text, Tag);
            GUI.contentColor = old;
        }
    }
}
