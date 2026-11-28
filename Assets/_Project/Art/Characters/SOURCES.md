# Character art sources (chibi townsfolk)

Generated with **Scenario**, model **GPT Image 2.5 Sunburst** (`model_openai-gpt-image-2-5-sunburst`), `quality: high`,
`background: transparent`, 1536×1024 turnaround sheets (front, side facing right, back).

1. The base townsperson (`jacket`) was generated with the café building (`asset_oQQNHkuHTbHUDiQefZ9489qq`) as the
   style reference; see `tools/characters/concepts/SOURCES.md`.
2. Every other look used that turnaround as the **only** reference image, with a prompt asking for an identical sheet
   (layout, body, head size, pose, size and position) and changing only skin, hair and clothes.
3. `tools/cut-character-views.py` cuts each sheet into `front.png`, `side.png` and `back.png` on a 256×400 canvas at
   half scale, feet 8 px above the bottom and centred on the feet, clearing alpha < 32 haze. The Unity importer uses
   220 px per tile with the pivot on the feet, so a townsperson is about 1.7 tiles tall (doors are 2.2).

| Look | Scenario asset | Description |
|---|---|---|
| `jacket` | `asset_S5QhmpyTJdzRT5zpVYzJ7Kqf` | Brown hair, mustard jacket, grey trousers (the base) |
| `jumper` | `asset_X8LjNRz5hrhqAaGbUPCH4nAJ` | Ginger bob, freckles, green cable-knit jumper, jeans |
| `flatcap` | `asset_HETWgGGQEXs4bqXyou2rf4cp` | Flat cap, charcoal waistcoat, white shirt, brown trousers |
| `raincoat` | `asset_UBtQom4tZPHbxEPQKacQN89t` | Long dark hair, red hooded raincoat, black trousers |
| `trenchcoat` | `asset_Tr4iAicHGTZfWorRzC6aATtQ` | Grey fedora, beige trench coat (the classic spy look, as just another outfit) |
| `hoodie` | `asset_LbSMmWK6Ek5fPLtERwtLeusp` | Spiky blond hair, teal hoodie, grey joggers, white trainers |
| `cardigan` | `asset_R4JVpXG4PBHRCzAp58p1ZADw` | Grey bun, round glasses, lilac cardigan, navy trousers |

Source sheets are in `tools/characters/turnarounds/`. To add a look: generate a sheet the same way, save it there, run
the cut script, then **Spy → Content → Rebuild Character Library** (the city rebuild does this too).
