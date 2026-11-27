# Project Plan — "Spy" (working title)

A top-down 2D online social-deduction game: a crew completes tasks around a map while hidden saboteurs try to eliminate them without being found. Meetings and voting decide who gets ejected.

> **Originality rule:** same genre and camera layout as other social-deduction games, but our own characters, art style, maps, name, UI and at least one signature mechanic (see §2). This is required for app-store approval and for standing out.

---

## 1. Assumptions (change these if wrong)

| Decision | Assumed default | Why it matters |
|---|---|---|
| Target devices | **PC (Steam) + Android/iOS, full crossplay** | Drives controls, UI scaling and performance budget |
| Players per match | 4–10 | Drives network bandwidth and map size |
| Hosting model | **Player-hosted via Unity Relay** at launch; dedicated servers later if needed | Near-zero server cost at launch |
| Voice chat | Text chat at launch, Vivox voice as a later milestone | Voice adds moderation and age-rating work |
| Team | Solo or 2–3 people | Drives scope and milestone length |
| Monetisation | Paid on PC / free + cosmetics on mobile (to decide) | Affects IAP and ads integration |

---

## 2. Game design pillars

1. **Readable at a glance.** Flat, bold, cartoon 2D art; every player is recognisable by colour and silhouette.
2. **Short rounds.** 8–15 minute matches; join a game in under 30 seconds.
3. **Social first.** Meetings and discussion are the core loop; tasks give players a reason to split up.
4. **Signature twist (to decide).** Ideas that fit a "spy" theme:
   - **Disguises:** saboteurs can briefly copy another player's appearance.
   - **Intel drops:** crew can find partial clues (e.g. "a saboteur was in the Lab") that are sometimes forged.
   - **Double agents:** a third role that wins only if it survives to the end undetected by both sides.

### Core loop
Lobby → role reveal → free roam (tasks / sabotage / eliminations) → body report or emergency meeting → discussion + vote → ejection → repeat until a win condition.

### Win conditions
- **Crew:** all tasks complete, or all saboteurs ejected.
- **Saboteurs:** saboteurs ≥ crew, or a critical sabotage timer runs out.

---

## 3. Tech stack

| Area | Choice |
|---|---|
| Engine | **Unity 6 LTS** (latest patch), 2D template with **URP** |
| Language | C# |
| Networking | **Netcode for GameObjects (NGO)**, host-authoritative (client-hosted) topology |
| Connectivity | **Unity Relay** (NAT traversal, no port forwarding) |
| Rooms / codes | **Unity Lobby** (private codes + public quick-join) |
| Auth | **Unity Authentication** (anonymous → link to Steam / Google / Apple later) |
| Voice (later) | **Vivox** with proximity channels during roam, global channel during meetings |
| Input | Unity **Input System** (keyboard/mouse, gamepad, virtual joystick on mobile) |
| UI | **UI Toolkit** for menus; uGUI for in-world UI if needed |
| Art | 2D sprites + **2D Animation** (bone rigging) + **Tilemaps** + **2D Lights** for the vision cone |
| Pathing (bots/tests) | A* on the tilemap or AI Navigation 2D |
| Source control | Git + **Git LFS** (or Unity Version Control) |
| CI builds | GitHub Actions + GameCI, or Unity Build Automation |
| Analytics / crash | Unity Analytics + Cloud Diagnostics |

---

## 4. Networking architecture

```
 Player A (Host = server + client) ──┐
                                     ├── Unity Relay ── Player B, C, D … (clients)
 Unity Lobby (room code, settings) ──┘
```

**Key rules:**

- **The host is the authority** for roles, kills, task progress, votes, cooldowns and win checks. Clients only send *requests* (`RequestKillServerRpc`, `CastVoteServerRpc`).
- **Hidden information stays hidden.** Never put a player's role in a `NetworkVariable` that syncs to everyone. Send roles with **targeted RPCs** (`ClientRpcParams` / `RpcTarget.Single`) so a modified client can't read who the saboteurs are.
- **Vision is server-filtered where it matters.** Use NGO *network visibility* (`CheckObjectVisibility`) to stop sending positions of players outside your view during roam, so wall-hacks don't work. Re-enable visibility during meetings.
- **Movement:** client-authoritative movement with server sanity checks (max speed, no walking through walls), smoothed with interpolation. That's simple and feels responsive on mobile connections.
- **Host migration:** not in v1. If the host leaves, return everyone to the lobby. Revisit with dedicated servers.
- **Later upgrade path:** the same NGO code can run as a dedicated server build (headless Linux) on a hosting provider (e.g. Edgegap or similar) if cheating or host-quitting becomes a problem.

---

## 5. Core systems (code modules)

