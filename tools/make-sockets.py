#!/usr/bin/env python3
"""Makes data/sockets.gz: small pictures of all support and skill gems as they lie in the sockets of the skills window, the pictures of the skills themselves, and the empty places.
Needs numpy and opencv. Pictures belong to Grinding Gear Games; they come from the repoe-fork export (https://github.com/repoe-fork/poe2), folder data/Art, unpacked to ART.
    python3 -I tools/make-sockets.py ART GAMEDATA PATH-OF-BUILDING/src
    python3 -I tools/make-sockets.py --marks OUT PICTURE:LINE:STATES[:DX] ...      measures the empty places on real pictures, 1440 pixels high -> tools/socket-marks.bin
    python3 -I tools/make-sockets.py --skills OUT PICTURE:LINE:NAME[:DX] ...       pictures of skills that are missing in the export, from real windows -> tools/skill-marks.bin
    python3 -I tools/make-sockets.py --gems OUT FOLDER       pictures of supports that are missing in the export, as they lie in the bag, files "NAME+NAME.jpg" -> tools/gem-marks.bin
LINE: base line of "Level:" of a row. STATES: one letter for each of its five sockets: o empty, k empty with four points, - not open yet, anything else has a gem in it. For a folded row LINE is the middle of the row with an f before it."""
import sys, os, re, json, gzip, struct, unicodedata
import numpy as np, cv2
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); S = 16      # pixels of one small picture: 24 aren't better, but twice as large in the file
SHOWN, GEM, LINEAGE = 44, 77.5, 68      # on a screen 1440 pixels high: what is seen of a gem, how large its picture is drawn, how large that of a lineage support
XS = [285.5, 392.5, 499.4, 606, 711.2]; DOWN = 73.6      # the middle of the five sockets, and how far they lie below the line of the level

if sys.argv[1] == '--marks':
    def cells(g, cx, cy, w, h, c): k = c / 4; M = np.array([[k, 0, cx - w * c / 2 + k / 2 - .5], [0, k, cy - h * c / 2 + k / 2 - .5]], np.float32); return cv2.warpAffine(g, M, (w * 4, h * 4), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP).reshape(h, 4, w, 4).mean((1, 3))
    got = {'o': [], 'k': [], '-': []}; gaps = [[] for _ in range(6)]; one = []; small = []; up = []; down = []
    for a in sys.argv[3:]:
        f, line, states, dx = (a.split(':') + ['0'])[:4]; g = cv2.imread(f).astype(np.float32).mean(-1); assert g.shape[0] == 1440
        if line[0] == 'f':
            down.append(cells(g, 94 + float(dx), float(line[1:]) + .5, 8, 11, 2))
            for i, s in enumerate(states):
                if s == 'o': small.append(cells(g, 293.5 + 52.8 * i + float(dx), float(line[1:]), 20, 20, 2.75))
            continue
        for i, s in enumerate(states):
            if s in got: got[s].append(cells(g, XS[i] + float(dx), float(line) + DOWN, 20, 20, 4))
        up.append(cells(g, 94 + float(dx), float(line) - 12, 8, 11, 2))      # the arrow that folds a row, it points down when the row is folded
        one.append(cells(g, 604 + float(dx), float(line) - 12.5, 24, 28, 1))      # the I before the damage: the weapon set
        for i in range(6): gaps[i].append(cells(g, (XS[i] if i < 5 else XS[4] + 106.4) - 53.3 + float(dx), float(line) + DOWN, 4, 20, 4))
    def ncc(a, b): a = a - a.mean(); b = b - b.mean(); return (a * b).sum() / np.sqrt((a * a).sum() * (b * b).sum())
    one = np.mean(one, 0); near = lambda d: cv2.warpAffine(one.astype(np.float32), np.array([[1, 0, d], [0, 1, 0]], np.float32), (24, 28), borderMode=cv2.BORDER_REPLICATE); two = np.maximum(near(-3.9), near(3.9)); half = lambda m: m.reshape(14, 2, 12, 2).mean((1, 3))      # II is two of them side by side, as on the tabs of the inventory
    out = b''; all_ = [('empty', np.mean(got['o'], 0), got['o']), ('points', np.mean(got['k'], 0), got['k']), ('closed', np.mean(got['-'], 0), got['-'])] + [('gap%d' % i, np.mean(g, 0), g) for i, g in enumerate(gaps)] + [('set I', half(one), [half(one)]), ('set II', half(two), [half(two)]), ('small', np.mean(small, 0), small), ('open', np.mean(up, 0), up), ('folded', np.mean(down, 0), down)]
    for n, m, l in all_:
        print(n, len(l), 'mean %.1f, spread %.1f, least like the others %.2f' % (m.mean(), m.std(), min(ncc(x, m) for x in l))); lo, hi = m.min(), m.max(); out += struct.pack('<BB', m.shape[1], m.shape[0]) + np.clip((m - lo) / (hi - lo) * 255 + .5, 0, 255).astype(np.uint8).tobytes()      # brightness doesn't matter, so all of the 256 steps are used
    open(sys.argv[2], 'wb').write(out); sys.exit()

