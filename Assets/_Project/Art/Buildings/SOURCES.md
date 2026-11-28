# Building art sources

## Method: template-guided generation

All 17 buildings are generated with **Scenario** (scenario.com), model **GPT Image 2.5 Sunburst**
(`model_openai-gpt-image-2-5-sunburst`), `quality: high`, `background: transparent`, painted over a grey block-out:

1. `buildings.json` (next to this file) lists every building: footprint `widthTiles`, `storeys`, shop ground floor,
   door position and prompt. It is the single source of truth; the city generator reads it too.
2. `tools/make-building-templates.ps1` draws a block-out per entry in `tools/templates/`: flat facade rectangle with
   faint storey lines, dark roof rectangle (2.5 tiles deep) above it, dark door box, thick outline, at 96 px per tile.
   Storeys are 3 tiles, a shop ground floor 3.6. Canvas sides are multiples of 16; the building is anchored
   bottom-centre with a 16 px margin.
3. The template is the **only** reference image (no style reference: a perspective style reference leaked its
   vanishing point into the result). Generation size = template canvas size.
4. `tools/measure-template-fit.ps1` checks IoU, edge drift and taper; `tools/normalise-building-art.ps1` stretches the
   image horizontally by a few percent at most and shifts it so the facade edges and base line land exactly on the
   template's, then writes the file here.

### Prompt template

> The image is a grey block-out template of a building. Repaint it as a finished game building.
>
> Keep the template's geometry exactly: the same outer silhouette, size and position on the canvas. The facade is a
> flat rectangle facing the viewer with perfectly vertical left and right edges. The roof is the flat rectangle directly
> above the facade, seen from above, with a pale parapet rim. Parallel projection: every vertical line is perfectly
> vertical and parallel, every horizontal line perfectly horizontal; no perspective, no vanishing point, no converging
> or tapering lines, no visible side walls.
>
> Building: **{prompt from buildings.json}**
>
> Style: flat bold cartoon like a cosy top-down city game, clean thick near-black outlines, simple cel shading with one
> shadow tone, warm slightly muted palette, readable at small size, no texture noise. No text, no letters, no logos.
> Transparent background: nothing outside the template's silhouette.
**Readability rule:** enterable buildings have a centred, lit, inviting door; shops and apartments a plain closed door
off to one side; rear buildings none.

### Assets

| File | Footprint | Scenario asset | Fit (IoU after normalising) |
|---|---|---|---|
| `Shops/bakery.png` | 5 × 2 st shop | `asset_c6GbPAWUyETtKRuXnJuYDJdh` | 0.992 |
| `Shops/bookshop.png` | 5 × 2 st shop | `asset_8jW32WrxMNN61XGTJGFonehQ` | 0.946 |
| `Shops/pharmacy.png` | 5 × 2 st shop | `asset_Y99JjX2MciYAa5g1xP5R6t7P` | 0.941 (small green smudge on roof) |
| `Shops/florist.png` | 5 × 2 st shop | `asset_8CZCpu9uHf9HTvgzXcMfL1LD` | 0.996 |
| `Shops/hardware.png` | 6 × 2 st shop | `asset_vtmb7Qi5HNrD36JHLvmYLts6` | 0.986 |
| `Shops/apartment.png` | 7 × 4 st | `asset_p1vGWvF5tuRExYtsyReJbHsD` | 0.964 (roof parapet slightly splayed) |
| `Enterable/cafe.png` | 7 × 1 st shop | `asset_oQQNHkuHTbHUDiQefZ9489qq` | 0.993 |
| `Enterable/office.png` | 14 × 3 st shop | `asset_cjmLAi4uLxYVkQ9Nc9NSd4Tq` | 0.970 |
| `Enterable/museum.png` | 12 × 2 st shop | `asset_LjUjUGHjKmFZugV1YqKpzXiV` | 0.976 (roof slightly splayed) |
| `Rear/rear-brick-tank.png` | 6 × 4 st | `asset_HJtagELJxsuwnMfbMGyTtNUb` | 0.987 |
| `Rear/rear-grey-ac.png` | 8 × 3 st | `asset_b8gGHmaimtakf2Ww7sZj7za9` | 0.998 |
| `Rear/rear-tan-chimneys.png` | 6 × 3 st | `asset_eRrqoiutw8YUE1mtvaosvvKi` | 0.969 |
| `Rear/rear-green-garden.png` | 8 × 3 st | `asset_kN8TgSXvvcmn3tJVBQaJsQtP` | 0.967 |
| `Rear/rear-cream-skylight.png` | 5 × 4 st | `asset_i64MPXn8VkoJCoTs66cNuNHt` | 0.998 |
| `Rear/rear-brown-dish.png` | 6 × 3 st | `asset_odYUowZ4B5jquUaz89wCBZnt` | 1.000 |
| `Rear/rear-blue-stairhut.png` | 8 × 4 st | `asset_RxEhtSzgu95LByMoSSVd1FWh` | 0.951 |
| `Rear/rear-red-pigeons.png` | 6 × 3 st | `asset_irUR4J1cTXYc8i527vhTRxLY` | 0.976 |

