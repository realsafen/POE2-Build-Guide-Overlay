#!/usr/bin/env python3
"""Checks the build files. Exit code 1 when something is wrong. Gaps in Strength, Dexterity or Intelligence are listed, but are no error.
Run:  python3 -I tools/check-build.py [build.json ...]          without names: all builds of the guide and their packed copies"""
import json, gzip, base64, math, os, re, sys
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + '/'
def load(p): return json.load(open(p, encoding='utf-8'))
def plain(s): return s.replace('’', "'")
TREE = load(APP + 'data/tree.json'); NODE = {n[0]: n for n in TREE['nodes']}; CLASS = {c['name']: c for c in TREE['classes']}; LINK = {}
for a, b, *_ in TREE['edges']: LINK.setdefault(a, set()).add(b); LINK.setdefault(b, set()).add(a)
ITEMS = load(APP + 'data/items.json'); BASE = ITEMS['bases']; UNIQUE = set(ITEMS['uniques']); RUNE = {r[0]: r[2] for r in ITEMS['runes']}; AREA = {a[0]: a for a in load(APP + 'data/areas.json')}; GEM = {}
for g in load(APP + 'data/gems.json'):
    if g[0] not in GEM or 'Unique' not in g[1]: GEM[g[0]] = g
SLOTS = re.findall(r'"([^"]+)"', re.search(r'string\[\] All = \{([^}]*)\}', open(APP + 'src/Model.cs', encoding='utf-8').read()).group(1)); SHEET = ['fire', 'cold', 'lightning', 'chaos', 'str', 'dex', 'int', 'life', 'mana', 'shield', 'armour', 'evasion', 'spirit', 'speed', 'gold']
KINDS = {'quest', 'trial', 'change', 'buy', 'item', 'rune', 'gem', 'point', 'refund'}; ATTR = ('Strength', 'Dexterity', 'Intelligence')
LEVELS = [0, 3, 6, 10, 14, 18, 22, 26, 31, 36, 41, 46, 52, 58, 64, 66, 72, 78, 84, 90]          # character level for gem level 1 to 20
WITH_ITEM = {'Archmage', 'Shadow Illusion', 'Siren’s Scales'}      # skills an item brings along: only the item's own needs count
FIXED = {"Coward's Legacy": (-20, 20, 0), 'Gloomform': (0, 10, 0), 'Nightscale': (0, 0, 10), 'Greentusk': (0, 10, 0)}      # worst rolls of attributes that every copy has
SPIRIT = {'Herald of Ice': 30, 'Mana Remnants': 30, 'Withering Presence': 30, 'Ghost Dance': 30, 'Wind Dancer': 30, 'Berserk': 30, 'Eternal Rage': 100, 'Direstrike I': 20, 'Direstrike II': 40, 'Elemental Conflux': 60, 'Charge Regulation': 30}      # from the guide
EFFICIENT = {'Ghost Dance'}      # 20% quality: 20% more Reservation Efficiency
def extra(n): return NODE[n][7] if len(NODE[n]) > 7 else {}
def reach(have, root):
    seen = {root}; todo = [root]
    while todo:
        for y in LINK.get(todo.pop(), ()):
            if y in have and y not in seen: seen.add(y); todo.append(y)
    return seen
def needOf(level, percent):                    # Path of Building's rule for skill gems, patch 1.0
    r = int((5 + (level - 3) * 1.7) * (percent / 100) ** 0.9 + 0.5) + 4; return r if percent and r >= 8 else 0
def gives(lines, value=None):                  # Strength, Dexterity, Intelligence of some lines; value: the number for a # in the text
    r = [0, 0, 0]
    for s in lines:
        m = re.match(r'\+(\d+) to (.+)$', s) if value is None else re.match(r'\+(#) to (.+)$', s)
        if m:
            v = value if value is not None else int(m.group(1))
            for i, a in enumerate(ATTR):
                if a in m.group(2) or 'all Attributes' in m.group(2): r[i] += v
    return r

