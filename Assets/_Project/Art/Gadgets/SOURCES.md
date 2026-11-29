# Gadget art

256×256 sprites (256 pixels per unit) loaded at runtime by name (`Gadgets.Sprite`), so they live in `Resources/Gadgets`.
Gadget icons are named after the gadget ("Bear-hug net" → `bear-hug-net.png`); `parcel.png` is the dropped parcel
(and the fake parcel's lure); `fx-*.png` are the trap effect sprites drawn on a trapped spy. The gadget content
builder (`Spy/Content/Rebuild Gadget Content`) sets the import settings. Contact sheet: `docs/gadget-art.png`.

Made with Scenario, GPT Image 2.5 Sunburst, 1536×1536 transparent, cut with `tools/cut-item-icons.py`.

| Sheet | Scenario asset | Sprites, in reading order |
|---|---|---|
| Gadgets (4×4) | `asset_RANxf1Nbd3Y72tVPD5E31qoD` | Tripwire spool, Banana crate, Bear-hug net, Wind-up mice, Glue pot, Oil can, Itching powder, Stink bomb, Jack-in-the-box, Fake parcel, Piano rope, Exploding cigar, Magnifying glass, Defusing kit, Spare umbrella, Parcel |
| Effects (3×3, `--grid=3`) | `asset_fLQEvvrwDzSpRcv2huU2bw91` | fx piano, fx boxing glove, fx poof, fx stink cloud, fx net, fx dazed stars, fx mouse, fx banana peel, fx glue |

Prompts described everything as toy-like props for a light-hearted, family-friendly cartoon game (plain descriptions of
weapons or explosives get refused by the model's safety filter).
