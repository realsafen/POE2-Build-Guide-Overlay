#!/usr/bin/env python3
"""Measures what an empty cell of the bag, an empty weapon place and the frames around the places for worn things look like, for make-bag.py.
    python3 -I tools/make-bag-marks.py OUT PICTURE[:MOVED] ...
Pictures of the inventory with some empty cells and with different weapons, any size. MOVED: how far the window lies beside its usual place, in pixels.
Nobody has a picture of an empty weapon place: it is the middle of what shows beside the weapons, both hands have the same figure of a sword and a shield behind them."""
import sys, warnings
import numpy as np, cv2
C, S = 70.18, 16
def cut(img, x, y, w, h, nx, ny):
    k = 4; M = np.array([[w / nx / k, 0, x + w / nx / k / 2 - .5], [0, h / ny / k, y + h / ny / k / 2 - .5]], np.float32); a = cv2.warpAffine(img, M, (nx * k, ny * k), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REPLICATE); return a.reshape(ny, k, nx, k, 3).mean(axis=(1, 3))
# the places for worn things as in Look.cs: middle, x from the right edge, and size in cells; the frame around each is 12 pixels wide, measured in points of 4
PLACES = [(443, 217, 2, 2), (443, 409.5, 2, 3), (616, 532, 2, 2), (270.25, 532, 2, 2), (443, 567, 2, 1), (305.5, 322, 1, 1), (581, 409.5, 1, 1), (305.5, 409.5, 1, 1), (616, 688, 1, 2), (270.5, 688, 1, 2), (513, 688, 1, 1), (443, 688, 1, 1), (373, 688, 1, 1), (718.5, 304, 2, 4), (168, 304, 2, 4)]
cells, places, frames = [], [], [[] for _ in PLACES]
for a in sys.argv[2:]:
    f, _, d = a.partition(':'); i = cv2.imread(f).astype(np.float32); H, W = i.shape[:2]; u = H / 1440; d = float(d or 0); bag = cut(i, W - 864.7 * u + d, 787.05 * u, 12 * C * u, 5 * C * u, 12 * S, 5 * S)
    for y in range(5):
        for x in range(12):
            c = bag[y * S:y * S + S, x * S:x * S + S]
            if c.max(-1)[2:-2, 2:-2].max() < 30 and c.mean() > 4: cells.append(c)
    for l, (X, Y, w, h) in zip(frames, PLACES): l.append(cut(i, W - X * u + d - (w * C / 2 + 12) * u, Y * u - (h * C / 2 + 12) * u, (w * C + 24) * u, (h * C + 24) * u, round((w * C + 24) / 4), round((h * C + 24) / 4)).mean(-1))
    for X in (718.5, 168):
        c = cut(i, W - X * u + d - C * u, 304 * u - 2 * C * u, 2 * C * u, 4 * C * u, 2 * S, 4 * S)
        if not any(np.abs(c - q).mean() < 1.5 for q in places): places.append(c)
e = np.median(cells, 0); v = np.stack(places); dark = v.max(-1) < 46; n = dark.sum(0); warnings.simplefilter('ignore'); w = np.nan_to_num(np.nanmedian(np.where(dark, v.mean(-1), np.nan), 0)); seen = (n >= max(3, len(v) * .4)).astype(np.uint8)
rings = b''
for l in frames: m = np.median(l, 0); m[3:-3, 3:-3] = 0; rings += bytes([m.shape[1], m.shape[0]]) + np.clip(m + .5, 0, 255).astype(np.uint8).tobytes()
print(len(cells), 'empty cells,', len(v), 'weapon places,', int(seen.sum()), 'of', seen.size, 'points seen'); open(sys.argv[1], 'wb').write(np.clip(e + .5, 0, 255).astype(np.uint8).tobytes() + np.clip(w * 4 + .5, 0, 255).astype(np.uint8).tobytes() + seen.tobytes() + bytes([len(frames)]) + rings)
