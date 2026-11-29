# Project Plan — "Spy" (working title)

A top-down 2D online multiplayer spy game. Every player is a spy hidden among a crowd of city NPCs. Each spy gets a
secret mission and races to find the items it needs (hidden around a city and inside its buildings), then delivers them to
complete the mission. Spies can't hurt each other directly, but they booby-trap the city to slow their rivals down.

> **Originality:** the friendly 2D look and social, drop-in multiplayer are the inspiration, not any one game's rules,
> characters or art. The "spies hunt items and booby-trap each other" premise also recalls the classic *Spy vs. Spy*,
> so the public name, characters and art style must stay clearly our own (the `spyvsspy` repo name is fine internally).

---

## 1. Decisions so far

| Decision | Choice |
|---|---|
| Engine / networking | Unity 6, URP 2D, Netcode for GameObjects, Relay + Lobby (unchanged from M0/M1) |
| Target devices | PC (Steam) + Android/iOS, crossplay |
| Players per match | 4–8 spies (10 max), plus an NPC crowd |
| Hosting | Player-hosted via Relay; host is authoritative |
| Win condition | First spy to deliver all their mission items to their drop point |
| Player vs player | No direct attacks. Only traps, which stun, slow or "kill" (comic death → respawn) |
| Mission items | Missions **overlap**: some items are wanted by several spies, so they're contested |
| Trap "death" penalty | Respawn at your safehouse; **carried (undelivered) items drop where you died**, grabbable by anyone |
| NPCs | Spies **blend in**: players look like townsfolk, so you must work out which pedestrians are real spies |
| Buildings | Enterable; the interior "sub-map" loads behind a fade transition |

---

## 2. Game design

### Pillars
1. **Hide in plain sight.** You look like any pedestrian. Searching, sprinting or trapping gives you away.
2. **Every match is a different heist.** Random missions, random item locations, contested items.
3. **Mischief, not murder.** Traps are slapstick setbacks; nobody is ever knocked out of the match.
4. **Short and readable.** 10–15 minute matches, clear goals, flat bold 2D art.

### Match flow
```
Lobby ─► Briefing ─► Hunt ─────────────────────────────► Results ─► Lobby
         (secret      search · collect · trap · deliver
          mission)    first spy to complete their mission wins
                      (time limit → most items delivered wins)
```

### Missions
- Each spy is secretly given one **mission** at the start: four items to find, then **steps** that use them, ending in a
  getaway. E.g. *Big Bang*: Dynamite, Detonator, Timer, Wire cutters → wire up the bomb → plant it at the Museum vault
  (the bang is heard city-wide) → get away. Eight missions so far: The Long Shot, Big Bang, Safe Cracker, Cat Burglar,
  The Switch, Wiretap, Blackout, Getaway (see the README for the full table).
- Steps happen at public **mission sites** and take a few seconds in plain view, so a spy at work gives themselves
  away. Some steps change the world for everyone: the vault blows, the Townhouse lock stays picked, the city goes
  dark. Some can only be done when the world allows: the sniper's shot only while the VIP is in the plaza.
