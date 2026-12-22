#!/usr/bin/env python3
"""Turns art drawn on a flat pink background into a cropped, transparent PNG. Standard library only.

    python3 Tools/ArtPrep/key_out_pink.py Handoff/art/knight.png Assets/Game/Resources/Art/knight.png

Removes the background, the pink ground shadow, pink pockets inside the figure, and the pink fringe on the outline.
"""
import struct
import sys
import zlib


def read_png(path):
    data = open(path, "rb").read()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", "not a PNG: " + path
    pos, idat = 8, b""
    while pos < len(data):
        size, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + size]
        if kind == b"IHDR":
            w, h, depth, color, _, _, interlace = struct.unpack(">IIBBBBB", body)
            assert depth == 8 and color in (2, 6) and interlace == 0, "need 8-bit RGB or RGBA"
        elif kind == b"IDAT":
            idat += body
        pos += 12 + size
    n = 3 if color == 2 else 4
    raw, stride = zlib.decompress(idat), w * n
    prev, rows, p = bytearray(stride), [], 0
    for _ in range(h):
        f, line = raw[p], bytearray(raw[p + 1:p + 1 + stride])
        p += 1 + stride
        for i in range(stride):
            a = line[i - n] if i >= n else 0
            b = prev[i]
            c = prev[i - n] if i >= n else 0
            if f == 1: v = a
            elif f == 2: v = b
            elif f == 3: v = (a + b) >> 1
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                v = a if pa <= pb and pa <= pc else b if pb <= pc else c
            else: v = 0
            line[i] = (line[i] + v) & 255
        rows.append(line)
        prev = line
    return w, h, [[tuple(r[x * n:x * n + 3]) for x in range(w)] for r in rows]


def write_png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = b"".join(b"\0" + b"".join(bytes(px) for px in r) for r in rows)
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def is_pink(c, floor):
    r, g, b = c
    return r > floor and b > r * 0.35 and g < r * 0.3


def key(w, h, px):
    clear = [[False] * w for _ in range(h)]
    stack = [(x, y) for x in range(w) for y in (0, h - 1)] + [(x, y) for y in range(h) for x in (0, w - 1)]
    while stack:  # background and shadow, connected to the border
        x, y = stack.pop()
        if clear[y][x] or not is_pink(px[y][x], 110):
            continue
        clear[y][x] = True
        if x: stack.append((x - 1, y))
        if x < w - 1: stack.append((x + 1, y))
        if y: stack.append((x, y - 1))
        if y < h - 1: stack.append((x, y + 1))
    for y in range(h):  # pockets enclosed by the figure: only the full-strength background colour
        for x in range(w):
            if is_pink(px[y][x], 215) and px[y][x][1] < 60:
                clear[y][x] = True
    out = []
    for y in range(h):
        row = []
        for x in range(w):
            if clear[y][x]:
                row.append((0, 0, 0, 0))
                continue
            r, g, b = px[y][x]
            near = any(clear[j][i] for j in range(max(0, y - 3), min(h, y + 4)) for i in range(max(0, x - 3), min(w, x + 4)))
            if near and min(r, b) - g > 18:  # outline mixed with pink: the outline is black
                r = b = g
            row.append((r, g, b, 255))
        out.append(row)
    return out


def crop(rows):
    ys = [y for y, r in enumerate(rows) if sum(1 for p in r if p[3]) > 2]
    xs = [x for x in range(len(rows[0])) if sum(1 for r in rows if r[x][3]) > 2]
    return [r[xs[0]:xs[-1] + 1] for r in rows[ys[0]:ys[-1] + 1]]


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    w, h, px = read_png(sys.argv[1])
    result = crop(key(w, h, px))
    write_png(sys.argv[2], result)
    print(sys.argv[2], len(result[0]), "x", len(result))