def check(path):
    b = load(path); wrong = []; hints = []; bad = wrong.append
    if b.get('format') != 1: bad('format')
    cls = CLASS.get(b['class']); ascName = {a['id']: a['name'] for a in cls['asc']}.get(b['ascendancy']); root = cls['start']; ascRoot = next((n for n in NODE if NODE[n][4] == 4 and extra(n).get('asc') == ascName), 0)
    if not ascName: bad('ascendancy ' + b['ascendancy'])
    if not 0 < len(b.get('notes', [])) <= 6: bad('notes: %d' % len(b.get('notes', [])))
    # ---- ids
    seen = {}; ids = set()
    for p in b['points']:
        k = ('r:' if p.get('out') else 'p:') + str(p['node']); seen[k] = seen.get(k, 0) + 1; ids.add(k + (':%d' % seen[k] if seen[k] > 1 else ''))
        if seen[k] > 2: bad('%s three times' % k)
    for kind, l in (('gear:', b['gear']), ('gem:', b['gems']), ('', b['steps'])):
        for x in l:
            if kind + x['id'] in ids: bad('id twice: ' + kind + x['id'])
            ids.add(kind + x['id'])
    # ---- points
    quest = [(s['level'], s['points']) for s in b['steps'] if s.get('points')]; spiritAt = [(s['level'], s['spirit']) for s in b['steps'] if s.get('spirit')]; have = {}; asc = set(); last = 0; at = {}; ascAt = {}; trialLevel = {int(s['id'][6:]): s['level'] for s in b['steps'] if s['kind'] == 'trial'}; perTrial = {}
    if sum(p for _, p in quest) != 24: bad('weapon set points: %d instead of 24' % sum(p for _, p in quest))
    if sum(p for _, p in spiritAt) != 100: bad('Spirit from quests: %d instead of 100' % sum(p for _, p in spiritAt))
    for p in b['points']:
        n = p['node']; v = NODE.get(n); level = p['level']; out = p.get('out'); name = '%d %s at %d' % (n, v[5] if v else '?', level)
        if not v: bad('no such point ' + name); continue
        if v[1] != p['id']: bad('id does not fit: ' + name)
        if level < last: bad('levels go back: ' + name)
        last = level
        if p.get('trial'):
            perTrial.setdefault(p['trial'], []).append(n); asc.add(n)
            if extra(n).get('asc') != ascName: bad('not of this ascendancy: ' + name)
            if not asc <= reach(asc, ascRoot): bad('ascendancy point hangs in the air: ' + name)
            if level != trialLevel.get(p['trial']): bad('trial %d is at another level: %s' % (p['trial'], name))
            continue
        if extra(n).get('asc'): bad('ascendancy point without trial: ' + name)
        if v[4] in (4, 5) or extra(n).get('quest'): bad('cannot be taken: ' + name)
        if out:
            if n not in have: bad('refund of a point he does not have: ' + name)
            have.pop(n, None)
        else:
            if n in have: bad('taken twice: ' + name)
            have[n] = (p.get('set', 0), p.get('pick', ''))
            if (v[4] == 6) != (p.get('pick', '') in ATTR): bad('pick: ' + name)
        for s in (1, 2):
            t = set(m for m in have if have[m][0] in (0, s))
            if not t <= reach(t, root): bad('cuts the tree apart (weapon set %d): %s' % (s, name)); break
        both = sum(1 for m in have.values() if m[0] == 0); sets = [sum(1 for m in have.values() if m[0] == s) for s in (1, 2)]; can = level - 1 + sum(q for l, q in quest if l <= level)
        if both + max(sets) > can: bad('%d points, only %d possible: %s' % (both + max(sets), can, name))
        if max(sets) > sum(q for l, q in quest if l <= level): bad('too many points for one weapon set: ' + name)
        if v[4] in (1, 2, 3) and not out and not p.get('why'): bad('no reason: ' + name)
        at[level] = dict(have)
    for k in (1, 2, 3, 4):
        if len(perTrial.get(k, [])) != 2: bad('trial %d gives %d points' % (k, len(perTrial.get(k, []))))
    big = [p for p in b['points'] if p['level'] == b['respec']['level'] and p.get('out')]
    if len(big) != b['respec']['pointsOut']: bad('respec: %d refunds, %d said' % (len(big), b['respec']['pointsOut']))
    before = {}; now = {}
    for l in range(1, 101): now = at.get(l, now); before[l] = now
    stay = [n for n in before[b['respec']['level'] - 1] if n in now and not any(p['node'] == n for p in big)]
    # ---- gear
    def slotRank(w): return (w['level'], b['gear'].index(w))
    for w in b['gear']:
        n = 'gear ' + w['id']
        if w['slot'] not in SLOTS: bad(n + ': slot ' + w['slot'])
        if w.get('base') and w['base'] not in BASE: bad(n + ': base ' + w['base'])
        if w.get('unique') and plain(w['name']) not in UNIQUE: bad(n + ': no such unique')
        if w.get('until') and w['until'] < w['level']: bad(n + ': until before level')
        if w.get('needLevel', 0) > w['level']: bad(n + ': needs level %d' % w['needLevel'])
        if w.get('buyAt', 0) > w['level']: bad(n + ': bought after it is worn')
        for r in w.get('runes', []):
            if plain(r) not in RUNE: bad(n + ': rune ' + r)
        if len(w.get('runes', [])) > w.get('sockets', 0): bad(n + ': more runes than sockets')
        if not w.get('price'): bad(n + ': no price')
        for s in w.get('stats', []):
            if s.get('good') and s['good'] < s['min']: bad(n + ': good below min')
            if STATS and not s['text'].startswith(('prop:', 'sum:', 'count:', 'Grants Skill')) and same(s['text']) not in STATS: bad(n + ': the game has no line "%s"' % s['text'])
        if w.get('search'):
            q = search(w['search']); want = plain(w['name']) if w.get('unique') else ''
            if q is None: bad(n + ': search link does not decode')
            elif q.get('name', '') != want and not (not want and 'name' not in q): bad(n + ': search is for "%s"' % q.get('name', ''))
            elif w.get('base') and q.get('type') and q['type'] != w['base']: bad(n + ': search is for base ' + q['type'])
        elif not w.get('runeOnly') and 'gold' not in w.get('price', ''): hints.append(n + ' has no search link')
    # ---- gems
    for g in b['gems']:
        n = 'gem ' + g['id']; i = GEM.get(plain(g['name']))
        if not i or i[1] != g['gem'] or i[2] == 'support': bad(n + ': skill')
        for s in g.get('supports', []):
            if GEM.get(plain(s), [0, 0, ''])[2] != 'support': bad(n + ': support ' + s)
        low = i[5] if i and g['name'] not in WITH_ITEM else 0; m = re.search(r'[Gg]em level (\d+)', g.get('note', ''))      # no gem is lower than the uncut gem that makes it
        if low and m and int(m.group(1)) < low: bad(n + ': the note says gem level %s, but the lowest uncut gem for it has %d' % (m.group(1), low))
        if low and g['level'] < LEVELS[low - 1]: bad(n + ': comes at level %d, but its lowest gem level %d needs level %d' % (g['level'], low, LEVELS[low - 1]))
        if len(set(g.get('supports', []))) != len(g.get('supports', [])) or len(g.get('supports', [])) > 5: bad(n + ': supports')
        for h in b['gems']:
            if h is not g and h['name'] == g['name'] and h['level'] <= g['level'] < (h.get('until') or 101) and h['level'] != g['level']: bad(n + ': the same skill twice at level %d' % g['level'])
    # ---- steps, targets, needs, texts
    for where, l in (('point', b['points']), ('gear', b['gear']), ('gem', b['gems']), ('step', b['steps'])):
        for x in l:
            if x.get('after') and x['after'] not in ids: bad('%s %s waits for %s, which isn\'t there' % (where, x.get('id'), x['after']))
    for s in b['steps']:
        n = 'step ' + s['id']; ar = s.get('area', '').split()
        if s['kind'] not in KINDS: bad(n + ': kind')
        for a in ar:
            if a not in AREA: bad(n + ': area ' + a)
        if ar and s.get('areaLevel') and ar[0] in AREA and s['kind'] == 'quest' and AREA[ar[0]][3] != s['areaLevel']: bad(n + ': area level %d, the game says %d' % (s['areaLevel'], AREA[ar[0]][3]))
        if ar and s.get('act') and AREA[ar[0]][2] != s['act']: bad(n + ': act')
    for t in b['targets']:
        for k in t['min']:
            if k not in SHEET: bad('target %d: %s' % (t['level'], k))
    for x in b['respec']['needs']:
        if x.get('step') and x['step'] not in ids: bad('need %s: no step %s' % (x['id'], x['step']))
        if x.get('from', 1) > b['respec']['level']: bad('need %s: reminds too late' % x['id'])
    if len({x['id'] for x in b['respec']['needs']}) != len(b['respec']['needs']): bad('need twice')
    def text(where, s, most):
        if len(s) > most: bad('%s: %d letters, at most %d: %s' % (where, len(s), most, s))
        if re.search(r"[!→]|\bdps\b|\be\.g\.|\bi\.e\.|\bES\b|\bres\b|(?<=[a-z])'(?=[a-z])", s): bad('%s: words or signs: %s' % (where, s))
    for l, first, most in (('steps', 'do', 45), ('gear', 'name', 45), ('gems', 'name', 45), ('points', 'why', 60), ('targets', 'why', 60)):
        for x in b[l]:
            w = l + ' ' + str(x.get('id', x['level'])); text(w, x.get(first, ''), most); text(w, x.get('why', ''), 60); text(w, x.get('note', ''), 90)
            if len(x.get('how', [])) > 4: bad(w + ': more than 4 lines')
            for h in x.get('how', []): text(w, h, 72)
    for x in b['respec']['needs']: text('need ' + x['id'], x['do'], 45); text('need ' + x['id'], x['why'], 60)
    for h in b['respec']['how'] + [b['respec']['do'], b['respec']['why']]: text('respec', h, 72)
    for h in b['notes']: text('note', h, 90)
    # ---- Strength, Dexterity, Intelligence at every level, with the worst rolls of the items in the list
    start = [cls['str'], cls['dex'], cls['int']]; gaps = {}; never = {}; top = max(p['level'] for p in b['points']); sheet = {}
    for level in range(1, top + 1):
        worn = {}
        for w in sorted(b['gear'], key=slotRank):
            if w['level'] <= level and not w.get('runeOnly') and level <= (w.get('until') or 100): worn[w['slot']] = w
        old = level == b['respec']['level']; names = [NODE[n][5] for n in list(before[level]) + [p['node'] for p in b['points'] if p.get('trial') and p['level'] <= level]]
        # places that a point or an item opens
        jewels = sum(1 for k in worn if k.startswith('Jewel')); sockets = sum(1 for n in before[level] if NODE[n][4] == 3) + sum(1 for w in b['gear'] if w['level'] <= level and 'Cadigan’s Epiphany' in w.get('runes', []))
        if jewels > sockets: bad('level %d: %d jewels, but only %d sockets' % (level, jewels, sockets))
        if any(k.startswith('Coin') for k in worn) and "Prospero's Blade" not in names: bad('level %d: a coin without Prospero’s Blade' % level)
        if 'Ring 3' in worn and 'Unfurled Finger' not in names: bad('level %d: a third ring without Unfurled Finger' % level)
        spirit = sum(v for l, v in spiritAt if l <= level); amulet = worn.get('Amulet', {})
        for w in worn.values():
            for t in w.get('stats', []): spirit += t['min'] * (1.25 if 'Mystic Attunement' in names and w is amulet else 1) if t['text'] == '+# to Spirit' else t['min'] * w.get('sockets', 0) if t['text'] == '+# to Spirit per Socket filled' else 0
        spirit = int(spirit * (0.75 if 'Reduced Spirit' in names else 1)); use = sum(sum(SPIRIT.get(x, 0) for x in [g['name']] + g.get('supports', [])) / (1.2 if g['name'] in EFFICIENT and 'Quality 20%' in g.get('note', '') else 1) for g in b['gems'] if g['level'] <= level <= (g.get('until') or 100)); cheaper = sum(int(m.group(1)) for n in before[level] if before[level][n][0] == 0 for t in NODE[n][6] for m in [re.match(r'(\d+)% increased Reservation Efficiency of (?:non-Minion )?Skills$', t)] if m); use = math.ceil(use / (1 + cheaper / 100))
        if use > spirit: gaps.setdefault(('Spirit', 'the auras', 0), []).append((level, spirit, use))
        nodes = before[level]; ring = 1.25 if any(NODE[n][5] == 'Mystic Attunement' and trialLevel[4] <= level for n in asc) else 1; more = 1.03 if ring > 1 else 1
        for side in (1, 2):
            got = list(start); pct = [0, 0, 0]
            for n, (s, pick) in list(nodes.items()) + [(p['node'], (0, '')) for p in b['points'] if p.get('trial') and p['level'] <= level]:
                if s not in (0, side): continue
                a = gives(NODE[n][6]); got = [x + y for x, y in zip(got, a)]
                if pick: got[ATTR.index(pick)] += 5
                for t in NODE[n][6]:
                    m = re.match(r'(\d+)% increased (Strength|Dexterity|Intelligence)$', t)
                    if m: pct[ATTR.index(m.group(2))] += int(m.group(1))
            for sl, w in worn.items():
                if sl in ('Weapon', 'Offhand') and side == 2 or 'set 2' in sl and side == 1: continue
                k = ring if sl.startswith(('Ring', 'Amulet')) else 1; own = [0, 0, 0]
                for st in w.get('stats', []): own = [x + y for x, y in zip(own, gives([st['text']], st['min']))]
                fixed = FIXED.get(plain(w['name'])) if w.get('unique') else None
                if fixed: own = [min(x, y) if y < 0 else max(x, y) for x, y in zip(own, fixed)]
                got = [x + y * k for x, y in zip(got, own)]
            got = [int(x * (more + p / 100)) for x, p in zip(got, pct)]; sheet[level, side] = got; ask = [[], [], []]
            for sl, w in worn.items():
                if sl in ('Weapon', 'Offhand') and side == 2 or 'set 2' in sl and side == 1: continue
                for i, k in enumerate(('str', 'dex', 'int')):
                    if w.get(k): ask[i].append((w[k], w['name']))
            sup = [0, 0, 0]
            for g in b['gems']:
                if not g['level'] <= level <= (g.get('until') or 100) or old and (g.get('until') or 100) == level: continue
                for s in g.get('supports', []): c = GEM[plain(s)][3]; sup['rgb'.index(c)] += 5 if c in 'rgb' else 0
                if g.get('set', 0) not in (0, side) or g['name'] in WITH_ITEM: continue
                m = re.search(r'[Gg]em level (\d+)(?: is enough until level (\d+), then up to level (\d+))?', g.get('note', '')); most = max(i + 1 for i, l in enumerate(LEVELS) if l <= level); gl = most
                if m: gl = min(most, int(m.group(3)) if m.group(3) and level >= int(m.group(2)) else int(m.group(1)))
                low = GEM[plain(g['name'])][5]; gl = max(gl, low)
                for i, w in enumerate(GEM[plain(g['name'])][4]):
                    r = needOf(LEVELS[gl - 1], w)
                    if r: ask[i].append((r, '%s level %d' % (g['name'], gl)))
                    if r > got[i] and gl == low and low > 1: never.setdefault((g['id'], ATTR[i], r), []).append((level, got[i]))      # not even the lowest one works
            for i in range(3):
                if sup[i]: ask[i].append((sup[i], 'supports'))
                for r, who in ask[i]:
                    if r > got[i]: gaps.setdefault((ATTR[i], who, side), []).append((level, got[i], r))
    for (gem, attr, need), l in never.items(): bad('gem %s: even its lowest level needs %d %s, from level %d to %d there are only %d' % (gem, need, attr, min(x for x, _ in l), max(x for x, _ in l), min(x for _, x in l)))
    return b, wrong, hints, gaps, sheet, len(stay)

