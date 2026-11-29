using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spy.Core;
using Spy.Missions;
using Spy.Player;
using UnityEditor;
using UnityEngine;

namespace Spy.EditorTools
{
    /// <summary>
    /// Creates the starter items and missions (only those that don't exist yet, so hand edits survive), rebuilds the
    /// catalog from whatever item and mission assets are in their folders, and makes sure the Player prefab has the
    /// mission components.
    ///
    /// Every mission has exactly four items and shares at least one with another mission (the contested items:
    /// Office uniform, Lockpick, Crowbar, Gloves, Wire cutters, Toolkit), linking all eight in a chain, so any set of
    /// spies can be dealt missions where everyone has a rival.
    /// </summary>
    public static class MissionContentBuilder
    {
        const string Root = "Assets/_Project/ScriptableObjects/";
        const string ItemDir = Root + "Items/";
        const string MissionDir = Root + "Missions/";
        public const string CatalogPath = Root + "MissionCatalog.asset";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        // Mission site keys (placed in the city by GreyboxCityGenerator).
        public const string OfficeWindow = "office-window", OfficeCopier = "office-copier", OfficeFiles = "office-files",
            OfficeBug = "office-bug", CafeBug = "cafe-bug", MuseumBug = "museum-bug", MuseumVault = "museum-vault",
            MuseumDiamond = "museum-diamond", TownhouseDoor = "townhouse-door", TownhouseSafe = "townhouse-safe",
            RadioMast = "radio-mast", Substation = "substation", Garage = "garage", CityGate = "city-gate", Vip = "plaza-vip";

        static readonly (string name, int rgb)[] StarterItems =
        {
            ("Rifle stock", 0x8D6E63), ("Rifle barrel", 0x455A64), ("Scope", 0x263238), ("Office uniform", 0x5C6BC0),
            ("Dynamite", 0xE53935), ("Detonator", 0xFFB300), ("Timer", 0x90A4AE), ("Wire cutters", 0xF4511E),
            ("Lockpick", 0xB0BEC5), ("Stethoscope", 0x26A69A), ("Drill", 0xFDD835), ("Crowbar", 0xC62828),
            ("Grappling hook", 0x78909C), ("Glass cutter", 0x80DEEA), ("Gloves", 0x212121),
            ("Blank paper", 0xFAFAFA), ("Ink", 0x1A237E),
            ("Bugs", 0x43A047), ("Toolkit", 0x6D4C41), ("Radio", 0x2E7D32),
            ("Fuse", 0xFFCA28), ("Torch", 0xFFF176),
            ("Car keys", 0x9E9E9E), ("Fuel can", 0xD32F2F), ("Fake plates", 0xFFEB3B),
        };

        class StepSpec
        {
            public StepKind Kind = StepKind.Job;
            public string Verb, Site = "", Needs = "", Produces = "";
            public string[] Uses = new string[0];
            public bool Consumes = true;
            public float Seconds = 5f;
            public WorldFlags Requires, Triggers;
        }

        static StepSpec Prepare(string verb, string site, string[] uses, string produces, float seconds = 6f) =>
            new() { Kind = StepKind.Prepare, Verb = verb, Site = site, Uses = uses, Produces = produces, Seconds = seconds };
        static StepSpec Job(string verb, string site, string[] uses, float seconds = 5f) =>
            new() { Kind = StepKind.Job, Verb = verb, Site = site, Uses = uses, Seconds = seconds };
        static StepSpec Extract(string verb = "Get away", string site = "", string needs = "") =>
            new() { Kind = StepKind.Extract, Verb = verb, Site = site, Needs = needs, Seconds = 2f };

        static StepSpec With(this StepSpec s, string needs = null, string produces = null, bool? consumes = null,
            WorldFlags requires = WorldFlags.None, WorldFlags triggers = WorldFlags.None)
        {
            if (needs != null) s.Needs = needs;
            if (produces != null) s.Produces = produces;
            if (consumes.HasValue) s.Consumes = consumes.Value;
            if (requires != WorldFlags.None) s.Requires = requires;
            if (triggers != WorldFlags.None) s.Triggers = triggers;
            return s;
        }

