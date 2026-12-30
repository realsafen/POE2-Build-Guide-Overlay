#!/usr/bin/env python3
"""Makes data/bag.gz: small pictures of all quest items and uncut gems, so the program can find them in the bag on one picture of the screen.
Needs numpy and opencv. The pictures belong to Grinding Gear Games; they come from the repoe-fork export of the game's files (https://github.com/repoe-fork/poe2), folder data/Art, unpacked to ART.
MORE: a folder with the pictures that are missing there, under the same names.
    python3 -I tools/make-bag.py ART MORE GAMEDATA MARKS [LIST]
MARKS: what an empty cell, an empty weapon place and the frames around the places for worn things look like, measured with tools/make-bag-marks.py. LIST: writes a table of all ids for the people who write what to do with an item."""
import sys, os, json, gzip, struct, re
import numpy as np, cv2
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); ART, MORE, DATA = [a.rstrip('/') + '/' for a in sys.argv[1:4]]; S = 16
TINT = np.array([29.4, 1.4, 1.4], np.float32)      # the colour behind an item in the bag (blue, green, red)
# what the game still has: the first game's leftovers under QuestItems/ never drop here
KEEP = re.compile(r'Metadata/Items/QuestItems/(Gallows/(Act\d|Conquerors|Endgame|Incursion)/|SkillBooks/AtlasSkillBook(Abyss|Boss|Breach|Delirium|Expedition|Generic|Pinnacle|Ritual|UniqueMaps)\d|RitualPinnacleEffigyPieceQuest|Sanctum/|UltimatumKeyQuest|Abyss/|BreachVruunHead|SoulCores/)')
GEMS = [('uncut skill', 'Uncut Skill Gem', 'Art/2DItems/Gems/UncutSkillGem.dds'), ('uncut spirit', 'Uncut Spirit Gem', 'Art/2DItems/Gems/UncutSkillGemBuff.dds'), ('uncut support', 'Uncut Support Gem', 'Art/2DItems/Gems/UncutSupportGem.dds')]
# pictures that look nearly the same and mean the same for the player: when the program can't tell them apart, it gives this id and this name
FAMILY = [(r'QuestItems/Skillbooks/\w+AtlasSkillBook', 'Skillbooks/AtlasSkillBook', 'Book of Knowledge'), (r'QuestItems/SnakeLadyPotion', 'SnakeLadyPotion', 'Venom Draught'), (r'Expedition2/EndgameQuestRune', 'EndgameQuestRune', 'Boon'), (r'Expedition2/ExpeditionLogbook', 'ExpeditionLogbook', 'Logbook'), (r'QuestItems/TreasureMapFragments', 'TreasureMapFragments', 'Map Piece'), (r'Currency/Sanctum/BalbalaCoin', 'Sanctum/Barya', 'Barya')]
def family(d): return next(((i, n) for r, i, n in FAMILY if re.search(r, d)), ('', ''))

def picture(d):
    for r in (ART, MORE):
        i = cv2.imread(r + d.replace('.dds', '.png'), cv2.IMREAD_UNCHANGED) if os.path.exists(r + d.replace('.dds', '.png')) else None
        if i is None: continue
        if i.ndim == 2: i = cv2.cvtColor(i, cv2.COLOR_GRAY2BGRA)
        if i.shape[2] == 3: i = np.dstack([i, np.full(i.shape[:2], 255, np.uint8)])
        a = i[..., 3:].astype(np.float32) / 255; return np.dstack([i[..., :3].astype(np.float32) * a, a])
def tile(p, w, h): q = cv2.resize(p, (w * S, h * S), interpolation=cv2.INTER_AREA if p.shape[1] > w * S else cv2.INTER_LINEAR); return q[..., :3] + (1 - q[..., 3:]) * TINT
def fitted(p, w, h):
    """the picture in its own shape, in the middle of the cells, or None when it has the shape of its cells: nobody has seen how the game draws those few, so both are in the file"""
    y, x = p.shape[:2]; k = min(w * S / x, h * S / y); a, b = max(1, round(x * k)), max(1, round(y * k))
    if abs(x / y * h / w - 1) < .08: return None
    q = cv2.resize(p, (a, b), interpolation=cv2.INTER_AREA); o = np.zeros((h * S, w * S, 4), np.float32); i, j = (h * S - b) // 2, (w * S - a) // 2; o[i:i + b, j:j + a] = q; return o[..., :3] + (1 - o[..., 3:]) * TINT
def norm(a): a = a.reshape(len(a), -1); a = a - a.mean(1, keepdims=True); return a / np.sqrt((a * a).sum(1, keepdims=True) + 1e-9)

base = json.load(open(DATA + 'base_items.json', encoding='utf-8')); own = {}; other = {}; missing = {}; plain = set()      # plain: pictures that things have too that belong to no quest
for k, v in base.items():
    d = (v.get('visual_identity') or {}).get('dds_file'); w, h = v['inventory_width'], v['inventory_height']
    if not d or not 0 < w <= 4 or not 0 < h <= 4: continue
    if KEEP.match(k) and '[DNT' not in v['name'] and v['name'].strip(): own.setdefault((d, w, h), []).append((k.split('QuestItems/')[1], v['name']))
    elif 'Uncut' not in k:
        other.setdefault((d, w, h), []).append(v['name'])
        if v['item_class'] not in ('QuestItem', 'InstanceLocalItem', 'HiddenItem') and '[DNT' not in v['name']: plain.add((d, w, h))
