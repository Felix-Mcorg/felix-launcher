#!/usr/bin/env python3
"""Dessine le logo Felix Launcher (cerisier en blocs au crépuscule) : logo.png (256 px) et logo.ico.
   pip install pillow ; python tools/make_logo.py"""
import struct
from pathlib import Path
from PIL import Image, ImageDraw

CELLS, PX = 32, 8                      # 32 x 32 blocs de 8 px = 256 px
OUT = Path(__file__).resolve().parent.parent / "src" / "Felix.Launcher" / "Assets"


def hx(h):
    return ((h >> 16) & 255, (h >> 8) & 255, h & 255)


def noise(x, y, seed=0):
    h = (x * 374761393 + y * 668265263 + seed * 144665) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h ^= h >> 16
    return (h & 0xFFFFFF) / 0x1000000


def lerp(a, b, t):
    return tuple(int(a[i] * (1 - t) + b[i] * t) for i in range(3))


def sky(row):
    stops = [(0, hx(0x1d1840)), (10, hx(0x5b3a78)), (18, hx(0xd9709a)), (25, hx(0xffc3a0))]
    for (r0, c0), (r1, c1) in zip(stops, stops[1:]):
        if row <= r1:
            return lerp(c0, c1, max(0, (row - r0) / (r1 - r0)))
    return stops[-1][1]


def build():
    grid = [[None] * CELLS for _ in range(CELLS)]

    def put(x, y, c):
        if 0 <= x < CELLS and 0 <= y < CELLS:
            grid[y][x] = c

    for y in range(CELLS):
        for x in range(CELLS):
            put(x, y, sky(y))
    for i in range(14):  # étoiles
        put(int(noise(i, 1) * CELLS), int(noise(i, 2) * 9), hx(0xe9defa))

    # soleil carré, à moitié derrière la colline
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            m = max(abs(dx), abs(dy))
            put(23 + dx, 19 + dy, hx(0xffd9c0) if m <= 1 else hx(0xf08aa6) if m == 2 else hx(0xa4578f))

    # sol : herbe puis terre
    for x in range(CELLS):
        for y in range(25, CELLS):
            n = noise(x, y, 7)
            if y == 25:
                put(x, y, hx(0x86c85a) if n < 0.5 else hx(0x7bbf55))
            elif y == 26:
                put(x, y, hx(0x5f9e43))
            else:
                put(x, y, [hx(0x5a3a28), hx(0x6a4630), hx(0x7a5238)][min(int(n * 3), 2)])
    for x in range(CELLS):  # pétales tombés
        if noise(x, 3, 9) < 0.28:
            put(x, 25, hx(0xf7b3cf))

    # tronc (légèrement penché)
    for k in range(0, 11):
        y = 25 - k
        lean = round(1.4 * (k / 10) ** 1.5)
        for i in range(3 if k < 6 else 2):
            c = hx(0x3a2230) if i == 0 else hx(0x5e3f4d) if i == (2 if k < 6 else 1) else hx(0x4a2e3a)
            put(13 + lean + i, y, c)
    for s in range(1, 7):  # deux branches
        put(14 + s, 17 - s // 2, hx(0x4a2e3a))
        put(13 - s, 15 - s // 2, hx(0x4a2e3a))

    # feuillage : ellipses aux bords irréguliers
    blobs = [(15, 10, 11, 6.5), (7, 11, 6, 4.5), (23, 11, 6, 4.5), (15, 5, 7, 3.5)]
    leaf = set()
    for y in range(0, 20):
        for x in range(0, CELLS):
            v = min(((x + .5 - cx) / rx) ** 2 + ((y + .5 - cy) / ry) ** 2 for cx, cy, rx, ry in blobs)
            if v < 1 - 0.5 * noise(x, y, 3) and not (v > 0.4 and noise(x, y, 4) < 0.07):
                leaf.add((x, y))
    for (x, y) in leaf:
        above, below = (x, y - 1) in leaf, (x, y + 1) in leaf
        n = noise(x, y, 5)
        if not above:
            c = hx(0xffc9de)
        elif not below:
            c = hx(0xd9689a) if n < 0.6 else hx(0xe8809f)
        else:
            c = hx(0xffd7e6) if n < 0.15 else hx(0xf7a8c8) if n < 0.55 else hx(0xee91b6)
        put(x, y, c)
    for (x, y) in sorted(leaf):  # pétales qui pendent
        if (x, y + 1) not in leaf and noise(x, y, 6) < 0.16 and y < 18:
            put(x, y + 1, hx(0xf7a8c8))
    for (x, y) in [(5, 20), (9, 22), (20, 21), (26, 18), (28, 23), (3, 16)]:  # pétales qui tombent
        put(x, y, hx(0xffc9de))
    return grid


def main():
    grid = build()
    img = Image.new("RGBA", (CELLS * PX, CELLS * PX), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for y in range(CELLS):
        for x in range(CELLS):
            d.rectangle([x * PX, y * PX, x * PX + PX - 1, y * PX + PX - 1], fill=grid[y][x] + (255,))
    # coins arrondis et liseré sombre
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, img.size[0] - 1, img.size[1] - 1], radius=44, fill=255)
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    out.paste(img, (0, 0), mask)
    ImageDraw.Draw(out).rounded_rectangle([1, 1, img.size[0] - 2, img.size[1] - 2], radius=44, outline=(18, 10, 28, 255), width=4)

    OUT.mkdir(parents=True, exist_ok=True)
    out.save(OUT / "logo.png", optimize=True)
    png = (OUT / "logo.png").read_bytes()
    (OUT / "logo.ico").write_bytes(
        struct.pack("<HHH", 0, 1, 1) + struct.pack("<BBBBHHII", 0, 0, 0, 0, 1, 32, len(png), 22) + png)
    print("logo écrit :", OUT / "logo.png")


if __name__ == "__main__":
    main()
