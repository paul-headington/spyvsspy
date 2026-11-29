using System.Collections.Generic;
using System.Linq;
using Spy.Gadgets;
using Spy.Missions;
using Spy.Player;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>
    /// Your inventory, always on screen in the bottom-right during a match: a slot for each item you carry and each
    /// thing you've made (the ledger, the diamond), with empty slots up to your four mission items. Each shows the item's icon (Art/Items) and name. Items your next
    /// step uses are outlined, and anything new pops in so you notice the find.
    /// </summary>
    public static class InventoryBar
    {
        public struct Slot
        {
            public string label;
            public Color colour;
            public Sprite icon;     // null: drawn as a coloured chip
            public bool made;       // produced by a step, not found
            public bool neededNow;  // used by your next step
            public bool empty;
        }

        const float SlotW = 74, SlotH = 74, Gap = 6, PopSeconds = 0.6f;
        static readonly Color MadeColour = new(0.85f, 0.72f, 0.45f);
        static readonly Color NeededColour = new(1f, 0.84f, 0.29f);

        // When each slot's thing first appeared, for the pop-in. Keyed by label.
        static readonly Dictionary<string, float> Arrived = new();

        /// <summary>What the bar shows for this spy, in order: carried items, made things, then empty slots.</summary>
        public static List<Slot> SlotsFor(PlayerMission m)
        {
            var slots = new List<Slot>();
            if (m == null || !m.HasMission) return slots;
            var catalog = MatchManager.Instance != null ? MatchManager.Instance.Catalog : null;
            var step = PlayerInteract.CurrentStep(m);
            var uses = new HashSet<int>();
            if (step != null && catalog != null)
                foreach (var def in step.uses) uses.Add(catalog.IndexOf(def));

            foreach (int item in m.Carried)
            {
                var def = catalog != null && item >= 0 && item < catalog.items.Length ? catalog.items[item] : null;
                slots.Add(new Slot
                {
                    label = def != null ? def.displayName : "Item",
                    colour = def != null ? def.color : Color.white,
                    icon = def != null ? def.icon : null,
                    neededNow = uses.Contains(item),
                });
            }
            foreach (string thing in m.Made)
                slots.Add(new Slot
                {
                    label = thing, colour = MadeColour, made = true, neededNow = step != null && step.needs == thing,
                    icon = catalog != null ? catalog.MadeIcon(thing) : null,
                });

            int stillToFind = m.MissionItems.Count(i => !m.Carried.Contains(i) && !m.Used.Contains(i));
            for (int i = 0; i < stillToFind && slots.Count < MissionDefinition.ItemsPerMission; i++)
                slots.Add(new Slot { empty = true });
            return slots;
        }

        public static void Draw(PlayerMission m)
        {
            if (m == null || !m.HasMission || (m.Phase != MatchPhase.Briefing && m.Phase != MatchPhase.Hunt)) return;
            var slots = SlotsFor(m);
            if (slots.Count == 0) return;

            float W = DebugGui.Width, H = DebugGui.Height;
            float total = slots.Count * SlotW + (slots.Count - 1) * Gap;
            float x = W - 10 - total, y = H - 36 - SlotH;
            GUI.Label(new Rect(x, y - 20, total, 20), "<b>Inventory</b>", DebugGui.Rich);

            foreach (var slot in slots)
            {
                var r = new Rect(x, y, SlotW, SlotH);
                DrawSlot(r, slot);
                x += SlotW + Gap;
            }


            DrawGadgetSlot(new Rect(W - 10 - total - 16 - SlotW, y, SlotW, SlotH));

            // Forget things no longer held, so finding a second copy later pops again.
            var held = new HashSet<string>(slots.Where(s => !s.empty).Select(s => s.label));
            if (PlayerTraps.Local != null && PlayerTraps.Local.Gadget != GadgetKind.None)
                held.Add(Gadgets.Gadgets.Info(PlayerTraps.Local.Gadget).Name);
            foreach (var gone in Arrived.Keys.Where(k => !held.Contains(k)).ToList()) Arrived.Remove(gone);
        }

        /// <summary>
        /// The gadget slot, left of your items: the gadget you carry and the key to use it, with what it does underneath
        /// when you've just picked it up.
        /// </summary>
        static void DrawGadgetSlot(Rect r)
        {
            var traps = PlayerTraps.Local;
            if (traps == null) return;
            var kind = traps.Gadget;
            GUI.Label(new Rect(r.x - 20, r.y - 20, r.width + 40, 20), "<b>Gadget [G]</b>", Name);
            if (kind == GadgetKind.None)
            {
                DrawSlot(r, new Slot { empty = true });
                return;
            }
            var info = Gadgets.Gadgets.Info(kind);
            DrawSlot(r, new Slot { label = info.Name, icon = Gadgets.Gadgets.Icon(kind), colour = new Color(0.6f, 0.8f, 1f) });

            // What it does, while it's new.
            if (Arrived.TryGetValue(info.Name, out float since) && Time.unscaledTime - since < 8f)
                GUI.Label(new Rect(r.xMax - 300, r.y - 64, 300, 42), $"<size=11><i>{info.Blurb}</i></size>",
                    new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.LowerRight });
        }

        static GUIStyle _name;
        static GUIStyle Name => _name ??= new GUIStyle(DebugGui.Rich)
        {
            alignment = TextAnchor.LowerCenter, fontSize = 10, wordWrap = true, clipping = TextClipping.Clip,
        };

        static void DrawSlot(Rect r, Slot slot)
        {
            var old = GUI.color;
            if (slot.empty)
            {
                GUI.color = new Color(1, 1, 1, 0.35f);
                GUI.Box(r, GUIContent.none);
                GUI.Label(new Rect(r.x, r.y + 18, r.width, 24), "<color=#ffffff66>?</color>", Name);
                GUI.color = old;
                return;
            }

            // Pop in: grow from small, briefly, when it first shows up.
            if (!Arrived.TryGetValue(slot.label, out float since)) Arrived[slot.label] = since = Time.unscaledTime;
            float t = Mathf.Clamp01((Time.unscaledTime - since) / PopSeconds);
            float scale = Mathf.Lerp(1.35f, 1f, 1f - (1f - t) * (1f - t));
            r = new Rect(r.center.x - r.width * scale / 2f, r.center.y - r.height * scale / 2f, r.width * scale, r.height * scale);

            if (slot.neededNow)
            {
                GUI.color = NeededColour;
                GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture);
                GUI.color = old;
            }
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none); // twice for a darker backing

            // The item's icon (or, without one, a coloured chip; made things a square so they read differently).
            float iconSize = r.height - 26;
            var iconRect = new Rect(r.center.x - iconSize / 2f, r.y + 3, iconSize, iconSize);
            if (slot.icon != null)
                GUI.DrawTexture(iconRect, slot.icon.texture, ScaleMode.ScaleToFit);
            else
            {
                GUI.color = slot.colour;
                var chip = new Rect(r.center.x - 12, r.y + 8, 24, 24);
                GUI.DrawTexture(chip, slot.made ? Texture2D.whiteTexture : Core.PlaceholderSprites.Circle.texture);
                GUI.color = old;
            }
            GUI.Label(new Rect(r.x + 2, r.yMax - 24, r.width - 4, 24), slot.label, Name);
        }
    }
}