def same(s): return re.sub(r'\s+', ' ', re.sub(r'\(?[+-]?\d+(?:\.\d+)?(?:-\d+(?:\.\d+)?)?\)?', '#', s.replace('+#', '#').replace('-#', '#'))).lower().rstrip('s')
def search(url):
    p = url.rsplit('/', 1)[1]
    try: return json.loads(gzip.decompress(base64.urlsafe_b64decode(p + '=' * (-len(p) % 4))))
    except Exception: return None
LINES = os.environ.get('BUILDGUIDE_SOURCES', os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))) + '/ref/PathOfBuilding-PoE2-dev/src/Data/'
def gameLines():
    """Every line an item can have, from the game's own tables, if they are on this machine."""
    p = LINES; out = set()
    for root, _, files in os.walk(p):
        for f in files:
            if f.startswith('Mod') or 'Uniques' in root or f == 'TradeSiteStats.lua':
                for s in re.findall(r'"([^"\n]{6,200})"', open(os.path.join(root, f), encoding='utf-8', errors='replace').read()) + (open(os.path.join(root, f), encoding='utf-8', errors='replace').read().split('\n') if 'Uniques' in root else []): out.add(same(re.sub(r'\{[^}]*\}', '', s)))
    return out
STATS = gameLines() if os.path.isdir(LINES) else set()