```
Assets/_Project/
  Scripts/
    Core/          GameManager, GameState machine, Settings, Bootstrap
    Networking/    ConnectionManager, RelayService, LobbyService, Auth
    Player/        PlayerController, PlayerVisuals, PlayerRole, Inventory
    Roles/         RoleDefinition (ScriptableObject), Crew, Saboteur, DoubleAgent
    Tasks/         TaskDefinition (SO), TaskStation, minigames/
    Sabotage/      SabotageDefinition (SO), Doors, Lights, Reactor-style timer
    Meetings/      MeetingManager, Voting, Chat
    Vision/        FieldOfView (2D light + mask), NetworkVisibility
    Map/           Vents/Shortcuts, Rooms, Spawn points, Minimap
    UI/            HUD, Menus, Lobby, Results
    Audio/         AudioManager, mixer groups
  Art/  Audio/  Prefabs/  Scenes/  ScriptableObjects/
```

Data-driven: roles, tasks, sabotages and maps are **ScriptableObjects** so new content doesn't need new code.

**Game state machine (host-owned):**
`Lobby → Starting → RoleReveal → Roaming ⇄ Meeting → Ejection → GameOver`

---

## 6. Art & audio scope (level of polish)

- **Characters:** 1 base body rig, 12+ colour palettes, hats/outfits as separate sprite layers (also the cosmetics system).
- **Animations:** idle, walk, task-use, death, ghost float, ejection.
- **Map 1:** ~12 rooms, hallways, 2–3 shortcut networks (our version of vents), 1 security/camera room.
- **Tasks:** 10–15 short minigames (5–20 seconds each): wires, sliders, scans, codes, uploads, etc.
- **Lighting:** 2D shadow-casting light for the player's view radius; reduced radius on a lights sabotage.
- **Audio:** ~40 SFX, 3 music cues (lobby, roam ambience, meeting), stingers for kill/report/eject.
- **Sources:** commission or self-made art; check every asset's licence before shipping.

---

## 7. Milestones

| # | Milestone | Content | Est. (solo / small team) |
|---|---|---|---|
| M0 | **Setup** | Unity 6 project, URP 2D, Git + LFS, folder structure, CI build, Unity Gaming Services project linked | 1 wk |
| M1 | **Net prototype** | Relay + Lobby join by code, 2–10 players moving on a greybox map, name/colour sync | 2–3 wk |
| M2 | **Core loop (greybox)** | Role assignment (hidden), kill + cooldown, body report, meeting, voting, ejection, win checks | 3–4 wk |
| M3 | **Tasks & sabotage** | Task framework + 5 minigames, task bar, 2 sabotages, shortcuts, vision radius | 3–4 wk |
| M4 | **First playable** | Playtest with friends on PC + Android. Fix desync, tune timings, add text chat | 2 wk |
| M5 | **Art pass** | Final character rig, Map 1 art, UI skin, audio, lighting | 4–6 wk |
| M6 | **Signature mechanic** | Implement and playtest the twist from §2 | 2–3 wk |
| M7 | **Platform polish** | Mobile controls, UI scaling, performance on low-end Android, iOS build, settings menu | 3 wk |
| M8 | **Online features** | Public lobbies / quick-join, reconnect handling, reporting/kick, profanity filter | 2–3 wk |
| M9 | **Closed beta** | Steam Playtest + TestFlight / Play internal testing; analytics and crash reporting | 3–4 wk |
| M10 | **Launch** | Store pages, age ratings (IARC), privacy policy, launch build | 2 wk |
| Post | **Live** | Vivox voice, cosmetics/IAP, Map 2, new roles, dedicated servers if needed | ongoing |

**Rough total to launch:** ~7–9 months solo, ~4–5 months with 2–3 people.

---

## 8. Risks & mitigations

| Risk | Mitigation |
|---|---|
| Cheating (role reveal, wall-hack) | Targeted RPCs, network visibility, server-validated actions (§4) |
| Host leaves mid-game | Clean return to lobby in v1; dedicated servers later |
| Toxic chat / voice | Profanity filter, mute, report/kick, quick-chat option for younger players |
| Too few players to fill lobbies at launch | Private room codes first (friends groups), bots for testing, crossplay |
| Looks like a clone | Distinct art direction + signature mechanic decided by M2 |
| Mobile performance | Sprite atlases, limit 2D light count, profile on a low-end device from M4 |
| Relay / service costs | Unity Gaming Services free tier covers early scale; monitor in dashboard |

---

## 9. Immediate next steps

1. Confirm the assumptions in §1.
2. Choose a working name and the signature mechanic (§2).
3. Install **Unity Hub → Unity 6 LTS** with Android, iOS (on Mac) and Windows build support.
4. Create a **Unity Cloud** project and enable Relay, Lobby and Authentication.
5. Start **M0**: create the project in this folder, set up Git + LFS, and add the folder structure from §5.
