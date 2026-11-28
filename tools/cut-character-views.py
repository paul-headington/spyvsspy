"""
Cuts character turnaround sheets (front, side facing right, back, left to right) into one sprite per view.

Every view is cropped to the same canvas, scaled by the same factor and placed with its feet on the same baseline,
centred on its feet, so the game can swap views and outfits without anything jumping. Faint haze (alpha < 32) that
AI transparent PNGs carry is cleared.

  python tools/cut-character-views.py tools/characters/turnarounds Assets/_Project/Art/Characters
"""
import sys
from pathlib import Path
from PIL import Image

VIEWS = ["front", "side", "back"]
CANVAS = (256, 400)   # output size; imported at 220 px per tile, so a ~375 px figure is ~1.7 tiles
SCALE = 0.5           # source pixels -> output pixels
FOOT_MARGIN = 8       # transparent rows below the feet


def opaque_runs(img, axis_len, is_opaque):
    runs, start = [], None
    for i in range(axis_len):
        if is_opaque(i) and start is None:
            start = i
        elif not is_opaque(i) and start is not None:
            runs.append((start, i))
            start = None
    if start is not None:
        runs.append((start, axis_len))
    return runs


def cut(sheet_path: Path, out_dir: Path):
    img = Image.open(sheet_path).convert("RGBA")
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            if px[x, y][3] < 32:
                px[x, y] = (0, 0, 0, 0)

    alpha = img.getchannel("A")
    cols = [sum(1 for y in range(0, h, 2) if alpha.getpixel((x, y)) >= 128) for x in range(w)]
    runs = [r for r in opaque_runs(img, w, lambda x: cols[x] > 0) if r[1] - r[0] > 40]
    if len(runs) != 3:
        raise SystemExit(f"{sheet_path.name}: expected 3 figures, found {len(runs)} column runs {runs}")

    out_dir.mkdir(parents=True, exist_ok=True)
    for view, (x0, x1) in zip(VIEWS, runs):
        fig = img.crop((x0, 0, x1, h))
        bbox = fig.getchannel("A").point(lambda a: 255 if a >= 128 else 0).getbbox()
        fig = fig.crop(bbox)
        fw, fh = fig.size
        # Centre on the feet: the opaque extent of the lowest tenth of the figure.
        fa = fig.getchannel("A")
        xs = [x for y in range(int(fh * 0.9), fh) for x in range(fw) if fa.getpixel((x, y)) >= 128]
        feet_centre = (min(xs) + max(xs)) / 2 if xs else fw / 2
        small = fig.resize((max(1, round(fw * SCALE)), max(1, round(fh * SCALE))), Image.LANCZOS)
        canvas = Image.new("RGBA", CANVAS, (0, 0, 0, 0))
        ox = round(CANVAS[0] / 2 - feet_centre * SCALE)
        oy = CANVAS[1] - FOOT_MARGIN - small.size[1]
        if ox < 0 or oy < 0 or ox + small.size[0] > CANVAS[0]:
            raise SystemExit(f"{sheet_path.name} {view}: figure {small.size} doesn't fit {CANVAS}")
        canvas.alpha_composite(small, (ox, oy))
        canvas.save(out_dir / f"{view}.png")
        print(f"{sheet_path.stem}/{view}: figure {small.size[0]}x{small.size[1]} px")


if __name__ == "__main__":
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    for sheet in sorted(src.glob("*.png")):
        cut(sheet, dst / sheet.stem)