def middle(i, part, up=0):
    """the middle of a picture as S x S pixels. up: how far above its middle, as a part of its height"""
    h, w = i.shape[:2]; return area(i, w / 2, h / 2 - up * h, w * part, h * part)
def area(i, cx, cy, w, h): kx, ky = w / S / 4, h / S / 4; M = np.array([[kx, 0, cx - S * 2 * kx + kx / 2 - .5], [0, ky, cy - S * 2 * ky + ky / 2 - .5]], np.float32); return cv2.warpAffine(i, M, (S * 4, S * 4), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REPLICATE).reshape(S, 4, S, 4, 3).mean((1, 3))
if sys.argv[1] == '--skills':
    out = b''
    for a in sys.argv[3:]:
        f, line, name, dx = (a.split(':') + ['0'])[:4]; i = cv2.imread(f).astype(np.float32); assert i.shape[0] == 1440; b = name.encode(); out += struct.pack('<B', len(b)) + b + np.clip(area(i, 163.8 + float(dx), float(line) - 10.9, 46, 46) + .5, 0, 255).astype(np.uint8).tobytes()
    open(sys.argv[2], 'wb').write(out); print(len(sys.argv) - 3, 'skills,', len(out), 'bytes'); sys.exit()

if sys.argv[1] == '--gems':
    out = b''; n = 0
    for f in sorted(os.listdir(sys.argv[3])):
        t = np.clip(middle(cv2.imread(sys.argv[3] + '/' + f).astype(np.float32), SHOWN / GEM) + .5, 0, 255).astype(np.uint8).tobytes()
        for name in f.rsplit('.', 1)[0].split('+'): b = name.encode(); out += struct.pack('<B', len(b)) + b + t; n += 1
    open(sys.argv[2], 'wb').write(out); print(n, 'supports,', len(out), 'bytes'); sys.exit()

ART, DATA, POB = [x.rstrip('/') + '/' for x in sys.argv[1:4]]; load = lambda p: json.load(open(p, encoding='utf-8'))
plain = lambda s: unicodedata.normalize('NFKD', s).encode('ascii', 'ignore').decode()
known = set(re.findall(r'\n\t\tname = "([^"]+)"', open(POB + 'Data/Gems.lua', encoding='utf-8').read())); gems, base = load(DATA + 'skill_gems.json'), load(DATA + 'base_items.json')
files = {os.path.relpath(os.path.join(r, f), ART).lower(): os.path.join(r, f) for r, _, fs in os.walk(ART) for f in fs if f.endswith('.png')}
def picture(dds):
    p = files.get((dds or '').replace('Art/', '', 1).replace('.dds', '.png').lower()); i = cv2.imread(p, cv2.IMREAD_UNCHANGED) if p else None
    if i is None: return None
    if i.ndim == 2: i = cv2.cvtColor(i, cv2.COLOR_GRAY2BGRA)
    if i.shape[2] == 3: i = np.dstack([i, np.full(i.shape[:2], 255, np.uint8)])
    a = i[..., 3:].astype(np.float32) / 255; return i[..., :3].astype(np.float32) * a
y, x = np.mgrid[0:S, 0:S]; ROUND = np.hypot(x - (S - 1) / 2, y - (S - 1) / 2) * SHOWN / S
def flat(t, m): q = t[m].ravel(); q = q - q.mean(); return q / np.sqrt((q * q).sum() + 1e-6)