        static readonly (string title, string briefing, string[] items, StepSpec[] steps)[] StarterMissions =
        {
            ("The Long Shot",
                "A VIP crosses the plaza now and then. Put a rifle together, get to the Office's top-floor window in a " +
                "borrowed uniform and take your shot while the target is in the open.",
                new[] { "Rifle stock", "Rifle barrel", "Scope", "Office uniform" },
                new[]
                {
                    Prepare("Assemble the rifle", "", new[] { "Rifle stock", "Rifle barrel", "Scope" }, "Sniper rifle"),
                    Job("Take the shot", OfficeWindow, new[] { "Office uniform" }).With(needs: "Sniper rifle", requires: WorldFlags.VipPresent),
                    Extract(),
                }),
            ("Big Bang",
                "The Museum vault needs opening, loudly. Wire up a bomb, cut the alarm and plant it against the vault wall. " +
                "Then be somewhere else.",
                new[] { "Dynamite", "Detonator", "Timer", "Wire cutters" },
                new[]
                {
                    Prepare("Wire up the bomb", "", new[] { "Dynamite", "Detonator", "Timer" }, "Bomb"),
                    Job("Plant the bomb", MuseumVault, new[] { "Wire cutters" }, 6f).With(needs: "Bomb", triggers: WorldFlags.VaultBlown),
                    Extract(),
                }),
            ("Safe Cracker",
                "A ledger full of secrets sits in the safe of a locked townhouse. Pick the lock, crack the safe and walk out " +
                "with the book.",
                new[] { "Lockpick", "Stethoscope", "Drill", "Crowbar" },
                new[]
                {
                    Job("Pick the lock", TownhouseDoor, new[] { "Lockpick" }).With(triggers: WorldFlags.TownhouseOpen),
                    Job("Crack the safe", TownhouseSafe, new[] { "Stethoscope", "Drill", "Crowbar" }, 10f).With(produces: "Ledger"),
                    Extract("Get away with the ledger", needs: "Ledger"),
                }),
            ("Cat Burglar",
                "The Museum's prize diamond sits under glass. Drop in from above, cut the case, prise out the stone and " +
                "disappear.",
                new[] { "Grappling hook", "Glass cutter", "Gloves", "Crowbar" },
                new[]
                {
                    Job("Lift the diamond", MuseumDiamond, new[] { "Grappling hook", "Glass cutter", "Gloves", "Crowbar" }, 8f).With(produces: "Diamond"),
                    Extract("Get away with the diamond", needs: "Diamond"),
                }),
            ("The Switch",
                "A file in the Office must quietly become a different file. Forge a copy on their own copier, then pick " +
                "the filing cabinet and swap it for the real one, in uniform, so nobody looks twice.",
                new[] { "Blank paper", "Ink", "Lockpick", "Office uniform" },
                new[]
                {
                    Prepare("Forge the file", OfficeCopier, new[] { "Blank paper", "Ink" }, "Forged file"),
                    Job("Swap the files", OfficeFiles, new[] { "Office uniform", "Lockpick" }).With(needs: "Forged file", produces: "Real file"),
                    Extract("Get away with the real file", needs: "Real file"),
                }),
            ("Wiretap",
                "Put ears in the Café, the Office and the Museum, then splice the lines into the radio mast in the park.",
                new[] { "Bugs", "Toolkit", "Radio", "Wire cutters" },
                new[]
                {
                    Job("Bug the Café", CafeBug, new[] { "Bugs", "Toolkit" }, 4f).With(consumes: false),
                    Job("Bug the Office", OfficeBug, new[] { "Bugs", "Toolkit" }, 4f).With(consumes: false),
                    Job("Bug the Museum", MuseumBug, new[] { "Bugs", "Toolkit" }, 4f),
                    Job("Splice in and transmit", RadioMast, new[] { "Radio", "Wire cutters" }, 6f),
                    Extract(),
                }),
            ("Blackout",
                "Cut the city's power at the substation, then slip away while the lights are out. Everyone will notice. " +
                "Nobody will see you go.",
                new[] { "Wire cutters", "Gloves", "Fuse", "Torch" },
                new[]
                {
                    Job("Cut the power", Substation, new[] { "Wire cutters", "Gloves", "Fuse", "Torch" }, 6f).With(triggers: WorldFlags.Blackout),
                    Extract("Get away in the dark").With(requires: WorldFlags.Blackout),
                }),
            ("Getaway",
                "Someone important needs to leave town tonight. Get a car ready at the garage, with fuel and new plates, " +
                "and drive it out through the city gate.",
                new[] { "Car keys", "Fuel can", "Fake plates", "Toolkit" },
                new[]
                {
                    Prepare("Get the car ready", Garage, new[] { "Car keys", "Fuel can", "Fake plates", "Toolkit" }, "Getaway car", 8f),
                    Extract("Drive out through the gate", CityGate, "Getaway car"),
                }),
        };

