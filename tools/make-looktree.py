#!/usr/bin/env python3
"""Makes data/looktree.gz, measured on a real picture of the game's passive tree: the letters of the words in its banner, and small patterns of the banner's ends and of the box with the search field.
LookTree.cs finds the window with them.
    python3 -I tools/make-looktree.py PICTURE
PICTURE: the passive tree on a screen 1440 pixels high, any width, without points for weapon sets (then the search field lies right below the points). Needs numpy and opencv."""
import sys, os, gzip, struct
import numpy as np, cv2
img = cv2.imread(sys.argv[1]); H, W = img.shape[:2]; assert H == 1440; grey = img.astype(np.float32).mean(-1); out = [b'TREE']

# The words "Passive Skills", dark on gold, in a font of the game that isn't free. Each letter is cut out where it stands: from x to x (from the middle of the screen), then the pen goes on by so many pixels.
# On smaller screens the game rounds every step to whole pixels, so the word gets longer and only its letters stay the same.
EM, BASE = 32, 51; WORD = [('P', -93, -77, 11), ('a', -82, -64, 20), ('s', -62, -51, 12), ('s', -50, -39, 13), ('i', -37, -31, 7), ('v', -30, -10, 22), ('e', -8, 4, 12), ('S', 12, 25, 13), ('k', 25, 44, 21), ('i', 46, 52, 7), ('l', 53, 66, 14), ('l', 67, 80, 14), ('s', 81, 92, 12)]
top, bottom = BASE - 23, BASE + 3; letters = {}
for c, x0, x1, step in WORD:
    a = grey[top:bottom, W // 2 + x0:W // 2 + x1 + 1]; gold = np.percentile(a, 80); d = np.clip(((gold - a) / (gold - 8) - .3) / .6, 0, 1); n, part, st, _ = cv2.connectedComponentsWithStats((d > .02).astype(np.uint8), connectivity=8); big = 1 + int(np.argmax(st[1:, 4])); letters.setdefault(c, []).append((np.where(part == big, d, 0), step))
signs = [struct.pack('<B', len(letters) + 1), struct.pack('<Hfbbbb', ord(' '), 8 / EM, 0, 0, 0, 0)]; k = 64 // EM
for c, l in letters.items():
    d = np.mean([m for m, _ in l], 0); d = cv2.copyMakeBorder(d, 1, 1, 1, 1, cv2.BORDER_CONSTANT); b = np.clip(cv2.resize(d.astype(np.float32), None, fx=k, fy=k, interpolation=cv2.INTER_CUBIC), 0, 1); y, x = np.nonzero(b > .02); x0, x1, y0, y1 = x.min(), x.max() + 1, y.min(), y.max() + 1
    signs.append(struct.pack('<Hfbbbb', ord(c), np.mean([s for _, s in l]) / EM, x0 - 2 * k, y0 - k - (BASE - top) * k, x1 - x0, y1 - y0) + np.clip(b[y0:y1, x0:x1] * 255 + .5, 0, 255).astype(np.uint8).tobytes()); print(c, len(l), 'times', x1 - x0, 'x', y1 - y0)
out += signs

# name, from (0: x is counted from the middle of the screen, 1: from its right edge), x, y, width, height, size of a cell
PLACES = [('left', 0, -186, 9, 66, 60, 3), ('right', 0, 120, 9, 66, 60, 3), ('search', 1, 316, 76, 296, 76, 4)]; out.append(struct.pack('<B', len(PLACES)))      # the ends of the golden plate, the box with the search field
for name, edge, x, y, w, h, c in PLACES:
    X = W - x if edge else W // 2 + x; m = grey[y:y + h, X:X + w].reshape(h // c, c, w // c, c).mean(axis=(1, 3)); print(name, m.shape, 'light %.0f, spread %.0f' % (m.mean(), m.std()))
    out.append(struct.pack('<B', len(name)) + name.encode() + struct.pack('<BhhBBB', edge, x, y, c, m.shape[1], m.shape[0]) + np.clip(m + .5, 0, 255).astype(np.uint8).tobytes())
gz = gzip.compress(b''.join(out), 9, mtime=0); open(os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + '/data/looktree.gz', 'wb').write(gz); print(len(gz), 'bytes')
