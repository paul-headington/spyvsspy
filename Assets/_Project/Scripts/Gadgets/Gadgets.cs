using System.Collections.Generic;
using UnityEngine;

namespace Spy.Gadgets
{
    /// <summary>A gadget a spy can find in a hiding spot and carry (one at a time).</summary>
    public enum GadgetKind : byte
    {
        None,
        // Stuns
        Tripwire, BananaCrate, BearHugNet, WindUpMice,
        // Slows
        GluePot, OilCan, ItchingPowder, StinkBomb,
        // Comic "deaths"
        JackInTheBox, FakeParcel, PianoRope, ExplodingCigar,
        // Counters
        MagnifyingGlass, DefusingKit, SpareUmbrella,
    }

    /// <summary>What a sprung trap does to a spy. Public (everyone nearby sees the slapstick).</summary>
    public enum TrapEffect : byte
    {
        None,
        Tripped,    // flat on your face
        Slipped,    // skid, then sit dazed
        Netted,     // tangled; mash Use to get out sooner
        Panicked,   // mice! hopping about, can't use anything
        Glued,      // stuck: crawl, no running
        Oiled,      // sliding about like on ice
        Itchy,      // scratching: slow and very conspicuous
        Stinky,     // slow, with a green cloud following you
        Smoking,    // a lit cigar: get clear before it goes off
        Punched,    // death: a boxing glove sends you flying
        BlownUp,    // death: sooty and scattered
        Squashed,   // death: a piano
    }

    /// <summary>How a gadget is used.</summary>
    public enum Placement : byte
    {
        Ground,       // set at your feet; springs when another spy walks over it
        NearDoor,     // like Ground, but only by a door (the piano hangs over the doorway)
        HidingSpot,   // rigs the nearest hiding spot; springs on the next spy to search it
        Decoy,        // a parcel left on the ground that looks like a dropped bag of items
        Counter,      // not a trap: the magnifying glass, the defusing kit, the umbrella
    }

    public readonly struct GadgetInfo
    {
        public readonly GadgetKind Kind;
        public readonly string Name;
        public readonly string TrapName;      // what you leave behind: "tripwire"
        public readonly Placement Placement;
        public readonly TrapEffect Effect;
        public readonly float EffectSeconds;
        public readonly float SetupSeconds;
        public readonly float Weight;         // how often it turns up
        public readonly string Blurb;         // what it does, for the HUD

        public GadgetInfo(GadgetKind kind, string name, string trapName, Placement placement, TrapEffect effect,
            float effectSeconds, float setupSeconds, float weight, string blurb)
        {
            Kind = kind; Name = name; TrapName = trapName; Placement = placement; Effect = effect;
            EffectSeconds = effectSeconds; SetupSeconds = setupSeconds; Weight = weight; Blurb = blurb;
        }

        public bool IsTrap => Placement != Placement.Counter;
        public string Slug => Gadgets.Slug(Name);
    }

    /// <summary>
    /// The gadget table and the rules for what each trap effect does to a spy. Behaviour lives in code (the host's
    /// <see cref="Spy.Missions.MatchManager"/> and each player's <see cref="PlayerTraps"/>); this is the shared data.
    /// </summary>
    public static class Gadgets
    {
        public const float TriggerRadius = 0.7f;
        public const float PianoRadius = 0.9f;
        public const float DoorRange = 2.5f;          // piano rope must be this close to a door
        public const float TrapSpacing = 1.5f;        // between traps
        public const float KeepClearOfLandmarks = 3f; // from drop points and safehouses
        public const float CigarBlastRadius = 3f;
        public const float DeathSeconds = 2.5f;
        public const float MagnifierSeconds = 10f, MagnifierRange = 7f;
        public const float KitSenseRange = 2f;
        public const float DisarmSeconds = 2f, DisarmRange = 1.3f;
        public const float BagPickupSeconds = 1f, BagRange = 1.2f;
        public const float NetMashSeconds = 0.4f;
        public const float SlideSeconds = 0.7f, SlideSpeed = 6f;