- A mission that can no longer be finished **fails**, and the spy gets **new orders**: a different mission (one they
  haven't failed, ideally one no rival has), from its first step. The host checks every second for a step still to
  come that needs a world event that's over and can't recur (the lights come back on before the *Blackout* spy slips
  away), or a made thing the spy no longer has. Missing items are re-hidden rather than failing anyone.
- Missions draw from a shared **item pool** (12–16 item types). Each mission needs ~4 items, and missions are generated so
  that every spy shares 1–2 items with at least one rival. Those items are **contested**.
- Your mission, item list and drop point are known **only to you** (sent privately by the host).
- **Delivering** an item to your drop point banks it permanently. Carried items are at risk until delivered.
- **Contested items** spawn fewer copies than there are spies needing them. A new copy respawns somewhere else a while
  after one is delivered, so nobody is ever locked out of winning.

### Searching
- Items are hidden in **hiding spots** (desks, bins, lockers, car boots, crates), both outside and in building interiors.
- Searching is a short **rummage mini-game**, and other players can see you doing it, which gives you away.
- Every mission step is a mini-game that suits it (lockpick, safe dial, wiring, assembly, steady hand, slipping away).
  Mistakes cost time, never the action. The host decides when the action may finish (a minimum time, still in place,
  still carrying what it needs); the client only says when you've finished playing.
- Hiding-spot contents live only on the host. A client learns what's inside only by searching it.

### Traps (gadgets)
- Traps come from **gadgets** found in hiding spots, alongside mission items. As many gadgets are hidden at once as
  there are spies in the match; each one picked up is replaced by a new random gadget elsewhere after 30 seconds.
- A spy carries **one gadget at a time** (finding another swaps them: yours goes back in the spot) and presses **G** to
  set it. Setting a trap takes a few seconds and shows *up to something…* overhead, like a mission step.
- Fifteen gadgets (`Scripts/Gadgets/Gadgets.cs`, art in `Resources/Gadgets`, contact sheet `docs/gadget-art.png`):
  | Gadget | Placed | What it does |
  |---|---|---|
  | **Tripwire spool** | At your feet | Flat on your face, stunned 3 s |
  | **Banana crate** | At your feet | Skid along the way you were going, then sit dazed |
  | **Bear-hug net** | At your feet | Tangled 4 s; mashing Use gets you out sooner |
  | **Wind-up mice** | At your feet | Hopping about in panic, can't use anything |
  | **Glue pot** | At your feet | Stuck to a crawl (30% speed), no running, 6 s |
  | **Oil can** | At your feet | Sliding about like on ice, 5 s |
  | **Itching powder** | Rigs a hiding spot | Whoever searches it scratches wildly: slow and conspicuous |
  | **Stink bomb** | At your feet | Slowed, with a green cloud following you, 8 s |
  | **Jack-in-the-box** | Rigs a hiding spot | Comic death: punched across the street |
  | **Fake parcel** | A lure on the ground | Looks exactly like a dropped parcel of loot; picking it up: comic death |
  | **Piano rope** | By a doorway (slow to set) | Comic death: squashed flat |
  | **Exploding cigar** | Rigs a hiding spot | A lit cigar: get 3 tiles clear in 3 s or it's a comic death |
  | **Magnifying glass** | Used with G | Shows every rival trap within 7 tiles for 10 s |
  | **Defusing kit** | Carried | Senses traps within 2 tiles; disarm one (E) and it becomes your gadget |
  | **Spare umbrella** | Carried | Takes the next trap that would get you |
- Placed traps are **invisible to everyone except their owner**. The host doesn't send them to other clients, so a
  hacked client can't reveal them. You can pack your own trap back up (E) if your hands are free.
- **"Death":** a slapstick pose (punched, sooty, flattened) for 2.5 seconds, everything you carry drops in a parcel
  where you fell (anyone can open it and take what they need; unclaimed items go back into hiding after 90 seconds),
  then you're back at your **safehouse** (your spawn point). Things you've made stay with you.
- Traps never spring on their owner or on NPCs (so a trap can't be revealed by watching a pedestrian).
- Traps can't be set within 3 tiles of a drop point or safehouse, or within 1.5 tiles of another trap. Untouched traps
  fall apart after 4 minutes.
- **Alleys are trap territory by design.** They're deliberately tight (2.4 tiles, three player widths, with props
  narrowing the lane further), so a trap in an alley is hard to dodge. That makes alleys risky shortcuts between
  streets; every block can be walked around by road, and the magnifying glass and defusing kit are the counters.

### Blending in
- Players and NPCs share one **appearance pool** (body + outfit + hat + colour). Each spy gets a random townsperson look.
- **No floating name tags** in the world. Names appear only in the lobby, scoreboard and results.
- **Walk** at NPC speed to blend in, or **sprint** to move faster and stand out.
- **Disguise shops** (inside some buildings) let you change outfit to shake off someone following you.
- Possible later: a gadget that briefly marks nearby real spies, at a cost.

### The city
- One handcrafted city map: streets, plazas, a park, docks. Roughly 4–6× the area of the M1 greybox, or more.
- **One world scale, one projection:** all building art is painted over block-out templates in a parallel top-down
  projection, at 96 px per tile, so walls are square to the grid and storeys line up (shop ground floor 3.6 tiles,
  upper storeys 3 tiles, roofs 2.5). Buildings stand on imagined footprints: each block has three rows (street front, middle,
  back) of whole buildings; the back row's roofs overhang the road to the north (faded when a player is beneath),
  so blocks are completely built up, buildings read as narrow terraces, and alleys always meet complete buildings.
- **Packed city blocks:** each block is a terrace of buildings facing the street with one or two alleys through it.
  Every lot is solid for the block's full depth (building plus back yard), so nobody can hide behind scenery; alleys
  are the cut-throughs and are dressed with dumpsters, rubbish, boxes, cats and overhead washing lines. Y-sorting and
  a see-through fade are in place (M2). Apply the fade to trees and other tall props as their art arrives.
- **Building art** (M2, Scenario): flat-roof cartoon style, 3 enterable buildings with centred lit doors and 6 shop
  designs with off-centre closed doors, so enterable buildings read at a glance.
- **8–12 enterable buildings** (shops, offices, a lab, a museum…), each with 1–4 interior rooms.
- **Safehouses:** each spy's respawn point and trap-kit refill.
- **Drop points:** fixed landmark locations, assigned to missions per match.

---

## 3. Technical design

### Buildings and "sub-maps"
Netcode loads scenes for all players together, so per-player scene loading doesn't fit. Instead:

- Each building's **interior lives in the same Game scene**, placed off to the side of the city in an "interiors" area.
- **Doors are portals.** Entering fades the screen out, the host teleports you to the interior entrance, and the camera
  switches to that interior's bounds before fading back in. To the player it feels like a separate map loading.
- Every player, NPC, item and trap has an **Area** (City, or a specific interior). The host only sends each client the
  objects in that client's current area (Netcode network visibility). That gives:
  - **Bandwidth:** you only receive what's near you, which is what keeps a large NPC crowd affordable.
  - **Anti-cheat:** a hacked client can't see what's happening inside a building it isn't in.

### What the host keeps secret

| Information | Who receives it |
|---|---|
| Your mission, item list and drop point | You only (targeted RPC) |
| Hiding-spot contents | Nobody, until searched; then only the searcher |
| Placed traps | Their owner only |
| Objects in other areas | Nobody outside that area |
| Mission progress | You only, plus an anonymous "a spy has delivered 3/4" alert to everyone for tension (to decide) |

### Authority
- The host validates every action: searching (range, minimum duration, mini-game finished), pickups, deliveries, trap placement (charges, spacing
  rules) and trap triggers.
- Movement stays owner-authoritative with host speed checks (sprint speed included). Speed checks were planned for M2;
  they now arrive with M4.

### NPCs
- Simulated on the host, using simple behaviours: walk a waypoint graph, visit building doors, idle, browse shops.
- Pathing: A* on a coarse grid built from the city tilemap, plus a waypoint graph for routes.
- Synced at a reduced rate (around 10 updates/sec with interpolation) and only to clients in the same area.
- Budget: start with 30–40 NPCs and measure on a low-end Android phone before going higher.

### Data-driven content (ScriptableObjects)
`ItemDefinition`, `MissionDefinition`, `TrapDefinition`, `AppearancePart`, `BuildingDefinition`. New missions,
items and traps need no code changes.

### Reused from M1
Sessions (Relay + Lobby), anonymous sign-in, the Bootstrap → MainMenu → Game flow, owner-authoritative movement, the
spawner, and the test harness all carry over. The M2 social-deduction prototype was set aside; its general patterns (a
host-owned phase state machine, targeted RPCs for secret info, host-ordered teleports) will be rebuilt for this design.

---

## 4. Code layout

```
Assets/_Project/
  Scripts/
    Core/          GameManager (match phases), MatchSettings, Bootstrap, GameInfo
    Networking/    Sessions, PlayerSpawner, AreaVisibility (interest management)
    Player/        PlayerController (walk/sprint), PlayerIdentity, PlayerState (stun/death/respawn), Inventory
    Missions/      MissionDefinition, ItemDefinition, MissionGenerator, MissionTracker, DropPoint
    Items/         HidingSpot, ItemPickup, ItemSpawner (contested copies, respawn)
    Traps/         TrapDefinition, TrapKit, PlacedTrap, TrapEffects
    NPC/           NpcAgent, NpcSpawner, Pathing (grid A*), WaypointGraph
    Map/           Area, Door/Portal, Building, Safehouse, CameraBounds
    Appearance/    AppearancePart, Outfit, DisguiseShop
    UI/            HUD, MissionPanel, Inventory, Menus, Results
    Audio/
  Art/  Audio/  Prefabs/  Scenes/  ScriptableObjects/{Items,Missions,Traps,Appearance}
```

---

## 5. Milestones

| # | Milestone | Content | Est. (solo) |
|---|---|---|---|
| M0 | ✅ **Setup** | Unity 6 project, URP 2D, packages, Git/LFS, CI | done |
| M1 | ✅ **Net prototype** | Relay + Lobby by code, synced movement, names/colours, greybox | done |
| M2 | ✅ **City & buildings** | Tilemap greybox city, 3 enterable buildings, door portals + fade, Area system, area-based network visibility, camera bounds | 3–4 wk |
| M3 | **Missions & items** | Item/mission data, secret mission assignment, hiding spots + timed search, inventory, contested copies + respawn, drop-point delivery, win + time-limit tiebreak, match flow (lobby → briefing → hunt → results). *Done in greybox: 8 missions with steps (prepare → job → getaway), 4 items each, 25 item types, mission sites, a locked Townhouse, public world events (VIP visits, vault explosion, blackout), an on-screen inventory, a city map (M) marking you, your next step and your item hints with your mission papers in an open briefcase beside it, a room menu that tucks away to an icon (Tab), and mini-games for searching and every mission step (7 games). Next: playtest with several players, a proper briefing/results UI, and an anonymous "a spy is on their last step" alert* | 3–4 wk |
| M4 | **Traps & respawn** | Gadgets found in hiding spots, 12 trap types + 3 counter-gadgets, placement rules, owner-only visibility, stun/slow/"death", item drop on death, safehouse respawn, sprint + host speed checks. *Done in greybox: all 15 gadgets with art, code-driven slapstick poses and effect sprites. Next: playtest with several players, sounds, host speed checks* | 3 wk |
| M5 | **NPCs & blending in** | NPC crowd (waypoints + grid A*, enter/exit buildings), shared appearance pool (*started: 7 chibi townsfolk looks with front/side/back views shared by players and NPCs; 20 host-simulated pedestrians walking a generated pavement route graph with A*, lanes, spacing and window-shopping stops. Spies now walk at pedestrian pace (3 tiles/s) and can run (5.5). Next: entering buildings, reduced sync rate*), players disguised as townsfolk, no world name tags, disguise shop | 3–4 wk |
| M6 | **First playable** | Playtests with 4–8 players (PC + Android), balance (map size, items, charges, timers), quick-chat / text chat, NPC performance budget | 2–3 wk |
| M7 | **Art pass** | Character rig + outfit layers, city tileset, interiors, comic trap/death animations, UI skin, audio | 5–7 wk |
| M8 | **Platform polish** | Mobile controls, UI scaling, low-end Android performance, iOS build | 3 wk |
| M9 | **Online features** | Public lobbies / quick-join, reconnect, report/kick, filters | 2–3 wk |
| M10 | **Closed beta** | Steam Playtest + TestFlight / Play testing, analytics, crash reporting | 3–4 wk |
| M11 | **Launch** | Store pages, age ratings, privacy policy, launch build | 2 wk |
| Post | **Live** | Proximity voice (Vivox), more missions/items/traps, second city, cosmetics, dedicated servers if needed | ongoing |

**Rough total to launch:** ~9–11 months solo, ~5–6 months with 2–3 people. That's longer than the original plan,
because of the NPCs, the larger map and the interiors.

---

## 6. Risks and mitigations

| Risk | Mitigation |
|---|---|
| NPC crowd costs too much bandwidth/CPU on mobile | Area-based visibility, reduced sync rate, NPC cap scales with device; measure in M5 |
| Blending broken by giveaways (labels, colours, movement patterns) | Shared appearance pool, no world labels, NPC behaviours that mimic searching/idling |
| A spy gets locked out of an item | Contested items respawn after delivery; time-limit tiebreak |
| Trap spam / griefing | Limited charges, spacing rules, no traps near safehouses/drop points, short effects |
| Map feels empty with 4 players or crowded with 8 | Scale active hiding spots and item copies with player count; test both in M6 |
| Information leaks via a hacked client | Missions, container contents, traps and other areas never sent to clients that shouldn't know |
| Host leaves mid-match | Return everyone to the menu in v1; dedicated servers later |
| Too close to an existing game | Own name, characters, art style; city + NPC blending + secret overlapping missions as the identity |

---

## 7. Open questions (decide by M3/M6)

1. Match length and the time-limit tiebreak (most delivered items? then most carried?).
2. Should other spies get an anonymous progress alert ("a spy has delivered 3/4")?
3. Proximity voice chat at launch, or text/quick-chat only?
4. How many trap charges, and how do they recharge?
5. Can you see which building another spy entered (door animation), or is that hidden?
6. Working title / final name.
