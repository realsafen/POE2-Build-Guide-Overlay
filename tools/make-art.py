#!/usr/bin/env python3
"""Makes data/art.bin: the pictures that the pages show for skills, supports, uncut gems and items, and data/says.gz: one sentence for each skill and support.
All pictures belong to Grinding Gear Games. They come from
  1. the export of the game's files, https://github.com/repoe-fork/poe2 (EXPORT)
  2. LEDGER: https://github.com/turlockmike/poe2-ledger, for new uniques
  3. MORE: what is missing in both, from poe2db.tw. The file names are the path in the game with __ for /
Needs Pillow.   python3 tools/make-art.py EXPORT LEDGER MORE
art.bin isn't packed, so nothing of it has to be kept in memory: "ART1", number of pictures, length of the list, then for each: its place, name, width, height, length of its colours (jpg), length of its shape (png, grey; 0 = full square), then all pictures."""
import gzip, io, json, os, re, struct, sys
from PIL import Image
EX, LE, MO = [a.rstrip('/') + '/' for a in sys.argv[1:4]]; HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + '/'
load = lambda p: json.load(open(p, encoding='utf-8')); files = {}
for r, _, fs in os.walk(EX + 'data/Art'):
    for f in fs:
        if f.endswith('.png'): files[os.path.relpath(os.path.join(r, f), EX + 'data').lower()] = os.path.join(r, f)
c = load(LE + 'data/catalog/catalog.json')['items']; ledger = {v['nameEn'].replace('’', "'"): LE + 'data/catalog/' + v['image'] for v in (c if isinstance(c, list) else c.values()) if v.get('nameEn')}
def find(dds, name=''):
    if dds and dds.startswith('Art/'):
        p = files.get(dds[:-4].lower() + '.png') or files.get(dds[:-4].lower().replace('/4k/', '/') + '.png')
        if p: return p
        p = MO + dds.replace('/', '__')[:-4] + '.webp'
        if os.path.exists(p): return p
    return ledger.get(name) if name and os.path.exists(ledger.get(name, '')) else None
key = lambda s: s.replace('’', "'").lower(); art, lost = {}, []
def put(k, p, w, h, full=False):
    i = Image.open(p).convert('RGBA')
    if not full: i = i.crop(i.getbbox() or (0, 0, 1, 1))
    r = min(w / i.width, h / i.height, 1 if not full else 9); i = i.resize((max(1, round(i.width * r)), max(1, round(i.height * r))), Image.LANCZOS); a = i.getchannel('A'); shape = b''
    ground = Image.new('RGB', i.size, (34, 34, 38)); ground.paste(i, mask=a); col = io.BytesIO(); rgb = i.convert('RGB')
    solid = Image.composite(rgb, ground, a.point(lambda v: 255 if v > 40 else 0)); solid.save(col, 'JPEG', quality=78, subsampling=0 if w < 70 else 2, optimize=True)      # colours to the very edge, or a dark rim shows
    if a.getextrema()[0] < 250: m = io.BytesIO(); a.quantize(32).convert('L').save(m, 'PNG', optimize=True); shape = m.getvalue()
    art[k] = (i.width, i.height, col.getvalue(), shape)
G, B, U, K = (load(EX + 'data/' + n + '.json') for n in ('skill_gems', 'base_items', 'uniques', 'skills')); ours = load(HERE + 'data/items.json'); names = {x[0] for x in load(HERE + 'data/gems.json')}; says = {}
clean = lambda s: re.sub(r'\s+', ' ', re.sub(r'\[([^\]|]*)\|?([^\]]*)\]', lambda m: m[2] or m[1], s or '')).strip()
for v in sorted(G.values(), key=lambda v: 'Unique' in v['base_item']['id']):
    n = v['base_item']['display_name']
    if n not in names or 'gem:' + key(n) in art: continue
    p = find(v.get('icon_dds_file')); full = p is not None
    if not p: p = find((B.get(v['base_item']['id'], {}).get('visual_identity') or {}).get('dds_file'), n)
    if p: put('gem:' + key(n), p, 64, 64, full)
    else: lost.append(n)
    t = clean(v.get('support_text')) or next((clean((K.get(s, {}).get('active_skill') or {}).get('description')) for s in v.get('grants_skills') or []), '')
    if t: says[key(n)] = t if len(t) <= 260 else t[:t[:260].rfind('.') + 1] or t[:255].rsplit(' ', 1)[0] + '…'
look = {b['name']: b['visual_identity']['dds_file'] for b in B.values() if b.get('visual_identity') and b.get('name')}
for k, n in (('cut:skill', 'Uncut Skill Gem'), ('cut:support', 'Uncut Support Gem'), ('cut:spirit', 'Uncut Spirit Gem')): put(k, find(look[n]), 64, 64)
for k, n in (('coin:divine', 'Divine Orb'), ('coin:chaos', 'Chaos Orb'), ('coin:exalted', 'Exalted Orb')): put(k, find(look[n]), 48, 48)
NOT = re.compile('Currency|Gem|Fishing|Map|Quest|Relic|Tablet|Key|Omen|Incub|Rune|SoulCore|Logbook|Waystone|Fragment', re.I); size = lambda w, h: (96, 144) if (w, h) == (2, 3) else (72, 144) if h >= 4 or (w, h) == (1, 3) else (88, 88) if (w, h) == (2, 2) else (96, 48) if (w, h) == (2, 1) else (48, 96) if (w, h) == (1, 2) else (64, 64)
dims = {b['name']: (b.get('inventory_width', 1), b.get('inventory_height', 1)) for b in B.values() if b.get('name')}
for n, v in ours['bases'].items():
    if NOT.search(v[0]) or n not in look: continue
    p = find(look[n], n)
    if p: put('item:' + key(n), p, *size(*dims[n]))
    else: lost.append(n)
seen = {v['name']: v for v in U.values()}
for n in ours['uniques']:
    v = seen.get(n) or seen.get(n.replace("'", '’')); p = find(v['visual_identity']['dds_file'] if v else '', n) or ledger.get(n)
    if p and os.path.exists(p): put('item:' + key(n), p, *size(v['inventory_width'], v['inventory_height']) if v else (88, 88))
    else: lost.append(n)
same, out, head = {}, io.BytesIO(), io.BytesIO(); s16 = lambda n: struct.pack('<H', n)      # the same picture for two names is kept once
for k, (w, h, a, b) in sorted(art.items()):
    if (a, b) not in same: same[(a, b)] = out.tell(); out.write(a); out.write(b)
    e = k.encode(); head.write(bytes([len(e)]) + e + s16(w) + s16(h) + struct.pack('<III', same[(a, b)], len(a), len(b)))
def pack(name, raw):
    with open(HERE + 'data/' + name + '.gz', 'wb') as f, gzip.GzipFile('', 'wb', 9, f, 0) as z: z.write(raw)
open(HERE + 'data/art.bin', 'wb').write(b'ART1' + struct.pack('<II', len(art), len(head.getvalue())) + head.getvalue() + out.getvalue()); pack('says', '\n'.join(k + '\t' + v for k, v in sorted(says.items())).encode())
print(len(art), 'pictures,', len(same), 'different,', out.tell() >> 10, 'KB;', len(says), 'sentences; without one:', len(lost), lost[:40])
