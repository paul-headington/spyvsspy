# Spy (working title)

Top-down 2D online social-deduction game. See [docs/PLAN.md](docs/PLAN.md) for the full plan.

## Requirements

- **Unity 6000.6.11f1** (install via Unity Hub; add Android / Windows IL2CPP modules for device builds)
- Git + **Git LFS** (`git lfs install` once per machine)

## Getting started

1. Clone the repo (LFS files download automatically).
2. Open the folder in Unity Hub → *Add project from disk*.
3. Open `Assets/_Project/Scenes/Bootstrap.unity`.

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
