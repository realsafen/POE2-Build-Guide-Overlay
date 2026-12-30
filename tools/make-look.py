#!/usr/bin/env python3
"""Makes data/look.gz: small pictures of all items a character can wear, so the program can recognise what is worn on one picture of the screen.
Needs numpy and opencv. Pictures belong to Grinding Gear Games; they come from
  1. the repoe-fork export of the game's files (https://github.com/repoe-fork/poe2), folder data/Art, unpacked to ART
  2. for uniques that are missing there: the catalogue of poe2-ledger (https://github.com/turlockmike/poe2-ledger), folder data/catalog
  3. MARKS: small patterns of the windows' own ornaments, measured on real pictures with tools/make-marks.py
  4. the signs of the game's font (Fontin by Jos Buivenga), regular and small caps
    python3 -I tools/make-look.py ART CATALOG GAMEDATA MARKS FONT-REGULAR FONT-SMALLCAPS"""
import sys, os, json, gzip, struct
import numpy as np, cv2
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); ART, CAT = sys.argv[1].rstrip('/') + '/', sys.argv[2].rstrip('/') + '/'
DATA = (sys.argv[3] if len(sys.argv) > 3 else os.environ.get('BUILDGUIDE_SOURCES', os.path.dirname(APP)) + '/gamedata/poe2-master/data').rstrip('/') + '/'
S = 16; DARK = np.array([12, 11, 11], np.float32)      # pixels per inventory cell; colour of an empty slot (blue, green, red)
# group: cells wide and high, classes of base items, classes of uniques
GROUPS = [('weapon', 2, 4, 'One Hand Sword|Two Hand Sword|One Hand Axe|Two Hand Axe|One Hand Mace|Two Hand Mace|Spear|Bow|Crossbow|Dagger|Claw|Staff|Warstaff|Wand|Sceptre|Flail|Talisman|Quiver|Shield|Focus|Buckler|TowerShield|CrestShield|Targe', 'Sword|Mace|Axe|Spear|Bow|Crossbow|Dagger|Claw|Staff|Warstaff|Wand|Sceptre|Flail|Talisman|Quiver|Shield|Focii|Focus|Buckler'),
          ('helmet', 2, 2, 'Helmet', 'Helmet'), ('chest', 2, 3, 'Body Armour', 'Body Armour'), ('gloves', 2, 2, 'Gloves', 'Gloves'), ('boots', 2, 2, 'Boots', 'Boots'), ('belt', 2, 1, 'Belt', 'Belt'),
          ('amulet', 1, 1, 'Amulet', 'Amulet'), ('ring', 1, 1, 'Ring', 'Ring'), ('flask', 1, 2, 'LifeFlask|ManaFlask', 'Flask'), ('charm', 1, 1, 'UtilityFlask', 'Charm')]

def load(p): return json.load(open(p, encoding='utf-8'))
files = {os.path.relpath(os.path.join(r, f), ART).lower(): os.path.join(r, f) for r, _, fs in os.walk(ART) for f in fs}
def picture(p):
    i = cv2.imread(p, cv2.IMREAD_UNCHANGED)
    if i is None: return None
    if i.ndim == 2: i = cv2.cvtColor(i, cv2.COLOR_GRAY2BGRA)
    if i.shape[2] == 3: i = np.dstack([i, np.full(i.shape[:2], 255, np.uint8)])
    a = i[..., 3:].astype(np.float32) / 255; return np.dstack([i[..., :3].astype(np.float32) * a, a])
def cells(p, iw, ih):
    """how many cells the picture covers: some long items are drawn on one column only, some large ones on fewer rows"""
    y, x = p.shape[:2]
    if abs(x / y * ih / iw - 1) < .15: return iw, ih
    return min(((a, b) for a in range(1, iw + 1) for b in range(1, ih + 1)), key=lambda c: (abs(np.log(x / y * c[1] / c[0])) > .15, -c[0] * c[1]))
def tile(p, iw, ih, w, h):
    """the item as the game draws it: stretched over its cells, in the middle of the slot"""
    iw, ih = cells(p, iw, ih); q = cv2.resize(p, (iw * S, ih * S), interpolation=cv2.INTER_AREA if p.shape[1] > iw * S else cv2.INTER_LINEAR); o = np.zeros((h * S, w * S, 4), np.float32)
    y, x = (h - ih) * S // 2, (w - iw) * S // 2; o[y:y + ih * S, x:x + iw * S] = q; return o[..., :3] + (1 - o[..., 3:]) * DARK

