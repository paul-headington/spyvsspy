# Spy (working title)

Top-down 2D online social-deduction game. See [docs/PLAN.md](docs/PLAN.md) for the full plan.

## Requirements

- **Unity 6000.6.11f1** (install via Unity Hub; add Android / Windows IL2CPP modules for device builds)
- Git + **Git LFS** (`git lfs install` once per machine)

## Getting started

1. Clone the repo (LFS files download automatically).
2. Open the folder in Unity Hub → *Add project from disk*.
3. Open `Assets/_Project/Scenes/Bootstrap.unity`.

## Playing the prototype (M1)

Pressing Play always starts from the Bootstrap scene (toggle: **Spy → Play From Bootstrap**).
Bootstrap signs in to Unity services, then shows the main menu.

**Test with several players on one PC:**

1. *Window → Multiplayer → Multiplayer Play Mode*, enable 1–3 virtual players.
2. Press Play. In the main editor click **Host game**, then note the room code (top-left).
3. In each virtual player window enter the code and click **Join**.
4. Move with WASD / arrows / gamepad stick. Each player has a unique colour and name label.

**Test across machines:** make a build (*File → Build Profiles*), host on one machine, join by code on another.
Relay handles the connection, so no port forwarding is needed.

Requires the project to be linked to Unity Cloud with **Relay** and **Lobby** enabled in the Unity Cloud dashboard.

### How it fits together

| Piece | Where |
|---|---|
| Services sign-in (anonymous) | `Scripts/Networking/ServicesBootstrap.cs` (Bootstrap scene) |
| Host / join by code / leave (Lobby + Relay) | `Scripts/Networking/SessionManager.cs` |
| Spawn players after their scene sync | `Scripts/Networking/PlayerSpawner.cs` (Game scene) |
| Movement (owner-authoritative NetworkTransform) | `Scripts/Player/PlayerController.cs`, `Prefabs/Player.prefab` |
| Name + colour (host-assigned) | `Scripts/Player/PlayerIdentity.cs` |
| Greybox 3×3 room map (built at runtime) | `Scripts/Map/GreyboxMap.cs` |
| Prototype menus / HUD (IMGUI, replaced in M5) | `Scripts/UI/` |

## Stack

| Area | Package |
|---|---|
| Rendering | URP 2D renderer (`Assets/_Project/Settings/Rendering`) |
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
  ScriptableObjects/  Roles, Tasks, Sabotages, Maps (data-driven content)
  Art/ Audio/ Prefabs/ Input/ Settings/
```

## CI

`.github/workflows/build.yml` runs EditMode tests and builds Windows + Android with GameCI.
It needs the `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` repository secrets.
