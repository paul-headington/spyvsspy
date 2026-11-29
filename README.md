# Spy (working title)

Top-down 2D online multiplayer spy game: every player is a spy hidden among a city crowd, racing to complete a secret
mission while booby-trapping rivals. See [docs/PLAN.md](docs/PLAN.md) for the full design and milestones.

## Requirements

- **Unity 6000.6.11f1** (install via Unity Hub; add Android / Windows IL2CPP modules for device builds)
- Git + **Git LFS** (`git lfs install` once per machine)

## Getting started

1. Clone the repo (LFS files download automatically).
2. Open the folder in Unity Hub → *Add project from disk*.
3. Open `Assets/_Project/Scenes/Bootstrap.unity`.

## Playing the prototype (M3: missions & items)

Pressing Play always starts from the Bootstrap scene (toggle: **Spy → Play From Bootstrap**).
Bootstrap signs in to Unity services, then shows the main menu.

**Test with several players on one PC:**

1. *Window → Multiplayer → Multiplayer Play Mode*, enable 1–3 virtual players.
2. Press Play. In the main editor click **Host game**, then note the room code (top-left).
3. In each virtual player window enter the code and click **Join**.
4. Move with WASD / arrows / gamepad stick. You walk at pedestrian pace, so you blend in; hold **Shift** (gamepad: left
   trigger or stick click) to run, which is much faster and makes you stand out. Walk up to a brown building's door and press **E** (or click the prompt) to enter.
5. The host clicks **Start match** (top-left). The room menu then shrinks to a ☰ icon in the top-left; press **Tab**
   (gamepad: Start) or click it to open it again. Everyone gets a secret mission: four items to find, with a hint for
   each ("inside the Café", "an alley (north, far west)"), and the steps that use them. The full mission is in your
   briefcase on the map page (**M**); the top-right just reminds you of the next step.
6. After the briefing the hunt starts. Stand by a dumpster, bin, counter, desk or display case and press **E** to
   search it: a **rummage** mini-game opens (lift whatever twitches with the arrows and **E**). Everyone nearby sees
   *searching…* over your head the whole time.
7. Once you carry what a step needs, go to its place (a red marker with the step's name appears over it) and press
   **E**. Each step is a **mini-game** that suits it, and others see you *up to something…* while you play. Some can be
   done anywhere (assembling the rifle, wiring the bomb). Every mission ends with a getaway, usually at your drop point.
   If your mission can no longer be finished, it fails and you're given **new orders**: a different mission (one you
   haven't failed, ideally one no rival has), from its first step, keeping anything you carry that it uses. The host
   checks every second: a step still to come that needs a world event that's over for good (the lights came back on
   before you got away in the dark; during a blackout the HUD counts down to the lights coming back, red for the
   last 10 seconds), or something you made that you no longer have. A missing item never fails you:
   if no copy is left anywhere, a fresh one is hidden.
8. First spy to complete their mission wins; when the 12-minute timer runs out, whoever is furthest through their
   mission wins. Results show for 15 seconds, then it's back to the lobby.

**Mini-games** replace the old progress bars for searches and mission steps. The arrows (or WASD, d-pad, stick) play
the game instead of walking, **E** / Space / gamepad A acts, and **Esc** gives up. Mistakes never fail you; they cost a
moment's fumble.

| Game | Used for | How it plays |
|---|---|---|
| Rummage | Searching any hiding spot | A 3×3 heap of clutter: lift the things that twitch; lifting junk makes a clatter |
| Lockpick | Pick the lock, Swap the files | A pick sweeps the keyway: press E as it crosses the green to set each pin |
| Safe dial | Crack the safe | Turn the dial with ← →, listen as the tumblers get louder, stop on each number |
| Wires | Wire up the bomb, Cut the power, the bugs, Splice in | Join each flashing wire to the terminal of the same colour |
| Assemble | Assemble the rifle, Forge the file, Get the car ready | Fit each part by pressing the arrows in the order shown |
| Steady hand | Take the shot, Lift the diamond, Plant the bomb | Your aim drifts: push against it to keep it on the mark |
| Slip away | Every getaway | Step (E) in time as the ring closes: nice and casual, don't rush |