def sheet(rows, m, title):
    """rows: name, kind, picture. Pictures that look the same become one with several names. Names that Path of Building doesn't have were never in the game (or are gone) and only count when a picture has no other."""
    V = np.stack([flat(t, m) for _, _, t in rows]); like = V @ V.T; group = []; done = set()
    for i in range(len(rows)):
        if i in done: continue
        g = [j for j in range(len(rows)) if like[i, j] > .985 and j not in done]; done.update(g); group.append(g)
    out = []; close = []
    for g in group:
        n = {rows[j][0]: rows[j][1] for j in g}; good = {k: v for k, v in n.items() if plain(k) in KNOWN} or n
        if len(good) > 8: good = {}      # one picture for all the skills that come from items: it says nothing
        out.append((sorted(good.items(), key=lambda k: (rank(k[0]), k[0])), rows[g[0]][2]))
    W = np.stack([flat(t, m) for _, t in out]); L = W @ W.T - np.eye(len(out)) * 2
    for i in range(len(out)):
        j = int(L[i].argmax())
        if L[i, j] > .9 and i < j: close.append('%s / %s %.3f' % (out[i][0][0][0] if out[i][0] else '-', out[j][0][0][0] if out[j][0] else '-', L[i, j]))
    n = len(out); across = 32; down = (n + across - 1) // across; big = np.zeros((down * S, across * S, 3), np.float32)
    for k, (_, t) in enumerate(out):
        t = t.copy(); t[~SEEN[title]] = t[SEEN[title]].mean(0); big[k // across * S:(k // across + 1) * S, k % across * S:(k % across + 1) * S] = t      # what the ring hides is one colour, that packs better
    jpg = cv2.imencode('.jpg', np.clip(big + .5, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 80, cv2.IMWRITE_JPEG_SAMPLING_FACTOR, cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444])[1].tobytes()
    b = struct.pack('<HB', n, across)
    for names, _ in out: b += struct.pack('<B', len(names)) + b''.join(struct.pack('<B', len(s.encode())) + s.encode() for s, _ in names)
    print(title, len(rows), 'gems,', n, 'pictures,', sum(1 for o in out if len(o[0]) > 1), 'with several names,', len(jpg) // 1024, 'KB; nearest pairs:', '; '.join(close) or 'none'); SHARED[title] = [[s for s, _ in names] for names, _ in out if len(names) > 1]
    return b + struct.pack('<I', len(jpg)) + jpg
def rank(n): m = re.search(r' (I|II|III|IV|V)$', n); return {'I': 1, 'II': 2, 'III': 3, 'IV': 4, 'V': 5}[m.group(1)] if m else 0 if n.count(' ') == 0 else 6      # Rapid Attacks I, Rapid Attacks II, Frantic Rapid Attacks

KNOWN = set(plain(k) for k in known); SHARED = {}; SEEN = {'gems': ROUND <= 23, 'skills': np.ones((S, S), bool)}; inside = ROUND <= 19.5; gem, skill, none = [], [], []
for k, v in gems.items():
    n = v['base_item']['display_name']; support = v['gem_type'] == 'support'
    if '[DNT' in n or n == 'Coming Soon' or not n or '{' in n: continue
    p = (base[k].get('visual_identity') or {}).get('dds_file'); i = picture(p)
    if i is None:
        if plain(n) in KNOWN: none.append(n)
    else: gem.append((n, 0 if support else 1, middle(i, SHOWN / LINEAGE, .9 / LINEAGE) if '/Lineage/' in p else middle(i, SHOWN / GEM)))
    if support: continue
    i = picture(v.get('icon_dds_file'))
    if i is not None: skill.append((n, 1, middle(i, 46 / 58.8)))
def own(file, rows, kind):
    """pictures that are missing in the export"""
    if not os.path.exists(APP + '/tools/' + file): return      # then those gems come as "?"
    b = open(APP + '/tools/' + file, 'rb').read(); k = 0; have = set(n for n, _, _ in rows)
    while k < len(b):
        n = b[k + 1:k + 1 + b[k]].decode(); k += 1 + b[k]; t = np.frombuffer(b[k:k + S * S * 3], np.uint8).reshape(S, S, 3).astype(np.float32); k += S * S * 3
        if n not in have: rows.append((n, kind, t))
        if n in none: none.remove(n)
own('gem-marks.bin', gem, 0); own('skill-marks.bin', skill, 1)
raw = struct.pack('<4sBB', b'SOCK', 1, S) + sheet(gem, inside, 'gems') + sheet(skill, SEEN['skills'], 'skills') + open(APP + '/tools/socket-marks.bin', 'rb').read()
gz = gzip.compress(raw, 9, mtime=0); open(APP + '/data/sockets.gz', 'wb').write(gz); print(len(gz) // 1024, 'KB'); print('no picture of', len(none), ':', ', '.join(sorted(set(none)))); print('the same picture:'); print('\n'.join('  ' + ' / '.join(l) for l in SHARED['gems']))