def main():
    files = sys.argv[1:] or [APP + 'builds/%s.json' % n for n in ('gloomswarm', 'shadow', 'monk')]; failed = False
    for f in files:
        b, wrong, hints, gaps, sheet, stay = check(f)
        if not sys.argv[1:]:
            z = APP + 'data/build-%s.gz' % b['id']
            if not os.path.exists(z) or json.loads(gzip.open(z).read()) != b: wrong.append('the packed copy is not the same')
        print('%s: %d points, %d items, %d gems, %d steps. %s' % (b['name'], len(b['points']), len(b['gear']), len(b['gems']), len(b['steps']), 'all right' if not wrong else '%d wrong' % len(wrong)))
        for w in wrong: print('  WRONG ' + w)
        for h in hints: print('  hint  ' + h)
        lines = {}
        for (a, who, side), l in gaps.items():
            run = []
            for x in l:                        # one line for levels in a row with the same numbers
                if run and x[0] == run[-1][1] + 1 and x[1:] == run[-1][2]: run[-1][1] = x[0]
                else: run.append([x[0], x[0], x[1:]])
            for f0, t0, (has, need) in run: lines.setdefault((f0, t0, a, has, need), {}).setdefault(who, set()).add(side)
        for (f0, t0, a, has, need), who in sorted(lines.items()): print('  gap   level %s: %d %s, needs %d for %s' % (f0 if f0 == t0 else '%d to %d' % (f0, t0), has, a, need, ' and '.join(k + (' (weapon set %d)' % min(v) if len(v) == 1 and min(v) else '') for k, v in who.items())))
        print('  Strength/Dexterity/Intelligence: ' + ', '.join('%d: %d/%d/%d' % ((l,) + tuple(sheet[l, 1])) for l in (8, 12, 20, 30, 41, 50, 58, 64, 65, 75, 80, 90) if (l, 1) in sheet))
        failed |= bool(wrong)
    return 1 if failed else 0
if __name__ == '__main__': sys.exit(main())