base, uni = load(DATA + 'base_items.json'), load(DATA + 'uniques.json'); extra = {i['nameEn']: i for i in load(CAT + 'catalog.json')['items'] if i['kind'] == 'unique'}
out = [struct.pack('<4sBB', b'LOOK', 1, S)]; total = 0; body = []; gone = []
def text(s): b = s.encode('utf-8'); n = len(b); return (bytes([n]) if n < 128 else bytes([n & 127 | 128, n >> 7])) + b
for name, w, h, bc, uc in GROUPS:
    rows = []; seen = {}
    for v in uni.values():
        if v['item_class'] not in uc.split('|'): continue
        c = extra.get(v['name']); p = files.get(v['visual_identity']['dds_file'].replace('.dds', '.png').lower()); iw, ih = (c['width'], c['height']) if c else (v['inventory_width'], v['inventory_height'])
        if not p and c: p = CAT + c['image']
        i = picture(p) if p else None
        if i is None: print('no picture:', v['name']); continue
        if iw > w or ih > h: print('too big:', v['name'], iw, ih); continue
        key = (p, v['name']); 
        if key in seen: continue
        seen[key] = 1; rows.append((v['name'], 1, tile(i, iw, ih, w, h)))
    own = {}      # many bases share one picture: then it has all their names, without those that only the smith makes
    for v in base.values():
        if v['item_class'] in bc.split('|') and v.get('visual_identity'): own.setdefault(v['visual_identity']['dds_file'], []).append(v)
    for d, l in own.items():
        p = files.get(d.replace('.dds', '.png').lower()); v = l[0]
        if not p: gone.append(name + ' ' + v['name']); continue
        i = picture(p); names = list(dict.fromkeys(x['name'] for x in l if '[DNT' not in x['name'])); names = [n for n in names if not n.startswith(('Runeforged ', 'Runemastered '))] or names
        if i is not None and names and v['inventory_width'] <= w and v['inventory_height'] <= h: rows.append(('|'.join(names), 0, tile(i, v['inventory_width'], v['inventory_height'], w, h)))
    n = len(rows); across = max(1, min(n, 1024 // (w * S))); down = (n + across - 1) // across; sheet = np.zeros((down * h * S, across * w * S, 3), np.float32) + DARK
    for k, (_, _, t) in enumerate(rows): y, x = k // across * h * S, k % across * w * S; sheet[y:y + h * S, x:x + w * S] = t
    jpg = cv2.imencode('.jpg', np.clip(sheet + .5, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 82, cv2.IMWRITE_JPEG_SAMPLING_FACTOR, cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444])[1].tobytes()
    b = text(name) + struct.pack('<BBHB', w, h, n, across) + b''.join(struct.pack('<B', u) + text(s) for s, u, _ in rows) + struct.pack('<I', len(jpg)) + jpg; body.append(b); total += n; print(name, n, 'pictures,', sum(u for _, u, _ in rows), 'uniques,', len(jpg) // 1024, 'KB')
marks = open(sys.argv[4], 'rb').read()

# the font, each sign 64 pixels to the em, softened as it is when drawn small
from PIL import Image, ImageFont, ImageDraw
def signs(path, chars, em=64):
    f = ImageFont.truetype(path, em, layout_engine=ImageFont.Layout.BASIC); o = [struct.pack('<B', len(chars))]
    for c in chars:
        im = Image.new('L', (em * 3, em * 2), 0); ImageDraw.Draw(im).text((em, em * 3 // 2), c, font=f, fill=255, anchor='ls'); a = cv2.GaussianBlur(np.asarray(im, np.float32), (0, 0), .8); y, x = np.nonzero(a > 2); x0, x1, y0, y1 = x.min(), x.max() + 1, y.min(), y.max() + 1
        o.append(struct.pack('<Hfbbbb', ord(c), f.getlength(c) / em, x0 - em, y0 - em * 3 // 2, x1 - x0, y1 - y0) + np.clip(a[y0:y1, x0:x1] + .5, 0, 255).astype(np.uint8).tobytes())
    return b''.join(o)
font = signs(sys.argv[5], "0123456789,/.%+-:LifeShdWarManpitRgc") + signs(sys.argv[6], "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789':,-()%"); print('font', len(font) // 1024, 'KB unpacked')
raw = b''.join(out) + struct.pack('<B', len(body)) + b''.join(body) + marks + font; gz = gzip.compress(raw, 9, mtime=0); open(APP + '/data/look.gz', 'wb').write(gz); print(total, 'pictures,', len(gz) // 1024, 'KB; bases without a picture:', '; '.join(gone))
