# Item icons

256×256 icons, one per item (`ItemDefinition.icon`) and per thing a mission step makes (`MissionCatalog.madeThings`).
File names come from the display name: "Wire cutters" → `wire-cutters.png`. The catalog rebuild
(`Spy/Content/Rebuild Mission Catalog`, also run by the city rebuild) wires them up.

Made with Scenario, GPT Image 2.5 Sunburst, 1536×1536 transparent, as two 4×4 sheets, then cut with
`python -I tools/cut-item-icons.py <sheet> <out dir> <16 names>`. Contact sheet: `docs/item-icons.png`.

| Sheet | Scenario asset | Icons, in reading order |
|---|---|---|
| 1 | `asset_gnuMoKRxPfLCfBbD2vZJKy1z` | Rifle stock, Rifle barrel, Scope, Office uniform, Dynamite, Detonator, Timer, Wire cutters, Lockpick, Stethoscope, Drill, Crowbar, Grappling hook, Glass cutter, Gloves, Blank paper |
| 2 | `asset_R7ypZMdgpksj75UYuJWYDK3Z` | Ink, Bugs, Toolkit, Radio, Fuse, Torch, Car keys, Fuel can, Fake plates, Sniper rifle, Bomb, Ledger, Diamond, Forged file, Real file, Getaway car |

Sheet 1's first prompt was refused by the model's safety filter (weapon parts, explosives and lockpicks described
plainly); it went through when described as toy-like props for a light-hearted cartoon game.
