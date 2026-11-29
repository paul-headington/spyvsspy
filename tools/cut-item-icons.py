"""Cuts a 4x4 icon sheet (from Scenario) into one 256x256 PNG per item.

    python -I tools/cut-item-icons.py [--grid=N] <sheet.png> <out dir> name1 name2 ... (N*N names; default N=4)

Names go in reading order; use "-" to skip a cell. Each icon is found as the blobs of solid pixels whose centre falls
in its cell (so an icon that pokes over a cell border stays whole), the soft glow around it is dropped, and it's
scaled to fit 256x256 with a small margin. Files are named like Art/Items expects: "Wire cutters" -> wire-cutters.png.
"""
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image

SIZE, MARGIN, SOLID = 256, 10, 110   # output size, margin, alpha counted as part of the icon (the glow is fainter)
STEP = 4                             # find blobs on a 1/4-scale mask


def blobs(mask):
    """Connected blobs of a boolean mask (4-connected) as lists of (y, x)."""
    seen = np.zeros_like(mask, dtype=bool)
    h, w = mask.shape
    for y0 in range(h):
        for x0 in range(w):
            if not mask[y0, x0] or seen[y0, x0]:
                continue
            seen[y0, x0] = True
            q, pts = deque([(y0, x0)]), []
            while q:
                y, x = q.popleft()
                pts.append((y, x))
                for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        q.append((ny, nx))
            yield pts


def main(sheet, out_dir, names, grid):
    GRID = grid
    im = Image.open(sheet).convert("RGBA")
    px = np.array(im)
    alpha = px[:, :, 3]
    solid = alpha >= SOLID
    small = solid[::STEP, ::STEP]
    cell = im.width / GRID

    # Each cell's pixel mask: the union of blobs centred in it (bigger than a speck).
    owners = {}
    for pts in blobs(small):
        if len(pts) < 20:
            continue
        cy = sum(p[0] for p in pts) / len(pts) * STEP
        cx = sum(p[1] for p in pts) / len(pts) * STEP
        key = (int(cy // cell), int(cx // cell))
        owners.setdefault(key, []).append(pts)

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    for i, name in enumerate(names):
        if name == "-":
            continue
        r, c = divmod(i, GRID)
        groups = owners.get((r, c))
        if not groups:
            print(f"!! nothing found for {name} in cell {r},{c}")
            continue
        keep = np.zeros_like(solid)
        for pts in groups:
            for y, x in pts:
                keep[y * STEP:(y + 1) * STEP, x * STEP:(x + 1) * STEP] = True
        # Grow the kept area a little so outlines aren't clipped, but only keep solid pixels inside it.
        ys, xs = np.nonzero(keep)
        y0, y1, x0, x1 = max(ys.min() - 4, 0), min(ys.max() + 5, im.height), max(xs.min() - 4, 0), min(xs.max() + 5, im.width)
        crop = px[y0:y1, x0:x1].copy()
        region = keep[y0:y1, x0:x1]
        grown = region.copy()
        for dy in range(-STEP, STEP + 1):
            grown |= np.roll(np.roll(region, dy, 0), 0, 1)
            grown |= np.roll(region, dy, 1)
        crop[:, :, 3] = np.where(grown & (crop[:, :, 3] >= SOLID // 2), crop[:, :, 3], 0)
        # Firm up the edge: what's left of the glow fades to nothing.
        a = crop[:, :, 3].astype(np.float32)
        crop[:, :, 3] = np.clip((a - SOLID // 2) / (SOLID - SOLID // 2) * 255, 0, 255).astype(np.uint8)
        icon = Image.fromarray(crop)
        bbox = icon.getchannel("A").getbbox()
        icon = icon.crop(bbox)
        scale = (SIZE - 2 * MARGIN) / max(icon.width, icon.height)
        icon = icon.resize((max(1, round(icon.width * scale)), max(1, round(icon.height * scale))), Image.LANCZOS)
        canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
        canvas.paste(icon, ((SIZE - icon.width) // 2, (SIZE - icon.height) // 2), icon)
        file = out / (name.lower().replace(" ", "-") + ".png")
        canvas.save(file)
        print(f"{name:16} cell {r},{c}  blobs {len(groups)}  -> {file.name}")


if __name__ == "__main__":
    args = sys.argv[1:]
    grid = 4
    if args and args[0].startswith("--grid="):
        grid = int(args.pop(0).split("=")[1])
    if len(args) < 3:
        sys.exit(__doc__)
    main(args[0], args[1], args[2:], grid)