Longer steps are bigger games (more pins, wires, numbers). A step can choose its game in its mission asset
(`game`, default *Auto*, which picks from the verb).

Your **inventory** sits in the bottom-right during a match: a slot for each item you carry and anything you've
made (the ledger, the diamond), each with its icon (`Art/Items`, contact sheet in `docs/item-icons.png`), with empty
**?** slots for items still to find. Items your next step uses are outlined
in yellow, and a new find pops in.

**Gadgets and traps:** searching can also turn up a gadget (one in play per spy). You carry one at a time, shown left
of your items; press **G** (gamepad: X) to set it. There are twelve traps (tripwire, banana peel, net, wind-up mice,
glue, oil, itching powder, stink bomb, jack-in-the-box, fake parcel, piano, exploding cigar) and three counters
(magnifying glass, defusing kit, spare umbrella). Only you see your own traps, and they never get you. Walk into a rival's
and you're stunned, slowed or comically "killed": you drop what you carry in a parcel anyone can open (**E**) and wake
up at your safehouse. Netted? Mash **E**. Full list in `docs/PLAN.md`.

Press **M** (gamepad: Select) at any time to open the **city map**, and M or Esc to close it. It's a fresh picture of
the city with no people on it, marked with you (blue), your next step (red), and a yellow pin for each item you still
need at the place its hint names. The hint only names a building or an alley, so the pin does too, never the exact
spot. Anything inside a building is pinned at its street door, and the four enterable buildings are labelled.
Beside the map is your open briefcase: the mission title and briefing on the paper clipped in the lid, and the items
(with hints and what you've found) and the steps on the dossier in the base.

Everyone is a chibi townsperson: the host deals each player one of seven looks (`Art/Characters`), the same pool
NPCs will use, so clothes never give a spy away. Your own player has a ring in your colour at its feet, drawn only on
your screen. Characters face the way they walk and bob along; searching or working makes them jiggle.

![Townsfolk at the game's scale](docs/characters-scale.png)

**Pedestrians:** 20 NPCs wander the city (`Npcs` in the Game scene sets the count). They're simulated on the host and
use the same townsfolk looks, so a spy walking normally blends in. Each one picks a destination on the route graph
(`NpcRoutes`: the pavement ring round every block, crossings between blocks, paths through the plaza and park), walks
the A* route at its own pace and in its own lane, keeps a little space from others, and stops for a moment, longer at
shop windows, longest in the plaza and park. They have no colliders, so they never block players, and clients only
receive the ones in their own area. Select `NpcRoutes` in the scene to see the graph (cyan paths, yellow windows, green
hangouts).

Players start in the central plaza. The **Café**, **Office** and **Museum** (the brown buildings) can be entered.
Players inside a building only see others in the same building, and vice versa.
Drop points are the coloured discs: by the plaza fountain, on the park lawn and at the two southern crossroads.
The fourth enterable building, the **Townhouse** (north row, east), is locked until a Safe Cracker picks it.

![Greybox city and interiors](docs/m2-city-map.png)

**Test across machines:** make a build (*File → Build Profiles*), host on one machine, join by code on another.
Relay handles the connection, so no port forwarding is needed.

Requires the project to be linked to Unity Cloud with **Relay** and **Lobby** enabled in the Unity Cloud dashboard.

### Editing the map

The city is generated by **Spy → Greybox → Rebuild City** (`Editor/GreyboxCityGenerator.cs`). Block size, road
width and alley width are constants at the top of that file; building sizes come from
`Art/Buildings/buildings.json`. Change them and rebuild. **Spy → Greybox → Save Map Snapshot** refreshes `docs/m2-city-map.png` and the block close-ups.

![One block close up](docs/m2-block-closeup.png)

**One world scale, one projection:** every building is drawn in the same parallel top-down projection (vertical walls,
flat roof rectangle above the facade, no vanishing point), so it sits square on the tile grid. All building art is
96 px per tile and storeys line up across the city: shop ground floors are 3.6 tiles, other storeys 3 tiles, roofs
2.5 tiles deep. Each building's footprint width and storeys are listed in `Art/Buildings/buildings.json`.

**Packed blocks, no hiding places:** each block's frontage holds the enterable building (if any) and shops shoulder to
shoulder, plus one or two alleys exactly **2.4 tiles** wide (`AlleyW`, three player widths). Shops are chosen so their
widths fill the frontage as closely as possible, never two identical ones side by side, and the street front is scaled
by a few percent at most to close the last gap. Each run of buildings has one exact box collider for the block's full
depth (`Block collision …` objects), so there's never walkable space hidden behind a building; the only ways through a
block are its alleys. Keep this when hand-editing.

**Footprints and the back row:** every building has an imagined footprint on the ground, and its picture stands on
the footprint's front (south) edge and rises from there, so each building overhangs the space north of it by its
facade height. A block is three rows of footprints, each a third of the block deep (`Rows`):

- **Street front** (south): shops and enterable buildings on the block's south edge.
- **Middle row**: **whole rear buildings** (`Art/Buildings/Rear`, 8 designs, mirrored at random) showing their upper
  storeys and roofs above the street front.
- **Back row**: 3-storey rear designs showing their top storey and roof above the middle row, with roofs that
  **overhang the road to the north** (capped at 5 tiles of the 6-tile road, `MaxNorthOverhang`).

In each row, buildings are packed edge to edge with the first and last lined up exactly with the run's ends, and each
row starts no further back than just behind the lowest roofline in front of it, so no ground shows between rows.

Alleys and block ends always meet the outlined side of a complete building, never a cut. The overhang is art only:
the road under it stays walkable, and the building fades when your player walks beneath it. Dark low roofs fill any
tiny glimpses, and a soft contact shadow runs along the foot of each alley wall; none of this adds collision.

**Alleys** are paved (a procedural sprite, since they aren't whole tiles wide) and dressed with narrow props from
`Art/Props`: a dumpster and rubbish against alternate walls, boxes and sometimes a cat, always leaving a lane a little
wider than a player (tests check every alley's width and walk it end to end). Washing lines hang between the
buildings on a higher sorting order, so they draw over players walking underneath.

Streets, the plaza, park and interiors are ordinary Tilemaps in `Scenes/Game.unity` (`World/Ground`, `World/Walls`),
so you can also hand-edit them with *Window → 2D → Tile Palette* (create a palette from `Art/Greybox/Tiles`). Tiles on
`Walls` block movement; buildings use box colliders. Rebuilding overwrites hand edits.

### Building art

Building sprites (`BuildingArt/…` in the scene) come from `Art/Buildings` (see `Art/Buildings/SOURCES.md` for the
Scenario prompts). The generator places them automatically:

- Each PNG is imported at the manifest's `templatePixelsPerTile` (96) with the pivot on the template's base line
  (16 px above the bottom of the canvas, centred), so its footprint is exactly `widthTiles` wide.
- Near-invisible haze (alpha < 12%) that AI transparent PNGs often contain is cleared from the file on import.
- **Y-sorting**: the 2D renderer sorts on the Y axis and players share sorting order 0 with buildings, so you're drawn
  in front of a building when south of it and behind it when north of it.
- **See-through**: `BuildingArt` fades a building to 40% if your player ever ends up behind it (a safety net, since
  lots are solid).
- Every third shop is mirrored, and the shop order shifts each lap, so neighbours vary.

**Adding or regenerating a building** (template-guided, see `Art/Buildings/SOURCES.md`):

1. Add an entry to `Art/Buildings/buildings.json` (art path, kind `shop`/`enterable`/`rear`, `widthTiles`,
   `storeys`, `shopGroundFloor`, `door`, prompt).
2. `./tools/make-building-templates.ps1 -Only <name>` draws its grey block-out in `tools/templates/`.
3. Generate the art over the template in Scenario (template as the only reference image, prompt from the manifest).
4. `./tools/measure-template-fit.ps1` checks it (IoU, edge drift, taper ≈ 0); then
   `./tools/normalise-building-art.ps1` snaps it onto the template and writes it into `Art/Buildings/`.
5. Rebuild the city. New alley props go in `Art/Props/` and are placed in `DressAlley`.

- **Areas** (`Areas/…` objects): one per region, with a bounds rectangle the camera stays inside. Interiors must not overlap the city.
- **Doors** (`Doors/…` objects): each door links to its partner and has an arrival offset where people coming through
  appear. Keep arrival points on walkable floor (a test checks this).
- **Spawn points** (`SpawnPoints/…`): where players appear when joining.

### Missions, items and hiding spots

Each mission has **exactly four items** and a few **steps** that use them, done in order:

| Mission | Items | Steps |
|---|---|---|
| The Long Shot | Rifle stock, Rifle barrel, Scope, Office uniform | Assemble the rifle (anywhere) → take the shot from the Office top-floor window, only while the VIP is in the plaza → get away |
| Big Bang | Dynamite, Detonator, Timer, Wire cutters | Wire up the bomb (anywhere) → plant it at the Museum vault (it blows 5 s later, announced to everyone) → get away |
| Safe Cracker | Lockpick, Stethoscope, Drill, Crowbar | Pick the Townhouse lock (it stays open for everyone) → crack the safe → get away with the ledger |
| Cat Burglar | Grappling hook, Glass cutter, Gloves, Crowbar | Lift the diamond in the Museum → get away with it |
| The Switch | Blank paper, Ink, Lockpick, Office uniform | Forge the file at the Office copier → swap it at the Office files → get away with the real one |
| Wiretap | Bugs, Toolkit, Radio, Wire cutters | Bug the Café, the Office and the Museum → splice in and transmit at the park's radio mast → get away |
| Blackout | Wire cutters, Gloves, Fuse, Torch | Cut the power at the substation (60 s of darkness for everyone) → get away while the lights are out |
| Getaway | Car keys, Fuel can, Fake plates, Toolkit | Get the car ready at the garage → drive out through the city gate |

Shared items (Office uniform, Lockpick, Crowbar, Gloves, Wire cutters, Toolkit) link all eight missions in a chain,
so the dealer (`MissionGenerator`) can always give every spy at least one rival.

**World events are public:** the VIP's visits to the plaza (first at 1:30 into the hunt, then every 3 minutes for a
minute; the HUD shows when), the vault blowing, the Townhouse lock, and the blackout (the screen goes dark except a
small pool of light around you, and you can't make out other players' names beyond it).

Items and missions are ScriptableObjects in `ScriptableObjects/Items` and `ScriptableObjects/Missions`, listed in
`ScriptableObjects/MissionCatalog.asset`. Step fields: kind (Prepare / Job / Extract), verb, site (a `MissionSite` key;
empty = anywhere, or your drop point for a getaway), items used (and whether they're used up), something an earlier step
made, something it makes, seconds, a world condition it needs and a world event it causes. To add content, create
assets (*Create → Spy → Item / Mission*) in those folders and run **Spy → Content → Rebuild Mission Catalog** (the city
rebuild does this too). Mission sites are placed by the city generator (`AddSite` / `InteriorSite`).
`MissionContentTests` checks every mission has four distinct items, that its steps use exactly those, and that nothing
is needed before it's made.

- **Copies:** an item only one spy needs gets one copy; a contested item gets one fewer copy than the spies needing it.
  When a contested copy is used up and a rival still needs it, a fresh copy is hidden 20 seconds later.
- **Hiding spots** (`HidingSpots/…`) are generated: the dumpster and bin in every alley, and counters, desks and
  display cases inside the Café, Office and Museum. Copies go to random empty spots, spread across areas.
- **Secrets:** spot contents, missions, drop points and inventories live only on the host (`MatchManager`). Each spy
  hears about their own share through owner-only RPCs on their own player (`PlayerMission`), so a modified client
  learns nothing about rivals or unsearched spots. Hints name the building or alley, never the exact spot.
- **Tuning** (on the `Match` object): briefing 8 s, hunt 12 min, search 2 s, results 15 s, respawn delay 20 s, VIP
  timetable, blackout length, bomb fuse, mini-games on/off and their 90 s give-up time. Step durations are on each
  mission's steps.
- **Mini-games** run on the playing client only (`Scripts/MiniGames/`). The host starts the action, sends the game and
  a seed, and finishes it when the client says it's done, but never sooner than half the search time or 30% of the
  step's time, and only if you're still in place with what you need.

### How it fits together

| Piece | Where |
|---|---|
| Services sign-in (anonymous) | `Scripts/Networking/ServicesBootstrap.cs` (Bootstrap scene) |
| Host / join by code / leave (Lobby + Relay) | `Scripts/Networking/SessionManager.cs` |
| Spawn players after their scene sync | `Scripts/Networking/PlayerSpawner.cs` (Game scene) |
| Movement (owner-authoritative NetworkTransform) | `Scripts/Player/PlayerController.cs`, `Prefabs/Player.prefab` |
| Name + colour (host-assigned) | `Scripts/Player/PlayerIdentity.cs` |
| Areas, doors, spawn points | `Scripts/Map/` |
| Using doors (host-validated, fade transition) | `Scripts/Player/PlayerTravel.cs`, `Scripts/UI/ScreenFader.cs` |
| Area-based network visibility (interest management) | `Scripts/Networking/AreaMember.cs`, `AreaVisibility.cs` |
| Camera follow, clamped to the current area | `Scripts/Core/CameraFollow.cs` |
| Match referee: dealing, hiding, searching, mission steps, world events, win (host only) | `Scripts/Missions/MatchManager.cs` (Game scene `Match`) |
| Mission data: items, missions, steps | `Scripts/Missions/ItemDefinition.cs`, `MissionDefinition.cs`, `MissionCatalog.cs` |
| Mission sites, public world state, locked doors | `Scripts/Missions/MissionSite.cs`, `Scripts/Core/WorldState.cs`, `Scripts/Map/Door.cs` |
| Mission dealing and copy counts (pure, unit tested) | `Scripts/Missions/MissionGenerator.cs` |
| Per-player private channel + "searching / up to something" tell | `Scripts/Missions/PlayerMission.cs` |
| Use key: your next step, nearest hiding spot or door | `Scripts/Player/PlayerInteract.cs` |
| Mini-games for searches and steps (pure logic + IMGUI panel) | `Scripts/MiniGames/MiniGame.cs`, `Games.cs`, `MiniGameRunner.cs` |
| Townsfolk looks, facing, walk bob, your own ring | `Scripts/Appearance/CharacterLibrary.cs`, `CharacterAppearance.cs`; art in `Art/Characters` (see its `SOURCES.md`) |
| Pedestrians: route graph + A*, behaviour, spawner (host only) | `Scripts/NPC/WaypointGraph.cs`, `NpcAgent.cs`, `NpcSpawner.cs`, `Prefabs/Npc.prefab` |
| Hiding spots, drop points | `Scripts/Items/HidingSpot.cs`, `Scripts/Missions/DropPoint.cs` |
| Prototype menus / HUD (IMGUI, replaced in the art pass) | `Scripts/UI/` |

## Stack

| Area | Package |
|---|---|
| Rendering | URP 2D renderer (`Assets/_Project/Settings/Rendering`) |
| Map | 2D Tilemap |
| Networking | Netcode for GameObjects |
| Relay / Lobby / Auth | Multiplayer Services, Authentication |
| Input | Input System (legacy input disabled) |
| Local multi-client testing | Multiplayer Play Mode (*Window → Multiplayer → Multiplayer Play Mode*) |

## Layout

```
Assets/_Project/
  Scripts/        Runtime code (Spy.Runtime assembly, namespace Spy.*)
  Tests/          EditMode / PlayMode tests
  Scenes/         Bootstrap, MainMenu, Game
  ScriptableObjects/  Items, Missions, Traps, Appearance (data-driven content, from M3)
  Art/ Audio/ Prefabs/ Input/ Settings/
```

## CI

`.github/workflows/build.yml` runs EditMode and PlayMode tests and builds Windows + Android with GameCI.
It needs the `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` repository secrets.
