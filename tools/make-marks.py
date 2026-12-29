#!/usr/bin/env python3
"""Measures the fixed ornaments of the game's windows on real pictures and writes them as small patterns for make-look.py.
    python3 -I tools/make-marks.py OUT NAME=PICTURE[,PICTURE...] ... ring=PICTURE:X:Y[,PICTURE:X:Y...]
NAME: inventory, panel, skills or sheet. Pictures 1440 pixels high, any width. ring: the middle of sockets on worn items, X from the right edge.
Places are for a screen 1440 pixels high; the inventory hangs on the right edge, the others on the left."""
import sys, struct
import numpy as np, cv2
# x from the edge, y, width, height, size of a cell, must: the word in the title, because other windows have the same frame
PLACES = {'inventory': (1, [(635, 162, 108, 198, 6, 0), (355, 156, 108, 126, 6, 0), (848, 470, 150, 288, 6, 0), (190, 470, 150, 288, 6, 0), (534, 78, 180, 30, 3, 0), (870, 1153, 48, 39, 3, 0)]),
          'panel': (0, [(42, 12, 222, 96, 6, 0), (630, 12, 168, 96, 6, 0), (396, 6, 96, 66, 6, 0)]),      # the frame that all windows on the left have
          'skills': (0, [(18, 126, 144, 78, 6, 0), (726, 126, 144, 78, 6, 0), (396, 78, 96, 30, 3, 1)]), 'sheet': (0, [(42, 12, 222, 96, 6, 0), (630, 12, 168, 96, 6, 0), (348, 78, 192, 30, 3, 1)])}
def cells(img, right, x, y, w, h, c):
    H, W = img.shape[:2]; g = img.astype(np.float32).mean(-1); X = W - x if right else x; a = g[y:y + h, X:X + w]; return a.reshape(h // c, c, w // c, c).mean(axis=(1, 3))
out = []; ring = None
for arg in sys.argv[2:]:
    name, files = arg.split('=', 1)
    if name == 'ring':      # the metal ring around a socket, at 32 pixels a cell (a cell is 70.18 pixels)
        a = []
        for f in files.split(','): f, x, y = f.rsplit(':', 2); i = cv2.imread(f).astype(np.float32); k = 70.18 / 32; M = np.array([[k / 3, 0, i.shape[1] - float(x) - 14 * k + k / 6 - .5], [0, k / 3, float(y) - 14 * k + k / 6 - .5]], np.float32); a.append(cv2.warpAffine(i, M, (84, 84), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP).reshape(28, 3, 28, 3, 3).mean(axis=(1, 3)))
        ring = np.median(a, 0); print('ring from', len(a), 'sockets'); continue
    right, places = PLACES[name]; ims = [cv2.imread(f) for f in files.split(',')]
    for i in ims: assert i.shape[0] == 1440
    for x, y, w, h, c, must in places:
        m = np.mean([cells(i, right, x, y, w, h, c) for i in ims], 0); out.append((name, right, x, y, c, must, m)); print(name, x, y, m.shape, 'light %.0f, spread %.0f' % (m.mean(), m.std()))
b = struct.pack('<B', len(out))
for name, right, x, y, c, must, m in out: b += struct.pack('<B', len(name)) + name.encode() + struct.pack('<BBhhBBB', right, must, x, y, c, m.shape[1], m.shape[0]) + np.clip(m + .5, 0, 255).astype(np.uint8).tobytes()
b += struct.pack('<B', 28) + np.clip(ring + .5, 0, 255).astype(np.uint8).tobytes(); open(sys.argv[1], 'wb').write(b)