All facades have parallel sides (taper ≈ 0 on the facade; the few non-zero values come from rooftop parapets).

**Post-processing:** the city generator also clears near-transparent haze (alpha < 32/255) from these files on import.

### Earlier perspective set (retired)

The first set (café `asset_QhYxAaaQoGp2gAqrwxRtLoVj` as style reference for the rest) was drawn in one-point
perspective, so walls converged and didn't sit on the square grid; it also needed a hand-measured pixels-per-tile
per image. Those files are kept locally in `tools/legacy-art/` (git-ignored; re-downloadable by asset ID).
## Alley props (`Art/Props/`)

Same model and settings, same café style reference, prompt template with "Game prop" in place of "Game asset".

| File | Scenario asset | Size |
|---|---|---|
| `Props/dumpster.png` | `asset_ZGGUYcxzci4A2tyaUQq2U1VV` | 1024×768 |
| `Props/trash.png` | `asset_z44u4BgxnPCBEJ6gthvJFYhB` | 1024×768 |
| `Props/boxes.png` | `asset_tv4apvW3upQmyN9zMSnib9TY` | 1024×768 |
| `Props/cat.png` | `asset_jp3HXQ1rjDUegMJ8G3DQmUSr` | 768×768 |
| `Props/washing-line.png` | `asset_JQiNmGtBb1K5z2JckDeAuU5x` | 1536×512 (front view, rope runs edge to edge) |

## Prompt template

> Game asset in exactly the same art style, camera angle, outline weight, shading and colour palette as the reference
> image (a café). Do not copy the café's content. Subject: **{building description}**. **{door line}** Camera: top-down
> three-quarter view from the south, square-on, front wall parallel to the bottom edge of the image, flat roof seen from
> above with small rooftop details. Style: flat bold cartoon, clean thick dark outlines, simple cel shading with one
> shadow tone, warm slightly muted palette, readable at small size, no texture noise. No text, no letters, no logos, no
> brands. The building is centred and fills most of the frame width with even margins. Nothing else in the image: no
> ground, no street, no people, no cast shadow.

- **Enterable door line:** "One wide, inviting front door centred at the bottom of the facade, with a small lit lamp above it."
- **Non-enterable door line:** "Its ground-floor door is a plain closed door, set to one side, not centred and not inviting."
- Enterable buildings: 1024×1024. Narrow non-enterable buildings: 768×1024 ("taller than it is wide").

**Post-processing:** the city generator clears near-transparent haze (alpha < 32/255) from these files on import,
so they differ slightly from the Scenario originals.

**Readability rule:** players must be able to tell enterable buildings (centred, lit, inviting door) from scenery
(off-centre closed door) at a glance.