        static readonly GadgetInfo[] Table =
        {
            new(GadgetKind.None, "", "", Placement.Counter, TrapEffect.None, 0, 0, 0, ""),
            new(GadgetKind.Tripwire, "Tripwire spool", "tripwire", Placement.Ground, TrapEffect.Tripped, 3f, 2f, 1f,
                "String a wire at your feet. Whoever walks into it falls flat on their face."),
            new(GadgetKind.BananaCrate, "Banana crate", "banana peel", Placement.Ground, TrapEffect.Slipped, 2.5f, 1.5f, 1f,
                "Drop a peel. Whoever steps on it skids along, then sits there dazed."),
            new(GadgetKind.BearHugNet, "Bear-hug net", "net", Placement.Ground, TrapEffect.Netted, 4f, 2.5f, 1f,
                "Rig a net overhead. Whoever walks under it is tangled up (mashing Use frees them sooner)."),
            new(GadgetKind.WindUpMice, "Wind-up mice", "box of mice", Placement.Ground, TrapEffect.Panicked, 3.5f, 2f, 1f,
                "Leave the box. Mice swarm whoever comes by: they hop about and can't use anything."),
            new(GadgetKind.GluePot, "Glue pot", "glue puddle", Placement.Ground, TrapEffect.Glued, 6f, 2f, 1f,
                "Pour a clear puddle. Whoever steps in it is stuck to a crawl and can't run."),
            new(GadgetKind.OilCan, "Oil can", "oil slick", Placement.Ground, TrapEffect.Oiled, 5f, 1.5f, 1f,
                "Pour a slick. Whoever steps in it slides about like on ice."),
            new(GadgetKind.ItchingPowder, "Itching powder", "itching powder", Placement.HidingSpot, TrapEffect.Itchy, 7f, 2f, 1f,
                "Dust a hiding spot. The next spy to search it scratches wildly: slow, and everyone can see."),
            new(GadgetKind.StinkBomb, "Stink bomb", "stink bomb", Placement.Ground, TrapEffect.Stinky, 8f, 1.5f, 1f,
                "Hide it underfoot. Whoever treads on it is slowed, with a green cloud following them about."),
            new(GadgetKind.JackInTheBox, "Jack-in-the-box", "jack-in-the-box", Placement.HidingSpot, TrapEffect.Punched, 0f, 2.5f, 0.7f,
                "Rig a hiding spot. The next spy to search it gets punched across the street and drops what they carry."),
            new(GadgetKind.FakeParcel, "Fake parcel", "fake parcel", Placement.Decoy, TrapEffect.BlownUp, 0f, 2f, 0.7f,
                "Leave a parcel that looks just like a dropped bag of loot. Whoever picks it up goes BOOM."),
            new(GadgetKind.PianoRope, "Piano rope", "piano", Placement.NearDoor, TrapEffect.Squashed, 0f, 5f, 0.5f,
                "Hang a piano over a doorway (slow to set up). Whoever walks under it is squashed flat."),
            new(GadgetKind.ExplodingCigar, "Exploding cigar", "exploding cigar", Placement.HidingSpot, TrapEffect.Smoking, 3f, 2f, 0.7f,
                "Hide it in a hiding spot. The next spy to search it lights up: run, or drop what you carry."),
            new(GadgetKind.MagnifyingGlass, "Magnifying glass", "", Placement.Counter, TrapEffect.None, 0, 0, 0.8f,
                "Use it to spot every trap near you for a few seconds."),
            new(GadgetKind.DefusingKit, "Defusing kit", "", Placement.Counter, TrapEffect.None, 0, 0, 0.8f,
                "Senses traps right next to you. Disarm one and it's yours to use."),
            new(GadgetKind.SpareUmbrella, "Spare umbrella", "", Placement.Counter, TrapEffect.None, 0, 0, 0.8f,
                "Just carry it: it takes the hit from the next trap that would get you."),
        };

        public static GadgetInfo Info(GadgetKind kind) => Table[(int)kind < Table.Length ? (int)kind : 0];

        public static IEnumerable<GadgetInfo> All
        {
            get { for (int i = 1; i < Table.Length; i++) yield return Table[i]; }
        }

        public static int Count => Table.Length - 1;

        public static string Slug(string name) => name.ToLowerInvariant().Replace(' ', '-');

        /// <summary>A random gadget, weighted by how often each turns up.</summary>
        public static GadgetKind Random(System.Random rng)
        {
            float total = 0;
            foreach (var g in All) total += g.Weight;
            double r = rng.NextDouble() * total;
            foreach (var g in All)
            {
                r -= g.Weight;
                if (r <= 0) return g.Kind;
            }
            return GadgetKind.Tripwire;
        }

        // ---------- What each effect does ----------

        public static bool IsDeath(TrapEffect e) => e is TrapEffect.Punched or TrapEffect.BlownUp or TrapEffect.Squashed;

        /// <summary>Can't search, work, set traps or use doors.</summary>
        public static bool BlocksActions(TrapEffect e) =>
            IsDeath(e) || e is TrapEffect.Tripped or TrapEffect.Slipped or TrapEffect.Netted or TrapEffect.Panicked;

        /// <summary>Can't walk at all (sliding is forced movement, not walking).</summary>
        public static bool Stops(TrapEffect e) => IsDeath(e) || e is TrapEffect.Tripped or TrapEffect.Netted;

        public static bool BlocksRunning(TrapEffect e) => e != TrapEffect.None && e != TrapEffect.Smoking;

        /// <summary>Multiplier on walking speed while the effect lasts.</summary>
        public static float SpeedMultiplier(TrapEffect e) => e switch
        {
            TrapEffect.Glued => 0.3f,
            TrapEffect.Itchy or TrapEffect.Stinky => 0.6f,
            TrapEffect.Panicked => 0.8f,
            _ when Stops(e) => 0f,
            _ => 1f,
        };

        /// <summary>A short public label over the victim's head.</summary>
        public static string Tell(TrapEffect e) => e switch
        {
            TrapEffect.Tripped => "tripped!",
            TrapEffect.Slipped => "whoa!",
            TrapEffect.Netted => "tangled in a net!",
            TrapEffect.Panicked => "MICE!",
            TrapEffect.Glued => "stuck!",
            TrapEffect.Oiled => "slipping about!",
            TrapEffect.Itchy => "scratching!",
            TrapEffect.Stinky => "pooh!",
            TrapEffect.Smoking => "fizzing cigar!",
            TrapEffect.Punched => "POW!",
            TrapEffect.BlownUp => "BOOM!",
            TrapEffect.Squashed => "SPLAT!",
            _ => "",
        };

        // ---------- Art (Resources/Gadgets) ----------

        static readonly Dictionary<string, Sprite> Sprites = new();

        /// <summary>A sprite from Resources/Gadgets by file name ("tripwire-spool", "fx-piano").</summary>
        public static Sprite Sprite(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (!Sprites.TryGetValue(file, out var s))
                Sprites[file] = s = Resources.Load<Sprite>("Gadgets/" + file);
            return s;
        }

        public static Sprite Icon(GadgetKind kind) => kind == GadgetKind.None ? null : Sprite(Info(kind).Slug);
    }
}