groups = {}; table = []
for (d, w, h), l in own.items():
    p = picture(d)
    if p is None: missing[(d, w, h)] = l; continue
    names = list(dict.fromkeys(n for _, n in l)); acts = {i.split('/')[1] if '/' in i else '' for i, _ in l}; same = len(names) == 1 and len(acts) == 1; id_ = l[0][0] if same else re.sub(r'^Art/2DItems/(QuestItems/|Currency/)?|\.dds$', '', d); fam = family(d)
    groups.setdefault((w, h), []).extend((1, id_, '|'.join(names), fam, '|'.join(i for i, _ in l), t, d) for t in (tile(p, w, h), fitted(p, w, h)) if t is not None); table.append((id_, '|'.join(names), w, h, 'also a normal item' if (d, w, h) in plain else '', '|'.join(i for i, _ in l), fam[0]))
for id_, name, d in GEMS: groups.setdefault((1, 1), []).append((4, id_, name, ('', ''), '', tile(picture(d), 1, 1), d)); table.append((id_, name, 1, 1, '', '', ''))

# other things of the game that look alike: they are in the file too, so that they win against the wrong name
tiles = {}
for (d, w, h), n in other.items():
    if (d, w, h) in own: continue
    p = picture(d)
    if p is not None: tiles[(d, w, h)] = (n[0], tile(p, w, h))
out = [struct.pack('<4sBB', b'BAGS', 1, S), open(sys.argv[4], 'rb').read(), struct.pack('<B', len(groups))]
def text(s): b = s.encode('utf-8'); n = len(b); return (bytes([n]) if n < 128 else bytes([n & 127 | 128, n >> 7])) + b
yy, xx = np.mgrid[0:S, 0:S] + .5; clear = ~((xx < S * .45) & (yy < S * .36) | (xx > S * .1) & (yy > S * .58))      # where neither the number nor the level of a gem is written
total = 0
for (w, h), rows in sorted(groups.items(), key=lambda g: -g[0][0] * g[0][1]):
    o = [(k, t) for k, t in tiles.items() if k[1:] == (w, h)]
    if o:
        a, b = np.stack([r[5] for r in rows]), np.stack([t[1] for _, t in o]); R = norm(a) @ norm(b).T; take = set(np.nonzero(R.max(0) > .8)[0])
        for i, r in enumerate(rows):
            if r[0] == 4: q = (norm(a[i:i + 1][:, clear]) @ norm(b[:, clear]).T)[0]; take |= set(np.argsort(-q)[:6]); print(r[2], 'looks like', [(o[j][1][0], round(float(q[j]), 2)) for j in np.argsort(-q)[:3]])
        rows += [(2, '', o[j][1][0], family(o[j][0][0]), '', o[j][1][1], o[j][0][0]) for j in sorted(take)]
    n = len(rows); across = max(1, min(n, 512 // (w * S))); down = (n + across - 1) // across; sheet = np.zeros((down * h * S, across * w * S, 3), np.float32) + TINT
    for k, r in enumerate(rows): y, x = k // across * h * S, k % across * w * S; sheet[y:y + h * S, x:x + w * S] = r[5]
    jpg = cv2.imencode('.jpg', np.clip(sheet + .5, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 88, cv2.IMWRITE_JPEG_SAMPLING_FACTOR, cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444])[1].tobytes()
    out.append(struct.pack('<BBHB', w, h, n, across) + b''.join(struct.pack('<B', f) + text(i) + text(m) + text(fam[0]) + text(fam[1]) + text(c) for f, i, m, fam, c, _, _ in rows) + struct.pack('<I', len(jpg)) + jpg); total += n; print('%dx%d' % (w, h), sum(r[0] != 2 for r in rows), 'pictures and', sum(r[0] == 2 for r in rows), 'others,', len(jpg) // 1024, 'KB')
gz = gzip.compress(b''.join(out), 9, mtime=0); open(APP + '/data/bag.gz', 'wb').write(gz); print(total, 'pictures,', len(gz) // 1024, 'KB; without a picture:', '; '.join(sorted({n for l in missing.values() for _, n in l})))
if len(sys.argv) > 5:
    with open(sys.argv[5], 'w', encoding='utf-8') as f:
        f.write('# id in BagThing.Id\tname\tcells\tnote\tthe items that have this picture\twhen the program cannot tell it from its likes: this id\n')
        for i, n, w, h, note, c, fam in sorted(table): f.write('\t'.join((i, n, '%dx%d' % (w, h), note, c, fam)) + '\n')
        for (d, w, h), l in missing.items(): f.write('\t'.join(('(never seen: no picture)', '|'.join(dict.fromkeys(n for _, n in l)), '%dx%d' % (w, h), '', '|'.join(i for i, _ in l), '')) + '\n')