        [MenuItem("Spy/Content/Rebuild Mission Catalog")]
        public static void RebuildFromMenu() => EnsureContent();

        /// <summary>Creates missing starter content, rebuilds the catalog and saves it.</summary>
        public static void EnsureContent()
        {
            Directory.CreateDirectory(ItemDir);
            Directory.CreateDirectory(MissionDir);

            foreach (var (name, rgb) in StarterItems)
            {
                var path = ItemDir + name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<ItemDefinition>(path) != null) continue;
                var item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.displayName = name;
                item.color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
                AssetDatabase.CreateAsset(item, path);
            }

            ItemDefinition Item(string n) =>
                AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemDir + n + ".asset") ?? throw new System.Exception($"No item '{n}'");

            foreach (var (title, briefing, items, steps) in StarterMissions)
            {
                var path = MissionDir + title + ".asset";
                if (AssetDatabase.LoadAssetAtPath<MissionDefinition>(path) != null) continue;
                var mission = ScriptableObject.CreateInstance<MissionDefinition>();
                mission.title = title;
                mission.briefing = briefing;
                mission.items = items.Select(Item).ToArray();
                mission.steps = steps.Select(s => new MissionStep
                {
                    kind = s.Kind, verb = s.Verb, site = s.Site, uses = s.Uses.Select(Item).ToArray(), consumes = s.Consumes,
                    needs = s.Needs, produces = s.Produces, seconds = s.Seconds, requires = s.Requires, triggers = s.Triggers,
                }).ToList();
                AssetDatabase.CreateAsset(mission, path);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<MissionCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.items = LoadAll<ItemDefinition>(ItemDir);
            catalog.missions = LoadAll<MissionDefinition>(MissionDir);
            AssignIcons(catalog);
            EditorUtility.SetDirty(catalog);

            EnsurePlayerComponents();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Missions] Catalog: {catalog.items.Length} items, {catalog.missions.Length} missions");
        }

        public const string IconDir = "Assets/_Project/Art/Items/";

        /// <summary>Icon file for an item or made thing: "Wire cutters" → Art/Items/wire-cutters.png.</summary>
        public static string IconPath(string name) => IconDir + name.ToLowerInvariant().Replace(' ', '-') + ".png";

        /// <summary>Gives every item, and every thing a mission step makes, its icon from Art/Items (if it has one).</summary>
        static void AssignIcons(MissionCatalog catalog)
        {
            foreach (var item in catalog.items)
            {
                item.icon = ImportIcon(IconPath(item.displayName));
                EditorUtility.SetDirty(item);
            }
            catalog.madeThings = catalog.missions
                .SelectMany(m => m.steps).Select(s => s.produces).Where(p => !string.IsNullOrEmpty(p)).Distinct()
                .Select(p => new MissionCatalog.MadeThing { name = p, icon = ImportIcon(IconPath(p)) }).ToArray();
        }

        static Sprite ImportIcon(string path)
        {
            if (!File.Exists(path)) return null;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;   // drawn small on the HUD
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static T[] LoadAll<T>(string dir) where T : Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { dir.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<T>).ToArray();

        static void EnsurePlayerComponents()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            bool changed = false;
            if (root.GetComponent<PlayerMission>() == null) { root.AddComponent<PlayerMission>(); changed = true; }
            if (root.GetComponent<PlayerInteract>() == null) { root.AddComponent<PlayerInteract>(); changed = true; }
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
