#!/usr/bin/env python3
"""Turns the player's own guide (G1.json, G2.json, G3.json) into builds/gloomswarm.json, builds/shadow.json and builds/monk.json, and packs them into data/build-*.gz.
Run:  python3 -I tools/make-builds.py          then  python3 -I tools/check-build.py
Order of the points, quests, links and prices come from the guide. Written by hand here: short reasons, item needs, levels after 65, picks of the attribute points."""
import json, gzip, base64, io, os, re
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + '/'; GUIDE = os.environ.get('BUILDGUIDE_SOURCES', os.path.dirname(APP[:-1])) + '/'      # there: G1.json, G2.json and G3.json, the data of the web guide
def load(p): return json.load(open(p, encoding='utf-8'))
def plain(s): return s.replace('’', "'")

TREE = load(APP + 'data/tree.json'); NODE = {n[0]: n for n in TREE['nodes']}; LINK = {}
for a, b, *_ in TREE['edges']: LINK.setdefault(a, set()).add(b); LINK.setdefault(b, set()).add(a)
ITEMS = load(APP + 'data/items.json'); BASE = ITEMS['bases']; AREAS = {a[0]: a for a in load(APP + 'data/areas.json')}
GEM = {}
for g in load(APP + 'data/gems.json'):
    if g[0] not in GEM or 'Unique' not in g[1]: GEM[g[0]] = g
def extra(n): return NODE[n][7] if len(NODE[n]) > 7 else {}
def asc(n): return bool(extra(n).get('asc'))

# ---- small helpers for the hand-written parts --------------------------------------------------------------------
def link(name='', base='', category='', stats=None, level=0, **equipment):
    """A search on the trade site, packed the way the guide's own links are (the site takes gzip, base64url)."""
    q = {'status': {'option': 'securable'}}
    if name: q['name'] = plain(name)
    if base: q['type'] = base
    q['stats'] = [{'type': 'and', 'filters': [{'id': k, 'value': {'min': v}} for k, v in (stats or {}).items()]}]; f = {}
    if category or name: f['type_filters'] = {'filters': dict(([('category', {'option': category})] if category else []) + ([('rarity', {'option': 'unique'})] if name else []))}
    if equipment: f['equipment_filters'] = {'filters': {k: {'min': v} for k, v in equipment.items()}}
    if level: f['req_filters'] = {'filters': {'lvl': {'max': level}}}
    q['filters'] = f; return pack(q)
def unpack(url): p = url.rsplit('/', 1)[1]; return json.loads(gzip.decompress(base64.urlsafe_b64decode(p + '=' * (-len(p) % 4))))
def pack(q):
    b = io.BytesIO()
    with gzip.GzipFile(fileobj=b, mode='wb', compresslevel=9, mtime=0) as z: z.write(json.dumps(q, separators=(',', ':')).encode())
    return 'https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast/' + base64.urlsafe_b64encode(b.getvalue()).decode().rstrip('=')
ATTRIBUTE = {'Strength': 'explicit.stat_4080418644', 'Dexterity': 'explicit.stat_3261801346', 'Intelligence': 'explicit.stat_328541901'}
def relink(url, level=0, more=None, **equipment):
    """The guide's search, only for items that can be worn at this level, with attributes or other lines on top (more) and other limits for evasion or energy shield (0 takes a limit out)."""
    q = unpack(url); f = q.setdefault('filters', {}); e = f.get('equipment_filters', {}).get('filters', {}); q['stats'][0]['filters'] += [{'id': ATTRIBUTE.get(k, k), 'value': {'min': v}} for k, v in (more or {}).items()]
    if level: f['req_filters'] = {'filters': {'lvl': {'max': level}}}
    for k, v in equipment.items():
        if v: e[k] = {'min': v}
        else: e.pop(k, None)
    return pack(q)
def st(text, least, good=0, nice=False, sure=False):
    """sure: a unique with random lines, not every copy has this one."""
    d = {'text': text, 'min': least}
    if good: d['good'] = good
    if nice: d['nice'] = True
    if sure: d['sure'] = True
    return d
def nice(text, least, good=0): return st(text, least, good, True)
def wear(id, slot, level, name, why, base='', until=0, unique=False, must=False, how=(), stats=(), runes=(), sockets=0, price='', search='', buy=0, need=None, after=''):
    """need: (level, Str, Dex, Int) when the base says nothing or can be any. after: the id of a step that has to be done first."""
    b = BASE.get(base); nl, s, d, i = need or ((max(b[5], b[1]), b[2], b[3], b[4]) if b else (0, 0, 0, 0))
    if base and not b and not need: raise SystemExit('unknown base ' + base)
    w = {'id': id, 'slot': slot, 'level': level}
    for k, v in (('until', until), ('name', name), ('base', base), ('unique', unique), ('must', must), ('why', why), ('how', list(how)), ('needLevel', nl if nl > 1 else 0), ('str', s), ('dex', d), ('int', i), ('stats', list(stats)), ('runes', list(runes)), ('sockets', sockets), ('price', price), ('search', search), ('buyAt', buy), ('after', after)):
        if v: w[k] = v
    return w
def rune(id, slot, level, name, why, runes, sockets, until=0, how=(), price='', buy=0): w = wear(id, slot, level, name, why, until=until, how=how, runes=runes, sockets=sockets, price=price, buy=buy); w['runeOnly'] = True; return w
def skill(id, name, level, supports, why, until=0, set=0, note='', must=True, after=''):
    g = {'id': id, 'name': name, 'gem': GEM[plain(name)][1], 'level': level}
    for s in supports: GEM[plain(s)]
    for k, v in (('until', until), ('set', set), ('supports', supports), ('why', why), ('note', note), ('must', must), ('after', after)):
        if v: g[k] = v
    return g
def step(id, kind, level, do, why='', how=(), must=False, **more):
    s = {'id': id, 'kind': kind, 'level': level, 'do': do}
    for k, v in [('why', why), ('how', list(how)), ('must', must)] + list(more.items()):
        if v: s[k] = v
    return s

# ---- the passive points ------------------------------------------------------------------------------------------
def reach(have, root):
    seen = {root}; todo = [root]
    while todo:
        for y in LINK.get(todo.pop(), ()):
            if y in have and y not in seen: seen.add(y); todo.append(y)
    return seen
def points(guide, root, trials, picks, why, sets, late1=0, second=(), spare=None, at=65, after=None):
    """Every point in the order in which it is taken or given back. Refunds come as early as they can, but never cut others off.
    late1: the guide counts one point too many, so this one waits until 66 and all later ones come a level later.
    second: a new order for the points of weapon set 2. In the guide's order four of them hang in the air at 65.
    spare: level -> a point (or several) for which the guide's list has no use, and which the finished tree keeps.
    at: the level of the big change. after: point -> the id of a step that has to be done first."""
    L, T = guide['lvl'], guide['tree']; until = dict(L['until']); out = []; have = {}      # have: node -> weapon set
    quest = [(q[2], 2) for q in L['quests'] if q[5] == '2 weapon set points']
    def budget(level): return level - 1 + sum(p for a, p in quest if a <= level)
    def used(): return sum(1 for v in have.values() if v == 0) + max(sum(1 for v in have.values() if v == s) for s in (1, 2))
    def whole(nodes): return all(set(n for n in nodes if nodes[n] in (0, s)) <= reach(set(n for n in nodes if nodes[n] in (0, s)), root) for s in (1, 2))
    def entry(n, level, **more):
        e = {'node': n, 'id': NODE[n][1], 'level': level}
        for k, v in more.items():
            if v: e[k] = v
        out.append(e)
    def take(n, level, s=0, pick=''):
        if NODE[n][4] == 6 and not pick: raise SystemExit('no pick for %d' % n)
        have[n] = s; entry(n, level, pick=pick, why=(why.get(n) if level < at or not pick else '') or reason.get(pick, ''), set=s, after=(after or {}).get(n, ''))
        if not whole(have) or used() > budget(level): raise SystemExit('point %d at %d: %s' % (n, level, 'too many points' if whole(have) else 'not connected'))
    def refund(n, level): del have[n]; entry(n, level, out=True, why=picks['out'].get(level, ''))
    def free(n): t = dict(have); del t[n]; return whole(t)
    def trial(k):
        for n in trials[k][1:]: entry(n, trials[k][0], why=why.get(n, ''), trial=k)
    early = {int(k): v for k, v in dict(L['attrOf']).items()}; early.update(picks['levelling']); late = {int(k): v for k, v in T['attr'].items()}; late.update(picks['finished']); reason = picks['why'][0]
    # up to the big change
    for level in range(2, at + 1):
        todo = [n for n, l in L['order'] if l == level]; back = [n for n in until if until[n] == level]
        while todo or back:
            n = next((n for n in back if free(n)), None)
            if n is not None: back.remove(n); refund(n, level); continue
            n = todo.pop(0); take(n, level, pick=early.get(n, ''))
        more = (spare or {}).get(level, ())
        for n in more if isinstance(more, tuple) else (more,): take(n, level)
        for k in trials:
            if trials[k][0] == level < at: trial(k)
    # the big change: refund what is in nobody's way, build the new connection, refund the old bridges, take the rest
    level = at; reason = picks['why'][1]; new = [(n, l + 1 if late1 and (l > at or n == late1) else l) for n, l in T['order'] if not asc(n)]
    if second: free2 = sorted(l for n, l in new if n in second); new = [x for x in new if x[0] not in second] + list(zip(second, [max(at, l) for l in free2])); assert set(second) == {n for n in sets if sets[n] == 2}
    aim = {n: sets.get(n, 0) for n, l in new if l <= at}
    keep = [n for n in have if aim.get(n) == 0]; back = sorted((n for n in have if n not in keep), key=lambda n: -[m for m, l in L['order']].index(n)); todo = [n for n, l in new if l <= at and n not in keep]; gone = len(back)
    def refunds():
        again = True
        while again:
            again = False
            for n in list(back):
                if free(n): back.remove(n); refund(n, level); again = True
    refunds(); bridges = list(back); there = {n for n in todo if not sets.get(n)} | set(keep); way = []      # way: the fewest new points that connect all the old ones that stay
    while True:
        done = set(n for n in reach(set(way) | set(keep), root)); lost = [n for n in keep if n not in done]
        if not lost: break
        came = {n: None for n in done}; line = [n for n in [root] + way + keep if n in done]; hit = None
        for n in line:
            for y in sorted(LINK.get(n, ())):
                if y in there and y not in came:
                    came[y] = n; line.append(y)
                    if y in lost: hit = y; break
            if hit: break
        path = []
        while hit not in done: path.append(hit); hit = came[hit]
        way += [n for n in reversed(path) if n not in keep]
    for n in way: todo.remove(n); take(n, level, 0, late.get(n, ''))
    refunds(); assert not back
    while todo: n = todo.pop(0); take(n, level, sets.get(n, 0), late.get(n, ''))
    if trials[3][0] >= at: trial(3)
    more = [x for x in new if x[1] > at]
    for l in sorted({l for n, l in more} | {trials[4][0]}):
        for n in [n for n, k in more if k == l]: take(n, l, sets.get(n, 0), late.get(n, ''))
        if l == trials[4][0]: trial(4)
    for e in out:
        if NODE[e['node']][4] in (1, 2, 3) and not e.get('out') and not e.get('why'): raise SystemExit('no reason for %d %s' % (e['node'], NODE[e['node']][5]))
    return out, gone, len(keep), len(bridges)

# ---- what all builds share ----------------------------------------------------------------------------------------
QUEST_AREA = {'q0': 'G1_2', 'q1': 'G1_11', 'q2': 'G1_12', 'q3': 'G1_13_1', 'q4': 'G1_15', 'q5': 'G2_4_1', 'q6': 'G2_6', 'q8': 'G2_8', 'q9': 'G2_9_2', 'q10': 'G3_3', 'q11': 'G3_4', 'q12': 'G3_6_1', 'q14': 'G3_7', 'q15': 'G3_16', 'q16': 'G4_3_1',
              'q17': 'G4_5_1', 'q18': 'G4_4_1', 'q19': 'G4_2_2', 'q20': 'G4_4_2', 'q21': 'G4_4_2', 'q22': 'G5_3_1', 'q23': 'G5_6', 'q24': 'G5_8_2', 'q25': 'G5_4', 'q26': 'G6_5', 'q27': 'G6_6_1 G6_6_2 G_Endgame_Town'}
SEKHEMAS = ' '.join(k for k in AREAS if k == 'G2_13' or k.startswith('Sanctum_')); CHAOS = 'G3_10_Airlock G3_10'
# id: (what to do, more lines). The words of the guide, cut to fit.
QUEST = {'q0': ('Kill Beira of the Rotten Pack', []), 'q1': ('Kill The Crowbell', []), 'q2': ('Kill the King in the Mists', ['Light the altars first.']), 'q3': ('Bring Una her lute', ['You find the lute in the Ogham Farmlands. Una is in town.']), 'q4': ('Kill Candlemass', []),
         'q5': ('Kill Kabala, Constrictor Queen', ['Kill enemies in Keth until the Kabala relic drops too.', 'You need it in the Valley of the Titans.']), 'q6': ('Put two relics on the altar', ['Kabala’s relic is from Keth.', 'The Sun Clan relic is from the Bone Pits.', 'Pick more charm charges.']), 'q8': ('Bring Shambrin the Final Letter', ['You find the letter in Deshar.']),
         'q9': ('Touch the shrine of the Sisters of Garukhan', []), 'q10': ('Kill Mighty Silverfist', []), 'q11': ('Bring the venom to Servi', []), 'q12': ('Kill Blackjaw, the Remnant', []), 'q14': ('Kill Ignagduk, the Bog Witch', []), 'q15': ('Use the Sacrificial Heart on the altar', ['The heart drops in Aggorat. Use it on the Blood Sacrifice altar.']),
         'q16': ('Kill the Great White One', ['Bring the fin to Kaimana.', 'Pick the 30% defences.']), 'q17': ('Ask the Goddess of Justice', ['Pick life from flasks. You can change it later.']), 'q18': ('Pay your respects in the Silent Hall', []), 'q19': ('Kill Captain Hartlin, then Omniphobia', ['Use the tome from Tujen.']),
         'q20': ('Beat Yama the White', ['Hand in his Silver Coin at Navali.']), 'q21': ('Do the three small tests', ['Pick the resistance you are missing, 5% in each test.']), 'q22': ('Destroy the roach nests', ['The nests are on the waterwheel.', 'Then drink the vial from Elwynian.']), 'q23': ('Kill Thrax, bring Veronica back', ['Take her to the Hideaway.']),
         'q24': ('Destroy the Heart of the Blight', []), 'q25': ('Kill Armando, the Showman', []), 'q26': ('Kill Oriana, the Fractured', []), 'q27': ('Kill The Beast, then talk to Doryani', ['It hits with fire, cold and lightning: get all three high first.', 'The points come from Doryani in the Ziggurat Refuge.'])}
CLICK = {'q0': 'the Head of the Winter Wolf', 'q2': 'the Gembloom Skull', 'q4': 'Candlemass’ Essence', 'q12': 'the Flame Core', 'q14': 'the Gemrot Skull', 'q24': 'the Gemcrust Skull'}      # what he gets there, and has to right-click in his bag
BONUS = {'q21': '+5% resistance, three times'}      # clearer words than in the guide
def quests(guide, spirit, more):
    """Quests with a permanent bonus, from the guide's list. spirit: what the Spirit of that quest is for."""
    out = []
    for id, act, area, where, what, reward, need in guide['lvl']['quests']:
        if id not in QUEST_AREA: continue
        do, how = QUEST[id]; how = list(how)
        if id in more: reward, how = more[id]; how = [how]
        s = {'area': QUEST_AREA[id], 'areaLevel': AREAS[QUEST_AREA[id].split()[0]][3], 'act': act}; m = re.match(r'(\d+) weapon set points$|(\d+) Spirit$', reward)
        if m and m.group(1): s['points'] = int(m.group(1)); why = '2 weapon set points'; how.append('Got a book or a skull? Use it in your bag, only then it counts.')
        elif m: s['spirit'] = int(m.group(2)); why = spirit[id]
        else: s['bonus'] = BONUS.get(id, reward); why = s['bonus'] + ', for good'
        if id in CLICK: how.append('Right-click ' + CLICK[id] + ' in your bag, then it counts.')
        out.append(step(id, 'quest', area, do, why, how, True, **s))      # all of them: every one is a bonus for good, and he wants a warning when one is left behind
    return out
RES = 'pseudo.pseudo_total_elemental_resistance'; MANA = 'pseudo.pseudo_total_mana'; CHEAP = 'a few exalted'
def flasks():
    """The guide: new flasks in each town. These are four of the bigger sizes, so it reminds four times and not nine."""
    out = []
    for l, size in ((10, 'Greater'), (23, 'Giant'), (40, 'Gargantuan'), (60, 'Ultimate')):
        a = 'an ' if size == 'Ultimate' else 'a '; how = ['A vendor in town sells it for gold.']
        out.append(wear('life-flask-%d' % l, 'Life flask', l, a + size + ' Life Flask', 'Gives back more life than the old one', size + ' Life Flask', how=how, price='a little gold')); out.append(wear('mana-flask-%d' % l, 'Mana flask', l, a + size + ' Mana Flask', 'With Midnight Braid every use also gives Arcane Surge', size + ' Mana Flask', how=how, price='a little gold'))
    return out
def levelling(guide, amulets, last, end=64):
    """Gear for level 1 to 64. The same in all guides, apart from the amulet. last: until when he keeps Agnar. end: the last level before the big change."""
    buy = {b[0]: b[5] for b in guide['lvl']['buy']}; colder = 'Hits with this Weapon have # to # Added Cold Damage per Player Level'; other = ['Any other pair works too.']
    return [
        wear('weapon-redbeak', 'Weapon', 1, 'Redbeak', 'Your weapon until Agnar, one in each hand', 'Shortsword', 8, True, True, price='up to 5 exalted each', search=buy['2 Redbeak'], buy=1),
        wear('offhand-redbeak', 'Offhand', 1, 'Redbeak', 'One for each hand', 'Shortsword', 8, True, True, price='up to 5 exalted each', search=buy['2 Redbeak'], buy=1),
        wear('helmet-caelyn', 'Helmet', 1, 'Wings of Caelyn', 'Dexterity for your green supports', 'Rusted Greathelm', 26, True, how=['Any other helmet works too.'], stats=[nice('+# to Dexterity', 20, 30)], price='up to 5 exalted', search=buy['Wings of Caelyn, Northpaw, Jarngreipr'], buy=1),
        wear('gloves-northpaw', 'Gloves', 1, 'Northpaw', 'Extra damage for the first levels', 'Suede Bracers', 5, True, how=other, price='up to 5 exalted', search=link('Northpaw', 'Suede Bracers'), buy=1),
        wear('boots-seven', 'Boots', 1, 'Seven-League Step', 'You run a third faster than without boots', 'Featherweight Boots', end, True, how=['A corrupted pair with 37% speed costs about 8 chaos and is fine.', 'A pair with 40% speed costs about 18 chaos.'], stats=[st('#% increased Movement Speed', 37, 40)], price='up to 18 chaos', search=buy['Seven-League Step'], buy=1),
        wear('belt-midnight', 'Belt', 1, 'Midnight Braid', '10 to 15% to all resistances, mana when you are hit', 'Linen Belt', end, True, stats=[nice('+#% to all Elemental Resistances', 10, 15)], price='up to 5 exalted', search=buy['Midnight Braid'], buy=1),
        wear('ring1-blackheart', 'Ring 1', 1, 'Blackheart', '3 to 6% damage', 'Iron Ring', 11, True, stats=[nice('Adds # to # Chaos Damage to Attacks', 6, 8)], price='up to 5 exalted each', search=buy['2 Blackheart'], buy=1),
        wear('ring2-blackheart', 'Ring 2', 1, 'Blackheart', '3 to 6% damage', 'Iron Ring', 39, True, stats=[nice('Adds # to # Chaos Damage to Attacks', 6, 8)], price='up to 5 exalted each', search=buy['2 Blackheart'], buy=1),
        wear('chest-foxshade', 'Chest', 4, 'Foxshade', 'The cheap chest. Fast while your life is full', 'Quilted Vest', end, True, how=['Skip it if you have The Wanderer.'], stats=[nice('+# to Dexterity', 20, 30)], price='up to 5 exalted', search=buy['Foxshade'], buy=1),
        wear('chest-wanderer', 'Chest', 5, 'The Wanderer', '1% to all resistances for every waypoint you touched', 'Leather Vest', end, True, how=['Too expensive? Keep Foxshade and skip this.', 'You can wear it from level 1. It also gives more experience.', 'In Act 4 to 6 you are about 60% tougher than with Foxshade.', 'You can sell it again at level %d.' % (end + 1)], price='about 5 div', search=buy['The Wanderer'], buy=1),
        wear('gloves-jarngreipr', 'Gloves', 6, 'Jarngreipr', 'Life and attack speed', 'Ringmail Gauntlets', 15, True, how=other, stats=[nice('#% increased Attack Speed', 4, 8)], price='up to 5 exalted', search=link('Jarngreipr', 'Ringmail Gauntlets'), buy=1),
        wear('charm1-stone', 'Charm 1', 8, 'a Stone Charm', 'Against stun', 'Stone Charm', price=CHEAP, search=link(base='Stone Charm')),
    ] + amulets + [
        wear('weapon-agnar', 'Weapon', 9, 'Agnar', 'Your weapon from level 9 to %d' % (end + 1), 'Vampiric Longsword', last, True, True, how=['It must say “Vampiric Longsword” and “Requires Level 9”.', 'The “Runemastered” one needs level 65: do not buy it.', 'A bad roll costs 20% damage, so a cheap one is fine.'],
             stats=[nice(colder, 3.5, 5.5), nice('+#% to Critical Hit Chance', 5, 8)], price='up to 2.5 div', search=buy['Agnar'], buy=1),
        wear('ring1-polcirkeln', 'Ring 1', 12, 'Polcirkeln', 'Chilled enemies shatter, so Herald of Ice explodes more', 'Sapphire Ring', end, True, stats=[nice('+# to Strength', 10, 15), nice('#% increased Cold Damage', 20, 30)], price='up to 5 exalted', search=buy['Polcirkeln'], buy=9),
        wear('gloves-lochtonial', 'Gloves', 16, 'Lochtonial Caress', '7% damage and 11% toughness', 'Tempered Mitts', end, True, how=['Boar Idol in the socket gives 1 Rage per hit, about 8 exalted.'], stats=[nice('#% increased Skill Speed', 10, 15)], runes=['Boar Idol'], sockets=1, price='up to 5 exalted', search=buy['Lochtonial Caress'], buy=13),
        wear('charm2-antidote', 'Charm 2', 24, 'an Antidote Charm', 'Against poison', 'Antidote Charm', end, price=CHEAP, search=link(base='Antidote Charm')),
        wear('helmet-thrillsteel', 'Helmet', 27, 'Thrillsteel', '11% damage and faster running', 'Spired Greathelm', end, True, how=['Stag Idol goes into the socket, about 8 exalted.'], runes=['Stag Idol'], sockets=1, price='up to 3 chaos', search=buy['Thrillsteel'], buy=23),
        rune('weapon-agnar-runes', 'Weapon', 30, 'Agnar', '23% damage', ['Greater Glacial Rune'] * 3, 3, last, ['No socket? An Artificer’s Orb adds one (1 exalted).'], 'about 1 exalted each', 26),
        wear('ring2-sapphire', 'Ring 2', 40, 'a rare Sapphire Ring', 'Fire and cold resistance, added damage', 'Sapphire Ring', end, stats=[st('sum:fire resistance', 20), st('sum:cold resistance', 20)], price='up to 1 chaos', search=link(base='Sapphire Ring', category='accessory.ring', stats={'pseudo.pseudo_total_fire_resistance': 20, 'pseudo.pseudo_total_cold_resistance': 20}, level=40), buy=37),
        wear('weapon2-greentusk', 'Weapon set 2', 41, 'Greentusk', 'Only for Engage: every stab gives charges', 'Sanctuary Sword', 0, True, True, how=['Cheaper: set the trade site to “In Person” and message a seller.', 'That way they cost about 1 chaos each instead of 8 to 12.'], stats=[nice('#% increased Attack Speed', 10, 15)], price='up to 12 chaos each', search=buy['2 Greentusk'], buy=30),
        wear('offhand2-greentusk', 'Offhand set 2', 41, 'Greentusk', 'One for each hand', 'Sanctuary Sword', 0, True, True, stats=[nice('#% increased Attack Speed', 10, 15)], price='up to 12 chaos each', search=buy['2 Greentusk'], buy=30),
    ] + flasks()
def anoint(name, what, oils): return ['Put %s on it: %s.' % (name, oils), '%s: %s.' % (name, what)]
SPIN = [('bloodied-blade', 'Bloodied Blade', 1, 40, 0), ('charged-slash', 'Charged Slash', 1, 40, 0), ('herald-of-ice', 'Herald of Ice', 11, 65, 0), ('freezing-mark', 'Freezing Mark', 22, 65, 0), ('engage', 'Engage', 41, 65, 2), ('eviscerate', 'Eviscerate', 41, 65, 1)]
def levellingGems(guide, notes, end=64, mark=22):
    """Skills of the levelling part: names, levels and the order of the supports straight from the guide. At the big change the new ones take over, so the old ones end the level before (end)."""
    rows = {g[0]: g for g in guide['lvl']['gems']}; out = []; whys = {'bloodied-blade': 'Starts the spin. Hold it first', 'charged-slash': 'Does the damage. Hold it while Bloodied Blade runs', 'herald-of-ice': 'Always on, 30 Spirit. Frozen enemies explode', 'freezing-mark': 'Optional, only for bosses', 'engage': 'Fills your charges', 'eviscerate': 'Does the damage, uses the charges'}
    for id, name, a, b, set in SPIN:
        g = rows[name]; assert (g[1], g[2]) == (a, b); out.append(skill(id, name, mark if id == 'freezing-mark' else a, g[3], whys[id], end if b > 64 else b, set, notes.get(id, ''), id != 'freezing-mark'))
    return out
def gemLevels(first):
    """When the two main skills can go up. The levels are the guide's (glv), 3 waits for the first Strength."""
    out = []
    for l, n in ((3, 2), (first, 3), (10, 4), (14, 5), (18, 6), (22, 7), (26, 8), (31, 9), (36, 10), (46, 12), (52, 13), (58, 14), (64, 15)):
        out.append(step('gems-%d' % n, 'change', l, 'Raise both main gems to level %d' % n, 'One gem level is 5 to 8% damage', ['Bloodied Blade and Charged Slash.' if l < 41 else 'Eviscerate and Engage.', 'Use an Uncut Skill Gem (Level %d) on each.' % n]))
    return out
def press(guide, end=64, mark=22): return [{'from': p[0], 'to': end if p[1] > 64 else p[1], 'do': p[2], 'boss': re.sub(r'^Boss: ', '', p[3])[:1].upper() + re.sub(r'^Boss: ', '', p[3])[1:].replace('From level 22 ', 'From level %d ' % mark)} for p in guide['lvl']['press']]
def start(): return step('buy-start', 'buy', 1, 'Buy before you start', 'With your main character, before you make the new one', ['Everything on the Gear page for level 1 to 9, into the stash.', 'Agnar must say “Vampiric Longsword” and “Requires Level 9”.', '18 Uncut Support Gems (Level 5): one makes any support.', '5 Greater Jeweller’s Orbs: four support sockets in the main skills.'], True)
def change41(last): return step('change-41', 'change', 41, 'Change to Engage and Eviscerate', 'About 5 times the boss damage', ['Make both at gem level 11. Their supports are on the Gems page.', 'Two Greentusk go into weapon set 2, Agnar stays in set 1.', 'Skill panel: Engage only in set 2, Eviscerate only in set 1.', last], True)
def tough(): return step('tough-53', 'change', 53, 'You die a lot? Wear a rare chest and boots', 'Act 5 and 6 hurt. Your damage does not come from them', ['Both with life and resistances.', 'Put resistance runes into the chest.'])
FILTERS = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'filters.json')      # loot filters for each build: name, by, link, note, from level
def save(b):
    if os.path.exists(FILTERS): b['filters'] = json.load(open(FILTERS, encoding='utf-8')).get(b['id'], [])
    b['steps'].sort(key=lambda s: s['level']); b['gear'].sort(key=lambda s: (s['level'], s['id'] == 'amulet-surefooted')); b['gems'].sort(key=lambda s: s['level'])
    s = json.dumps(b, ensure_ascii=False, indent=1); s = re.sub(r'\n {3,}(?=\S)', ' ', s); s = re.sub(r'\n {2}(?=[\]}])', ' ', s)      # one entry per line
    json.loads(s); os.makedirs(APP + 'builds', exist_ok=True); open(APP + 'builds/%s.json' % b['id'], 'w', encoding='utf-8').write(s + '\n')
    p = gzip.compress(json.dumps(b, ensure_ascii=False, separators=(',', ':')).encode('utf-8'), 9, mtime=0); open(APP + 'data/build-%s.gz' % b['id'], 'wb').write(p)
    print('%s: %d points, %d items, %d gems, %d steps, %d targets, %d needs. %d KB, packed %d KB' % (b['name'], len(b['points']), len(b['gear']), len(b['gems']), len(b['steps']), len(b['targets']), len(b['respec']['needs']), len(s) // 1024, len(p) // 1024))
S, D, I = 'Strength', 'Dexterity', 'Intelligence'
LEVEL_WHY = {S: 'Items and gems need it. It also gives life', D: 'Eviscerate needs it', I: 'The blue supports need it'}
def fcl(r): return {'fire': r, 'cold': r, 'lightning': r}

# ==== Gloomswarm: Huntress, Ritualist ==============================================================================
def gloomswarm():
    g = load(GUIDE + 'G1.json'); L = g['lvl']; slot = {s['id']: s for s in g['gear']['slots']}; shop = {(k, x['n']): x.get('url', '') for k in 'sf' for x in g['shop'][k]}; url = lambda id, k: slot[id][k]['search']['url']
    trials = {1: (22, 22661, 30233), 2: (40, 42017, 34785), 3: (65, 30100, 38813), 4: (75, 3223, 7068)}
    why = {n: w[0].upper() + w[1:] for _, n, _, w in L['stops']}
    why.update({48198: '4% movement speed', 62984: '24% evasion and energy shield', 31433: '20% elemental damage with attacks', 12611: '20% damage each against frozen and shocked enemies', 30233: 'Gives Ritual Sacrifice: you need it to unlock the queen', 42017: 'Only with 60 Spirit, or Herald of Ice turns itself off', 34785: 'A third ring slot', 38813: 'Queen’s Procession, your main skill', 7068: '25% stronger rings and amulet',
        15829: '2% of your mana back per kill', 57513: 'Turns energy shield into mana: 12% damage', 3567: 'More mana: mana is damage and health', 45918: 'Mana takes the damage before your life', 34168: '6% damage, nearly always on', 5703: 'About 8% damage, because you always shock',
        1420: 'Bigger explosion and 4% damage', 32721: 'Enemies near you are always blinded: 10% damage', 12412: 'Faster pulses: about 10% damage', 44605: 'On the way to Volatile Catalyst', 11037: 'Faster pulses and more area', 35987: '4% speed, 3% toughness, 10 Dexterity', 32354: '800 armour and 25% more toughness with Coward’s Legacy',
        25361: 'The cheapest area on the tree', 39911: 'The cheapest area on the tree', 20397: 'More area and 10% cooldown recovery', 35739: 'More area damage', 28975: '10% more top lightning damage: 7% for one point', 61419: 'Heart of the Well goes here: 6% boss damage', 55708: 'Lightning penetration against bosses',
        47363: 'More area and 10 Strength', 25513: 'Two-handed damage: your bow counts',
        16460: 'Agnar needs 14 Strength at level 9', 24825: 'Agnar needs 14 Strength at level 9', 29479: 'Herald of Ice needs it at level 11', 50469: 'Herald of Ice needs it at level 11', 32701: 'Herald of Ice and its supports need it', 24647: 'Lochtonial Caress needs 22 Strength', 26598: 'Thrillsteel needs 40 Strength at level 27', 35901: 'Eviscerate needs 41 at level 41', 27500: 'Eviscerate needs 41 at level 41'})
    # Needs decide the picks, the guide's list is only the start. While levelling: two for Agnar, three for Herald of Ice, two Dexterity for Eviscerate. After 65: Strength for the boots, Dexterity for the bow.
    picks = {'levelling': {29479: I, 50469: I, 32701: I, 21746: S, 43691: S, 24647: S, 35901: D, 27500: D},
             'finished': {56045: S, 29479: I, 43691: S, 31950: D, 41029: D, 51741: D, 48635: D, 58329: D, 57821: S, 61196: D, 54818: S, 28370: I},
             'out': {52: 'Aspect of the Sisters now connects the big ones'},
             'why': (LEVEL_WHY, {S: 'The boots need 86 Strength, later 108', D: 'The bow needs 108 Dexterity, at 75 it needs 153', I: 'It gives mana: your damage and your health'})}
    pts, out, stay, bridges = points(g, 50459, trials, picks, why, {}, 32903)
    gear = levelling(g, [wear('amulet-surefooted', 'Amulet', 8, 'Surefooted Sigil', 'Longer dodge roll. Its Dexterity helps Eviscerate later', 'Jade Amulet', 64, True, how=anoint('Honed Blade', '50% increased damage against rares and bosses', 'Guilt, Disgust, Ire, about 0.02 div'), stats=[nice('+# to Dexterity', 20, 30), nice('+# to maximum Life', 40, 60)], price='up to 2 chaos', search={b[0]: b[5] for b in L['buy']}['Surefooted Sigil'], buy=6)], 65)
    gear += [wear('ring3-any', 'Ring 3', 40, 'a rare ring with life and resistances', 'Unfurled Finger gives you a third ring slot', until=64, stats=[st('sum:elemental resistance', 25), nice('sum:life', 20)], price='up to 1 chaos', search=link(category='accessory.ring', stats={RES: 35}, level=40), buy=38)]
    manaRing = lambda: [st('+# to maximum Mana', 110), st('Adds # to # Lightning damage to Attacks', 22), st('sum:elemental resistance', 50)]; early = 'Wear it before you change the tree: you get much tougher.'
    goodRing = lambda: [st('+# to maximum Mana', 145), st('Adds # to # Lightning damage to Attacks', 29), st('#% increased maximum Mana', 4), st('sum:elemental resistance', 40)]
    gear += [
        wear('ring1-mana', 'Ring 1', 65, 'a rare ring with mana and lightning', 'Mana is damage and health', must=True, how=[early, 'Two of the three rings should have fire resistance.'], stats=manaRing(), price='up to 12 exalted', search=relink(url('rings', 's'), 65), buy=62),
        wear('ring2-mana', 'Ring 2', 65, 'a rare ring with mana and lightning', 'Mana is damage and health', must=True, how=[early, 'Two of the three rings should have fire resistance.'], stats=manaRing(), price='up to 12 exalted', search=relink(url('rings', 's'), 65), buy=62),
        wear('ring3-mana', 'Ring 3', 65, 'a rare ring with mana and 20 Dexterity', 'The Dexterity is for the bow', must=True, how=[early, 'The Warbow at level 75 needs 153 Dexterity.'], stats=manaRing()[:2] + [st('+# to Dexterity', 20), nice('sum:elemental resistance', 25)], price='up to 1 chaos', search=link(category='accessory.ring', stats={MANA: 150, 'explicit.stat_1754445556': 22, ATTRIBUTE[D]: 20}, level=65), buy=62),
        wear('amulet-mana', 'Amulet', 65, 'a rare Solar Amulet with mana', 'Its attributes carry the bow and the boots', 'Solar Amulet', must=True, how=['Put Killer Instinct on it, about 0.03 div.', 'For that: Diluted Liquid Greed, Liquid Paranoia, Diluted Liquid Greed.', 'Spirit on it is a bonus: then Direstrike I fits too.'], stats=[st('+# to maximum Mana', 110), st('+# to all Attributes', 14), nice('#% increased maximum Mana', 4), nice('+# to Spirit', 25)], price='up to 16 exalted', search=relink(url('amulet', 's'), 65), buy=62),
        wear('boots-bulwark', 'Boots', 65, 'Bulwark Greaves with 600 armour', 'Without enough armour you knock yourself down', 'Bulwark Greaves', must=True, how=[early, 'They last until about level 90.'], stats=[st('prop:Armour', 600), st('#% increased Movement Speed', 30), st('sum:elemental resistance', 55)], runes=['Rune of the Hunt'], sockets=1, price='up to 3 chaos', search=url('boots', 's'), buy=62),
        wear('chest-gloomform', 'Chest', 65, 'Gloomform', 'The coat is the build: its explosion is 98% of your damage', 'Waxed Jacket', unique=True, must=True, how=['Only the skill level counts. It starts lower and grows with you.', 'First rune: a Greater Rune for the resistance you miss.'], stats=[st('Grants Skill: Level # Shadow Illusion', 18, 20), nice('+#% to Fire Resistance', 10, 20)], runes=['Greater Storm Rune', 'Craiceann’s Rune of Warding'], sockets=2, price='up to 16 exalted', search=url('body', 's'), buy=62),
        wear('gloves-nightscale', 'Gloves', 65, 'Nightscale', 'They take a flat amount off every swarm hit', 'Pauascale Gloves', unique=True, must=True, how=['Without them you knock yourself down.'], stats=[st('Grants Skill: Level # Siren\'s Scales', 19), nice('+#% to Cold Resistance', 20, 30)], runes=['Greater Mind Rune'], sockets=1, price='up to 2 chaos', search=url('gloves', 's'), buy=62),
        wear('belt-coward', 'Belt', 65, 'Coward’s Legacy', 'You count as on Low Life: that turns on half the build', 'Mail Belt', unique=True, must=True, how=['It must have 2 charm slots.', 'The less Strength it takes, the better.'], stats=[st('Has # Charm Slots', 2), nice('+# to Dexterity', 20, 30)], price='up to 8 chaos', search=url('belt', 's'), buy=62),
        wear('helmet-council', 'Helmet', 65, 'Mind of the Council', '8% of your mana as lightning on every hit: 69% damage', 'Death Mask', unique=True, must=True, how=['Check your armour first: 1,141 or more until level 77.'], stats=[st('Attacks have Added maximum Lightning Damage equal to #% of maximum Mana', 8, 11)], runes=['Soul Core of Zalatl'], sockets=1, price='up to 3 chaos', search=url('helm', 's'), buy=62),
        wear('weapon2-heavy-bow', 'Weapon set 2', 65, 'a Heavy Bow with 170 average hit', 'Only the damage of one hit counts, not the speed', 'Heavy Bow', 74, must=True, how=['Bow and quiver go into weapon set 2.', 'You use it for ten levels only: do not overpay.'], stats=[st('prop:Average Hit', 170), st('+# to Level of all Attack Skills', 2)], price='up to 16 exalted', search=relink(shop[('s', 'First bow, level 65 to 74')], 65), buy=62),
        wear('offhand2-thaumic', 'Offhand set 2', 65, 'The Thaumic Draw', '4% extra lightning for every 100 mana', 'Volant Quiver', unique=True, must=True, how=['Without it you lose half your damage.'], stats=[st('+# to maximum Mana', 220, 250)], price='up to 2 chaos', search=url('quiver', 's'), buy=62),
        wear('charm2-thawing', 'Charm 2', 65, 'a Thawing Charm', 'Ends freeze', 'Thawing Charm', price=CHEAP, search=link(base='Thawing Charm')),
        wear('charm3-ngamahu', 'Charm 3', 65, 'Ngamahu’s Chosen', 'Fills your rage when a fire hit lands: 30% more damage', 'Ruby Charm', 81, unique=True, how=['Coward’s Legacy gives you the third charm slot.'], price='up to 5 exalted', search=link('Ngamahu\'s Chosen', 'Ruby Charm')),
        wear('life-flask-warrior', 'Life flask', 65, 'Blood of the Warrior', 'Rage when enemies hit you. Hits take mana, not life', 'Gargantuan Life Flask', unique=True, price='up to 5 exalted', search=link('Blood of the Warrior', 'Gargantuan Life Flask')),
        wear('mana-flask-swarm', 'Mana flask', 65, 'an Ultimate Mana Flask with 70% more', 'Mana is your life now', 'Ultimate Mana Flask', must=True, how=['For maps: a chance to gain a charge on kill.'], stats=[st('#% increased Amount Recovered', 70, 80)], price=CHEAP, search=link(base='Ultimate Mana Flask', stats={'explicit.stat_700317374': 70})),
        wear('weapon2-warbow', 'Weapon set 2', 75, 'a Warbow with 330 average hit', '66% more damage than with the first bow', 'Warbow', must=True, how=['Not enough Dexterity? Change path points on the tree to it.', 'Bring its quality to 40% with Blacksmith’s Whetstones.'], stats=[st('prop:Average Hit', 330), st('+# to Level of all Attack Skills', 2)], runes=['Farrul’s Rune of the Hunt', 'Greater Iron Rune'], sockets=2, price='up to 3 chaos', search=url('bow', 's'), buy=72),
        wear('boots-tasalian', 'Boots', 80, 'Tasalian Greaves with 700 armour', '5% damage, more toughness', 'Tasalian Greaves', how=['Without quality 590 armour is enough: quality adds the rest.', 'Fire is then what you miss: Greater Desert Rune into the coat.'], stats=[st('prop:Armour', 700), st('#% increased Movement Speed', 30), st('sum:elemental resistance', 60), st('+# to maximum Mana', 70), nice('+#% to Chaos Resistance', 10)], runes=['Rune of the Hunt'], sockets=1, price='up to 15 chaos', search=url('boots', 'f'), buy=77),
        wear('amulet-spirit', 'Amulet', 82, 'a rare Solar Amulet with 60 Spirit', 'Room for Eternal Rage: 30% more damage all the time', 'Solar Amulet', how=['Both Spirit lines together must give 60. With 59 it does not fit.', 'With less than 14 to all attributes your bow comes off.', 'Put Killer Instinct on it again.'], stats=[st('+# to Spirit', 60), st('+# to all Attributes', 14), st('+# to maximum Mana', 150)], price='up to 15 chaos', search=url('amulet', 'f'), buy=79),
        wear('charm3-silver', 'Charm 3', 82, 'a Silver Charm', 'Against slows. Eternal Rage keeps your rage full now', 'Silver Charm', how=['Bleeding hurts more? Take a Staunching Charm.', 'Chaos damage hurts more? Take an Amethyst Charm.'], price=CHEAP, search=link(base='Silver Charm')),
        wear('jewel1-heart', 'Jewel 1', 84, 'Heart of the Well', '6% boss damage', 'Diamond', unique=True, how=['One of the two lines is enough.', 'It goes into the socket next to Pure Power.'], stats=[nice('#% increased Cooldown Recovery Rate', 12, 18), nice('Gain #% of Damage as Extra Lightning Damage', 11, 15)], price='up to 15 chaos', search=url('jewel', 'f'), buy=82),
        wear('chest-gloomform-19', 'Chest', 84, 'Gloomform', 'Skill level 19: 6% damage, 11% toughness', 'Runemastered Waxed Jacket', unique=True, how=['It must say “Runemastered”: twice the evasion.', 'Skill level 20 costs 14 to 20 div for 7% damage: skip it.'], stats=[st('Grants Skill: Level # Shadow Illusion', 19, 20)], runes=['Greater Desert Rune', 'Craiceann’s Rune of Warding'], sockets=2, price='up to 20 chaos', search=url('body', 'f'), buy=82),
        wear('ring1-finished', 'Ring 1', 90, 'a rare ring with 4% increased mana', 'The three together: 22% damage, 11% toughness', how=['Pick the three together, so that all resistances stay at 75%.'], stats=goodRing(), price='up to 3 div', search=url('rings', 'f'), buy=88),
        wear('ring2-finished', 'Ring 2', 90, 'a rare ring with 4% increased mana', 'The three together: 22% damage, 11% toughness', how=['One of the three should have chaos resistance.'], stats=goodRing(), price='up to 3 div', search=url('rings', 'f'), buy=88),
        wear('ring3-finished', 'Ring 3', 90, 'a rare ring with 4% mana, 20 Dexterity', 'The Dexterity keeps the Warbow in your hand', how=['After this one: Greater Storm Rune back into the coat.'], stats=goodRing() + [st('+# to Dexterity', 20)], price='up to 3 div', search=relink(url('rings', 'f'), more={D: 20}), buy=88),
        wear('weapon2-warbow-425', 'Weapon set 2', 91, 'a Warbow with 425 average hit', '11% damage over the first Warbow', 'Warbow', how=['Stop at 447: from 450 on it costs 15 div.'], stats=[st('prop:Average Hit', 425), st('+# to Level of all Attack Skills', 2)], runes=['Farrul’s Rune of the Hunt', 'Greater Iron Rune'], sockets=2, price='up to 6 div', search=url('bow', 'f'), buy=90),
        rune('gloves-epiphany', 'Gloves', 93, 'Nightscale', 'Turns the socket into a jewel socket for good', ['Cadigan’s Epiphany'], 1, how=['Then put the Emerald into it.'], price='about 0.55 div', buy=92),
        wear('jewel2-emerald', 'Jewel 2', 93, 'a rare Emerald', '4% boss damage', 'Emerald', how=['It goes into the socket of the gloves, not into the tree.', 'Cooldown recovery and two of the three damage lines.'], stats=[st('#% increased Cooldown Recovery Rate', 3), nice('#% increased Damage with Bows', 9), nice('#% increased Attack Damage', 9), nice('#% increased Damage with Hits against Rare and Unique Enemies', 13)], price='up to 16 chaos', search=shop[('f', 'Rare Emerald')], buy=92),
        wear('helmet-council-9', 'Helmet', 94, 'Mind of the Council', '9% and two sockets: more damage and a bigger explosion', 'Death Mask', unique=True, how=['The second socket is for the Bear Idol.', 'Before bosses: Quipolatl’s Soul Core of Flow instead, 1.4 div.'], stats=[st('Attacks have Added maximum Lightning Damage equal to #% of maximum Mana', 9, 11), st('prop:Sockets', 2)], runes=['Soul Core of Zalatl', 'Bear Idol'], sockets=2, price='up to 2 div', search=url('helm', 'f'), buy=93)]
    swarm = ['Cooldown Recovery II', 'Lightning Exposure', 'Shock', 'Culling Strike II']; boom = ['Execute III', 'Elemental Armament II', 'Magnified Area II', 'Lightning Attunement']; orbs = ['Abundant Remnants II', 'Harmonic Remnants II']
    gems = levellingGems(g, {'bloodied-blade': 'Too little Strength at first: Elemental Armament II from level 7, Rage III from 8.', 'charged-slash': 'Give Elemental Armament II to this one first.', 'herald-of-ice': 'Gem level 5 is enough until level 16, then up to level 8.', 'freezing-mark': 'Gem level 8 is the highest your Intelligence allows.', 'engage': 'You tick the weapon set in the skill panel.', 'eviscerate': 'You tick the weapon set in the skill panel.'}) + [
        skill('queens-procession', 'Queen’s Procession', 65, swarm, 'The swarm. It sets off the explosions', 89, note='Comes with Devotion to the King. Its level follows yours.'),
        skill('shadow-illusion', 'Shadow Illusion', 65, boom, 'The explosion: 97% of your damage', 80, note='Comes with Gloomform. The supports go into that skill.'),
        skill('sirens-scales', 'Siren’s Scales', 65, ['Cold Mastery', 'Direstrike I'], 'Takes 54 to 58 damage off each of your own swarm hits', 81, note='Comes with Nightscale. No Spirit on the amulet? Leave out Direstrike I.'),
        skill('archmage', 'Archmage', 65, ['Direstrike II'], '4% of your damage as lightning for every 100 mana', 81, note='Comes with The Thaumic Draw. Its level does not matter.'),
        skill('mana-remnants', 'Mana Remnants', 65, orbs, 'Shocked enemies drop blue orbs, about 250 mana each', 89, note='Gem level 14 is enough. 30 Spirit.'),
        skill('ritual-sacrifice', 'Ritual Sacrifice', 65, ['Prolonged Duration II'], 'You need it once: to unlock the queen', note='After that it is optional.', must=False),
        skill('shadow-illusion-5', 'Shadow Illusion', 81, boom + ['Close Combat II'], 'Fifth socket: up to 30% more damage up close', note='The socket needs a Perfect Jeweller’s Orb, about 0.33 div.'),
        skill('eternal-rage', 'Eternal Rage', 82, [], 'Rage refills all the time: 30% more damage', note='Gem level 14 is enough. 100 Spirit, 103 Strength.'),
        skill('sirens-scales-2', 'Siren’s Scales', 82, ['Cold Mastery'], 'Direstrike I comes out: Eternal Rage needs the Spirit'),
        skill('archmage-2', 'Archmage', 82, [], 'Direstrike II comes out: Eternal Rage needs the Spirit'),
        skill('queens-procession-5', 'Queen’s Procession', 90, ['Cooldown Recovery II', 'Lightning Exposure', 'Amplification', 'Culling Strike II', 'Soul Drain'], 'Fifth socket for free, and a stronger shock', note='Before bosses: Potent Exposure instead of Soul Drain.'),
        skill('mana-remnants-3', 'Mana Remnants', 90, orbs + ['Remnant Potency'], 'Every orb gives 25% more mana', note='Gem level 14 is enough. 20% quality, 3 sockets.')]
    spirit = {'q2': '30 Spirit: enough for Herald of Ice', 'q14': '30 Spirit: do it before the third ring slot', 'q24': '40 Spirit for the swarm'}
    steps = [start()] + quests(g, spirit, {'q11': ('+25% mana regeneration', 'Pick Mana Regeneration.')}) + [
        step('trial-1', 'trial', 22, 'Do the Trial of the Sekhemas', 'You become a Ritualist', ['The key is from Balbala in the Traitor’s Passage.', 'Take Movement Speed and As the Whispers Demand.', 'Not the third ring slot yet: it turns Herald of Ice off.'], True, area=SEKHEMAS, areaLevel=22, act=2, ascendancy=2),
        step('trial-2', 'trial', 40, 'Do the Trial of Chaos', 'Two points for the third ring slot', ['The key is from Xyclucian in the Chimeral Wetlands.', 'First kill Ignagduk in the Azak Bog: you need 60 Spirit.', 'Take Reduced Spirit and Unfurled Finger.'], True, area=CHAOS, areaLevel=38, act=3, ascendancy=2),
        change41('Nothing to refund. Take Frenetic at level 44.'), tough(), step('save-money', 'buy', 50, 'Keep about 2.2 div for level 65', '1 for the queen, 1.2 for the first swarm gear', must=True),
        step('queen', 'quest', 65, 'Unlock Queen’s Procession', 'Without the queen the swarm does nothing', ['Ask in trade chat for a Queen’s Ritual carry, about 1 div.', 'Be in the map when she dies. Remember the spot.', 'Use Ritual Sacrifice on her body, about 4 seconds.', 'Pay after the chat line says you have proven your devotion.'], True),
        step('trial-3', 'trial', 65, 'Do the third trial', 'For Devotion to the King, your main skill', ['Unlock the queen first.', 'Then take Movement Speed and Devotion to the King.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        step('swarm-gems', 'buy', 65, 'Get the 13 supports for the swarm', 'About 0.12 div together', ['They are on the Gems page.', 'Mana Remnants is the only new skill gem you need.']),
        step('trial-4', 'trial', 75, 'Do the fourth trial', '25% stronger rings and amulet', ['Take Attributes and Mystic Attunement.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        step('fifth-socket', 'buy', 81, 'Buy one Perfect Jeweller’s Orb', 'Fifth socket for Shadow Illusion, about 0.33 div', ['It goes into the skill on the coat.', 'Then add Close Combat II.']),
        step('catalysts', 'buy', 92, 'Neural Catalysts on rings and amulet', '7% damage and 5% toughness', ['20% on all four items.', '15 to 20 pieces for each, about 2 div together.'])] + gemLevels(7)
    maps = {'chaos': 10, 'mana': 2600, 'life': 1100, 'armour': 1141, 'str': 86, 'dex': 153, 'int': 103, 'spirit': 50, 'speed': 30}
    targets = [
        {'level': 9, 'min': {'str': 14, 'dex': 15, 'speed': 37}, 'why': 'Agnar needs 14 Strength'},
        {'level': 16, 'min': {**fcl(15), 'str': 22, 'dex': 20, 'int': 20}, 'why': 'Every new act takes 10% off your resistances'},
        {'level': 27, 'min': {**fcl(20), 'str': 40, 'dex': 28, 'int': 20}, 'why': 'Thrillsteel needs 40 Strength'},
        {'level': 31, 'min': {**fcl(30), 'str': 40, 'dex': 32, 'int': 20}, 'why': 'Act 3 takes another 10% off your resistances'},
        {'level': 41, 'min': {**fcl(35), 'str': 41, 'dex': 41, 'int': 20}, 'why': 'Eviscerate needs 41 Strength and 41 Dexterity'},
        {'level': 46, 'min': {**fcl(40), 'str': 46, 'dex': 46, 'int': 20}, 'why': 'Act 4 takes 10% more. Eviscerate needs 46 and 46'},
        {'level': 53, 'min': {**fcl(50), 'str': 51, 'dex': 51, 'int': 20}, 'why': 'Act 5 takes 40% off: fix it with runes and rings'},
        {'level': 61, 'min': {**fcl(60), 'str': 57, 'dex': 57, 'int': 20}, 'why': 'The Beast in Act 6 hits with fire, cold and lightning'},
        {'level': 65, 'min': {**fcl(60), **maps, 'dex': 108, 'speed': 25}, 'why': 'With less armour your own swarm knocks you down'},
        {'level': 75, 'min': {**fcl(75), **maps}, 'why': 'The Warbow needs 153 Dexterity'},
        {'level': 78, 'min': {**fcl(75), **maps, 'armour': 1221}, 'why': 'Your swarm hits you harder now: more armour'},
        {'level': 84, 'min': {**fcl(75), **maps, 'mana': 2900, 'life': 1300, 'armour': 1444, 'str': 108, 'spirit': 130}, 'why': 'Enough for T15 maps'},
        {'level': 90, 'min': {**fcl(75), **maps, 'chaos': 15, 'mana': 3400, 'life': 1400, 'armour': 1570, 'str': 108, 'spirit': 130}, 'why': 'Enough for T16 maps with bad modifiers'}]
    needs = [
        {'id': 'whispers', 'do': 'Have As the Whispers Demand', 'why': 'You need it to unlock the queen', 'step': 'trial-1', 'from': 45},
        {'id': 'money', 'do': 'Keep about 2.2 div', 'why': '1 for the queen, 1.2 for the first swarm gear', 'price': '2.2 div', 'step': 'save-money', 'from': 50},
        {'id': 'gold', 'do': 'Keep gold for %d refunds' % out, 'why': 'Every refund costs gold', 'from': 55},
        {'id': 'spirit', 'do': 'Finish the quests: 24 points, 100 Spirit', 'why': 'The swarm needs both', 'step': 'q24', 'from': 58},
        {'id': 'rings', 'do': 'Wear the three mana rings', 'why': 'With amulet and boots: 75% more resistance', 'price': 'up to 12 exalted each', 'step': 'gear:ring1-mana', 'from': 62},
        {'id': 'amulet', 'do': 'Wear the Solar Amulet', 'why': 'Its attributes carry the bow and the boots', 'price': 'up to 16 exalted', 'step': 'gear:amulet-mana', 'from': 62},
        {'id': 'boots', 'do': 'Wear Bulwark Greaves with 600 armour', 'why': 'You need 1,141 armour, or you knock yourself down', 'price': 'up to 3 chaos', 'step': 'gear:boots-bulwark', 'from': 62},
        {'id': 'coat', 'do': 'Buy Gloomform', 'why': 'Skill level 18. The coat is the build', 'price': 'up to 16 exalted', 'step': 'gear:chest-gloomform', 'from': 62},
        {'id': 'gloves', 'do': 'Buy Nightscale', 'why': 'Skill level 19. It cancels your own swarm hit', 'price': 'up to 2 chaos', 'step': 'gear:gloves-nightscale', 'from': 62},
        {'id': 'quiver', 'do': 'Buy The Thaumic Draw', 'why': '220 mana or more. Without it: half the damage', 'price': 'up to 2 chaos', 'step': 'gear:offhand2-thaumic', 'from': 62},
        {'id': 'belt', 'do': 'Buy Coward’s Legacy', 'why': 'With 2 charm slots. It turns on half the build', 'price': 'up to 8 chaos', 'step': 'gear:belt-coward', 'from': 62},
        {'id': 'helmet', 'do': 'Buy Mind of the Council', 'why': '8% of your mana as lightning', 'price': 'up to 3 chaos', 'step': 'gear:helmet-council', 'from': 62},
        {'id': 'bow', 'do': 'Buy a Heavy Bow with 170 average hit', 'why': 'With +2 to level of all attack skills', 'price': 'up to 16 exalted', 'step': 'gear:weapon2-heavy-bow', 'from': 62},
        {'id': 'queen', 'do': 'Unlock Queen’s Procession', 'why': 'Without the queen the swarm does nothing', 'price': 'about 1 div (a guess)', 'step': 'queen', 'from': 62},
        {'id': 'trial-3', 'do': 'Take Devotion to the King', 'why': 'That is your main skill', 'step': 'trial-3', 'from': 65}]
    respec = {'level': 65, 'do': 'Move to the swarm', 'why': 'About 15 times Agnar’s boss damage', 'pointsOut': out, 'pointsStay': stay,
              'how': ['Do it in one go, and only when you have everything.', 'First the refunds, then the new points. %d old points go later.' % bridges, 'Bow and quiver go into weapon set 2.', 'Then sell Agnar, Seven-League Step and The Wanderer.'], 'needs': needs}
    save({'format': 1, 'id': 'gloomswarm', 'name': 'Gloomswarm', 'line': 'Huntress. One button: you run, the swarm bites, your coat explodes.', 'class': 'Huntress', 'ascendancy': 'Huntress3', 'patch': '1.0.1', 'prices': '28 December 2026', 'source': 'The overlay’s own guide. Level 1 to 65 after Lazy Exile', 'sourceUrl': L['src'][1],
          'notes': ['After level 65 it is proven with Path of Building maths, not yet in the game.', 'Prices are from 28 December 2026. For cheap items the limit has some room: my estimate.', 'Resistance goals before level 65 are my estimate. From 65 on they are from the guide.', 'Attribute points follow what your items need, so some differ from the guide’s tree.', 'The guide counts one point too many. So points after 65 come one level later here.', 'About 1 div for the queen is a guess.'],
          'play': press(g) + [{'from': 65, 'to': 100, 'do': ['Dodge roll and hold: you sprint. That is the whole attack.', 'Run through the middle of packs. After a bump: roll, sprint again.', 'Mana flask when your mana drops below half.'], 'boss': 'Dodge roll and hold, then circle 2 to 3 m around it. Leave when a red flash starts.'}],
          'points': pts, 'gear': gear, 'gems': gems, 'steps': steps, 'targets': targets, 'respec': respec})

# ==== Shadow: Assassin =============================================================================================
def shadow():
    g = load(GUIDE + 'G2.json'); L = g['lvl']; slot = {s['id']: s for s in g['gear']['slots']}; shop = {(k, x['n']): x.get('url', '') for k in 'sf' for x in g['shop'][k]}; url = lambda id, k: slot[id][k]['search']['url']; buy = {b[0]: b[5] for b in L['buy']}
    trials = {1: (22, 43404, 1053), 2: (38, 49159, 12799), 3: (65, 36460, 29307), 4: (75, 25344, 11312)}
    why = {n: w[0].upper() + w[1:] for _, n, _, w in L['stops']}
    why.update({49220: '8% skill speed', 34233: '5% skill speed', 62984: '24% evasion and energy shield', 31433: '20% elemental damage with attacks', 12611: '20% damage each against frozen and shocked enemies', 1053: 'Opens two coin slots: 20 to 25% damage later', 12799: '15% more damage against rares and bosses', 29307: 'Life and mana back when you kill something big', 11312: 'Hides you for 2 seconds after a hit, by itself',
        34168: '3% damage, and critical hits hurt more', 30562: '9% effective life, curses are weaker', 52191: '53% increased chaos damage: 18% damage', 34473: '9% damage and 13 to all attributes', 34324: '6% effective life: evasion on your chest adds shield', 49356: '9% effective life, cold and lightning resistance',
        59657: '10% effective life, fire and chaos resistance', 42078: 'Curses on you are half as strong', 55193: '17% effective life: helmet shield also gives evasion', 53150: '9% damage: 50% against rares and bosses', 21537: 'One more frenzy charge: 23% damage', 47055: 'For the rage jewel', 55149: '7% damage',
        59451: 'Withered enemies take more from your hits: 23% damage', 62230: '10% effective life: 50% more energy shield', 40166: '8% damage and 3% effective life', 22613: 'For Heart of the Well', 29306: '6% damage: attack speed while you have mana', 52245: '3% damage, 4% effective life, chaos resistance', 44373: '4% damage: enemies wither when you come near',
        52971: 'Shield comes back sooner, auras cost less Spirit', 59720: 'Double evasion from your chest', 19156: 'More evasion while you have shield', 51707: 'More evasion, 8% Dexterity', 53941: 'Shield comes back sooner, more evasion',
        26598: 'Thrillsteel needs 40 Strength at level 27', 11825: 'Eviscerate needs 41 at level 41', 54984: 'Eviscerate needs 41 at level 41', 34015: 'Eviscerate needs 41 at level 41', 24287: 'Eviscerate needs 41 at level 41'})
    # While levelling: Dexterity for Eviscerate, the rest as in the guide. After 65: Intelligence for the auras and the helmet, as much Strength and Dexterity as gems and swords ask for.
    picks = {'levelling': {11825: D, 54984: D, 34015: D, 24287: D, 56045: D}, 'finished': {3251: I, 10131: I, 48736: I, 61403: I, 46554: I},
             'out': {41: 'Frenetic is better from now on', 48: 'Aspect of the Sisters now connects the big ones'},
             'why': (LEVEL_WHY, {S: 'Eviscerate and the swords need it', D: 'Auras and swords need it', I: 'The auras need 82, the helmet at 80 needs 115'})}
    sets = {int(k): v for k, v in g['tree']['ws'].items()}
    pts, out, stay, bridges = points(g, 44683, trials, picks, why, sets, second=[32701, 43877, 47895, 56493, 44776, 1841, 9405, 59720, 62841, 53941, 17367, 12761, 12249, 19156, 52971, 3209, 65091, 51707, 58593, 18314, 58779, 327, 37974], spare={63: 20024, 64: 44223})
    gear = levelling(g, [
        wear('amulet-amber', 'Amulet', 8, 'an Amber Amulet', '10 Strength, so you can hold Agnar at level 9', 'Amber Amulet', 11, must=True, how=['Any one works, even a white one.'], stats=[st('+# to Strength', 10, 15)], price='up to 5 exalted', search=link(base='Amber Amulet', level=9), buy=6),
        wear('amulet-surefooted', 'Amulet', 12, 'Surefooted Sigil', 'Longer dodge roll. Its Dexterity carries Eviscerate later', 'Jade Amulet', 64, True, how=['Put on Polcirkeln first: from now on its Strength holds Agnar.'] + anoint('Honed Blade', '50% increased damage against rares and bosses', 'Guilt, Disgust, Ire, about 0.02 div'), stats=[nice('+# to Dexterity', 20, 30), nice('+# to maximum Life', 40, 60)], price='up to 2 chaos', search=buy['Surefooted Sigil'], buy=9)], 64)
    lines = lambda f, c, l: [nice('Adds # to # Fire damage to Attacks', f), nice('Adds # to # Cold damage to Attacks', c), nice('Adds # to # Lightning damage to Attacks', l)]; two = 'Two of the three added damage lines are enough.'; melee = '+# to Level of all Melee Skills'; double = 'Benefits from consuming Frenzy Charges for your Skills have #% chance to be doubled'
    chance = '#% increased Critical Hit Chance'; bonus = '#% increased Critical Damage Bonus'; res = 'sum:elemental resistance'; chaos = '#% increased Chaos Damage'; frozen = [st('Cannot be Frozen', 1), st('#% increased Movement Speed', 30), st(res, 45)]; defy = ['Put Defiance on it: Envy, Guilt, Ire, about 0.02 div.', 'Defiance: 20% more effective life.']
    gear += [
        wear('weapon-benevolence', 'Weapon', 65, 'Benevolence', 'All your damage becomes chaos damage', 'Commander Sword', unique=True, must=True, how=['Wear it together with the new tree, not before.', 'On the old tree it does only half of Agnar’s damage.', 'Corrupted is fine if it has a socket.'], stats=[nice('+#% to Critical Hit Chance', 14, 15), st('prop:Sockets', 1)], runes=['Fenumus’ Rune of Agony'], sockets=1, price='up to 30 chaos', search=url('main', 's'), buy=60),
        wear('offhand-redbeak-65', 'Offhand', 65, 'Redbeak', '100% increased damage, because you count as on low life', 'Shortsword', 76, True, True, how=['Use one of your two old ones until the rare sword at 77.'], price='up to 5 exalted', search=buy['2 Redbeak']),
        wear('belt-coward', 'Belt', 65, 'Coward’s Legacy', 'You count as on low life. Without it: 37% less damage', 'Mail Belt', unique=True, must=True, how=['It must have 2 charm slots.', 'The less Strength it takes, the better.'], stats=[st('Has # Charm Slots', 2), nice('+# to Dexterity', 20, 30)], price='up to 8 chaos', search=url('belt', 's'), buy=60),
        wear('helmet-65', 'Helmet', 65, 'a rare Brigand Mask', 'Two resistances and critical chance for little money', 'Brigand Mask', 79, must=True, how=['Another base with evasion and energy shield is fine too.'], stats=[st(res, 45), nice(chance, 25), nice('sum:life', 40), nice('prop:Energy Shield', 60)], price='up to 16 exalted', search=relink(url('helm', 's'), 65, es=60, ev=150), buy=62),
        wear('chest-65', 'Chest', 65, 'a rare Sleek Jacket', 'Resistances first, then evasion and energy shield', 'Sleek Jacket', 87, must=True, how=['Another base with evasion and energy shield is fine too.'], stats=[st(res, 55), nice('+#% to Chaos Resistance', 15), nice('prop:Energy Shield', 200), nice('prop:Evasion Rating', 400)], runes=['Greater Iron Rune', 'Greater Iron Rune'], sockets=2, price='up to 16 exalted', search=relink(url('body', 's'), 65), buy=62),
        wear('gloves-melee', 'Gloves', 65, 'rare gloves with +2 melee levels', '16% damage', 'War Wraps', must=True, how=['Into the socket: a Greater Rune for the resistance you miss.'], stats=[st(melee, 2), st(res, 20), nice('prop:Evasion Rating', 110), nice('prop:Energy Shield', 30)], runes=['Greater Glacial Rune'], sockets=1, price='up to 8 chaos', search=relink(url('gloves', 's'), 65), buy=62),
        wear('boots-65', 'Boots', 65, 'rare Wanderer Shoes', 'Speed, two resistances and no freeze in one item', 'Wanderer Shoes', 79, must=True, how=['They must say “Cannot be Frozen”.', 'Another base with evasion and energy shield is fine too.'], stats=frozen, runes=['Greater Iron Rune'], sockets=1, price='up to 5 chaos', search=relink(url('boots', 's'), 65, ev=150, es=45), buy=62),
        wear('amulet-melee-2', 'Amulet', 65, 'a rare amulet with +2 melee levels', '16% damage, shield and a resistance', '', must=True, need=(65, 0, 0, 0), how=defy, stats=[st(melee, 2), st(res, 25), nice('#% increased maximum Energy Shield', 35), nice(bonus, 28)], price='up to 23 chaos', search=relink(url('amulet', 's'), 65), buy=62),
        wear('ring1-chaos', 'Ring 1', 65, 'a rare Sapphire Ring', 'Two resistances, chaos damage and Intelligence', 'Sapphire Ring', must=True, how=[two, 'Its Intelligence is for the auras and the helmet at 80.'], stats=[st(chaos, 30), st(res, 35), st('+# to Intelligence', 16)] + lines(20, 12, 23) + [nice('+#% to Chaos Resistance', 8)], price='up to 5 chaos', search=relink(url('ring1', 's'), 65, {I: 16}), buy=62),
        wear('ring2-chaos', 'Ring 2', 65, 'a rare Amethyst Ring', 'Strength and Intelligence for gems and swords', 'Amethyst Ring', must=True, how=[two, 'You can keep it until the end.'], stats=[st(chaos, 30), st(res, 35), st('+# to Strength', 20), st('+# to Intelligence', 15)] + lines(20, 12, 23) + [nice('+#% to Chaos Resistance', 8)], price='up to 5 chaos', search=relink(url('ring2', 's'), 65, {S: 20, I: 15}), buy=62),
        wear('charm2-staunching', 'Charm 2', 65, 'a Staunching Charm', 'Against bleeding', 'Staunching Charm', how=['On a map with poison take the Antidote Charm instead.'], price=CHEAP, search=link(base='Staunching Charm')),
        wear('mana-flask-65', 'Mana flask', 65, 'an Ultimate Mana Flask with 60% more', 'Mana is your limit on bosses', 'Ultimate Mana Flask', how=['Bring its quality to 20%.'], stats=[st('#% increased Amount Recovered', 60, 70), nice('#% increased maximum Charges', 40)], price=CHEAP, search=link(base='Ultimate Mana Flask', stats={'explicit.stat_700317374': 60})),
        wear('jewel1-rage', 'Jewel 1', 65, 'a rare Ruby with rage', 'Feeds Rageforged II', 'Ruby', how=['One of the three damage lines is enough.'], stats=[st('Gain # Rage on Melee Hit', 1), st(bonus, 14), nice('#% increased Attack Damage', 10), nice('#% increased Melee Damage', 10), nice('#% increased Damage with Swords', 11)], price='up to 5 chaos', search=shop[('s', 'Rage jewel')], buy=62),
        wear('offhand-sword-3', 'Offhand', 77, 'a rare sword with +3 melee levels', 'Half of your strikes come from this sword', 'Sabre', 79, must=True, how=['Any one-hand sword. Its melee levels count for both hands.', 'A Messer needs more: 78 Strength and 98 Dexterity.'], stats=[st(melee, 3), st('prop:DPS', 330)], price='up to 1 chaos', search=link(category='weapon.onesword', stats={'explicit.stat_9187492': 3}, dps=330), buy=75),
        wear('coin1-19', 'Coin 1', 78, 'a Thrilling Chase coin', 'Your charges count double more often', '', how=['Coins with 19 to 20% cost about 15 chaos each.', 'They are corrupted: buy the second stat you want.'], stats=[st(double, 15, 25)], price='up to 20 chaos', search=url('coins', 's'), buy=76),
        wear('coin2-19', 'Coin 2', 78, 'a Thrilling Chase coin', 'Both together: 26% damage', '', how=['Coins with 19 to 20% cost about 15 chaos each.'], stats=[st(double, 15, 25)], price='up to 20 chaos', search=url('coins', 's'), buy=76),
        wear('offhand-sword-4', 'Offhand', 80, 'a rare sword with +4 melee levels', '19% damage', 'Sabre', how=['The first one was 2 div, the next ones 5 and more.', 'A second Benevolence is 17% worse.'], stats=[st(melee, 4), st('prop:DPS', 450), nice('#% increased Attack Speed', 20)], runes=['Farrul’s Rune of the Hunt'], sockets=1, price='up to 5 div', search=url('off', 's'), buy=78),
        wear('helmet-tiara', 'Helmet', 80, 'a rare Ancestral Tiara with 200 shield', 'Shield on the helmet counts twice: it also gives evasion', 'Ancestral Tiara', 87, stats=[st('prop:Energy Shield', 200), st(chance, 25), st(res, 45)], runes=['Greater Iron Rune'], sockets=1, price='up to 16 exalted', search=url('helm', 's'), buy=78),
        wear('boots-daggerfoot', 'Boots', 80, 'rare Daggerfoot Shoes', 'The same boots with more evasion and shield', 'Daggerfoot Shoes', how=['They must say “Cannot be Frozen”.', 'You can keep them until the end.'], stats=frozen + [st('prop:Evasion Rating', 220), st('prop:Energy Shield', 60)], runes=['Greater Iron Rune'], sockets=1, price='up to 5 chaos', search=url('boots', 's'), buy=78),
        wear('jewel2-heart', 'Jewel 2', 82, 'Heart of the Well', 'Extra chaos and cold damage', 'Diamond', unique=True, how=['Better rolls add only 1 to 2%.'], stats=[st('Gain #% of Damage as Extra Chaos Damage', 9, 12, sure=True), st('Gain #% of Damage as Extra Cold Damage', 10, 14, sure=True)], price='up to 1.5 div', search=url('jewels', 's'), buy=80),
        wear('chest-morior', 'Chest', 88, 'Morior Invictus', '56 Spirit for both Direstrikes, 36% resistances', 'Grand Regalia', unique=True, how=['Fill all four sockets: every line counts for each of them.', 'With it effective life goes from 22k to 30k.'], stats=[st('prop:Sockets', 4), st('+# to Spirit per Socket filled', 12, 14, sure=True), st('+#% to all Elemental Resistances per Socket filled', 8, 10, sure=True), nice('+# to maximum Mana per Socket filled', 45, 58)], runes=['Craiceann’s Rune of Warding', 'Soul Core of Tacati', 'Soul Core of Citaqualotl', 'Rune of Foundations'], sockets=4, price='up to 12 div', search=url('body', 'f'), buy=85),
        wear('helmet-tiara-350', 'Helmet', 88, 'a rare Ancestral Tiara with 350 shield', 'Shield on the helmet counts twice', 'Ancestral Tiara', how=['The site also shows the shield with 20% quality.'], stats=[st('prop:Energy Shield', 350), st(chance, 28), st(res, 30)], runes=['Greater Iron Rune'], sockets=1, price='up to 15 chaos', search=url('helm', 'f'), buy=86),
        wear('gloves-charge', 'Gloves', 89, 'rare gloves with +1 frenzy charge', '9% damage', '', need=(80, 0, 55, 55), how=['The line is only on corrupted gloves.', 'Two damage lines and the resistance you miss.', 'On bosses you now press Engage twice.'], stats=[st('+# to Maximum Frenzy Charges', 1), nice('#% increased Attack Speed', 8)] + lines(15, 10, 20) + [nice(bonus, 15), nice(res, 28)], price='up to 3 div', search=url('gloves', 'f'), buy=87),
        wear('coin1-20', 'Coin 1', 90, 'a Thrilling Chase coin with 20%', 'With chaos damage: 8% damage over the cheap pair', '', stats=[st(double, 20, 25), st(chaos, 16, 30)], price='up to 3 div', search=url('coins', 'f'), buy=89),
        wear('coin2-20', 'Coin 2', 90, 'a Thrilling Chase coin with 20%', 'With chaos damage: 8% damage over the cheap pair', '', stats=[st(double, 20, 25), st(chaos, 16, 30)], price='up to 3 div', search=url('coins', 'f'), buy=89),
        wear('amulet-melee-3', 'Amulet', 91, 'a rare amulet with +3 melee levels', '7% damage', '', need=(65, 0, 0, 0), how=defy, stats=[st(melee, 3), st(bonus, 27), st('+# to maximum Energy Shield', 45), st(res, 28)], price='up to 6 div', search=url('amulet', 'f'), buy=90),
        wear('ring1-speed', 'Ring 1', 92, 'a rare ring with attack speed', '12% damage', '', need=(65, 0, 0, 0), how=[two, 'Watch your lightning resistance when you swap.', 'Its Intelligence is for the helmet.'], stats=[st('#% increased Attack Speed', 6), st(chaos, 25), st(res, 25)] + lines(20, 14, 23) + [st('+# to Intelligence', 16)], price='up to 3 div', search=relink(url('ring1', 'f'), more={I: 16}), buy=91),
        rune('boots-tacati', 'Boots', 92, 'your boots', 'Chaos resistance goes to 67%', ['Soul Core of Tacati'], 1, price='about 0.3 div', buy=91),
        wear('coin2-splash', 'Coin 2', 92, 'a Weapon Mastery: Ruin coin', 'For maps: strikes also hit everything within 1.5 m', '', how=['Before bosses put the second Thrilling Chase back.'], stats=[st('Strikes deal Splash Damage', 1)], price='up to 20 chaos', search=shop[('f', 'Splash coin for maps')], buy=91)]
    stab = ['Rapid Attacks II', 'Rage III', 'Charge Profusion II', 'Efficiency II']; cut = ['Rageforged II', 'Execute III', 'Heightened Charges', 'Close Combat II']
    gems = levellingGems(g, {'bloodied-blade': 'Too little Strength at first: Elemental Armament II from level 8, Rage III from 16.', 'charged-slash': 'Give Elemental Armament II to this one first.', 'herald-of-ice': 'Gem level 5 is enough until level 30, then up to level 8.', 'freezing-mark': 'Gem level 8 is the highest your Intelligence allows.', 'engage': 'You tick the weapon set in the skill panel.', 'eviscerate': 'You tick the weapon set in the skill panel.'}, mark=30) + [
        skill('eviscerate-65', 'Eviscerate', 65, cut, 'Your damage', 82, 1, 'Quality 20%: the last percent gives the 4th strike per charge.'),
        skill('engage-65', 'Engage', 65, stab, 'Fills your charges', 0, 2, 'From gem level 16 (character level 66) 3 charges per press.'),
        skill('withering-presence', 'Withering Presence', 65, ['Prolonged Duration II'], 'Withers everything near you. Your hits then hurt more', note='Gem level 12 is enough. 30 Spirit. Both weapon sets.'),
        skill('ghost-dance', 'Ghost Dance', 65, ['Cooldown Recovery II'], 'Gives energy shield back when you are hit', 87, note='Gem level 17 from level 72. 30 Spirit. Both weapon sets.'),
        skill('wind-dancer', 'Wind Dancer', 65, [], 'More evasion until you get hit: 15% effective life', 87, note='Gem level 12 is enough. 30 Spirit. Both weapon sets.'),
        skill('into-the-shadows', 'Into The Shadows', 75, ['Beguiling Shades', 'Cooldown Recovery II'], 'Hides you for 2 seconds after a hit', note='Comes with the fourth trial. Works by itself, no Spirit.'),
        skill('eviscerate-5', 'Eviscerate', 83, cut + ['Chaos Attunement'], 'Fifth socket: 20% of your damage again as chaos', 89, 1, 'The socket needs a Perfect Jeweller’s Orb, about 0.33 div.'),
        skill('ghost-dance-2', 'Ghost Dance', 88, ['Cooldown Recovery II', 'Direstrike II'], '70% increased attack damage on low life', note='Quality 20%: then all auras take 138 of your 148 Spirit. Direstrike II costs 40.'),
        skill('wind-dancer-2', 'Wind Dancer', 88, ['Direstrike I'], '50% increased attack damage on low life', note='Gem level 12 is enough. 30 Spirit, Direstrike I 20 more.'),
        skill('eviscerate-maps', 'Eviscerate', 90, cut[:3] + ['Perpetual Charge', 'Close Combat II'], 'In maps you need Engage only for every second pack', 0, 1, 'Before bosses: Chaos Attunement instead of Perpetual Charge.')]
    spirit = {'q2': '30 Spirit: enough for Herald of Ice', 'q14': '30 Spirit for the auras at 65', 'q24': '40 Spirit for the auras at 65'}; up = lambda n, l, what, w, how: step('gems-%d' % n, 'change', l, what, w, [how])
    steps = [start()] + quests(g, spirit, {'q11': ('+25% stun threshold', 'Pick Stun Threshold.')}) + [
        step('trial-1', 'trial', 22, 'Do the Trial of the Sekhemas', 'You become an Assassin', ['The key is from Balbala in the Traitor’s Passage.', 'Take Damage against Unique Targets, then Prospero’s Blade.', 'From then on unique bosses can drop coins. You can wear two.'], True, area=SEKHEMAS, areaLevel=22, act=2, ascendancy=2),
        step('trial-2', 'trial', 38, 'Do the Trial of Chaos', '15% more damage against rares and bosses', ['The key is from Xyclucian in the Chimeral Wetlands.', 'Take Critical Hits against Unique Targets and Reaper’s Touch.'], True, area=CHAOS, areaLevel=38, act=3, ascendancy=2),
        step('keep-redbeak', 'change', 9, 'Keep one Redbeak in your stash', 'It is your off hand again from 65 to 77', ['The other one you can sell.']),
        change41('Refund the two small Critical Damage points, take Frenetic.'), tough(), step('save-money', 'buy', 50, 'Keep about 3 div for level 65', 'For the cheap set and Benevolence', must=True),
        step('gems-65', 'buy', 65, 'Get the gems for the new build', 'New supports and three auras, about 0.3 div', ['Eviscerate needs 20% quality: 4 Gemcutter’s Prisms.', 'Withering Presence, Ghost Dance, Wind Dancer: 90 Spirit.', 'All supports are on the Gems page.'], True),
        step('trial-3', 'trial', 65, 'Do the third trial', 'Life and mana back when you kill something big', ['Take Life and Mana on Kill and Soul Collector.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        up(16, 66, 'Raise Engage and Eviscerate to 16', 'From 16 on Engage gives 3 charges per press', 'Use an Uncut Skill Gem (Level 16) on each.'), up(18, 78, 'Raise Eviscerate and Engage to 18', 'One gem level is about 8% damage', 'Use an Uncut Skill Gem (Level 18) on each.'), up(19, 84, 'Raise Eviscerate to 19', 'One gem level is about 8% damage', 'Use an Uncut Skill Gem (Level 19) on it. Check its 20% quality.'),
        step('trial-4', 'trial', 75, 'Do the fourth trial', 'Hides you for 2 seconds after a hit', ['Take Reduced Enemy Detection Range and Into the Shadows.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        step('fifth-socket', 'buy', 83, 'Buy one Perfect Jeweller’s Orb', 'Fifth socket for Eviscerate, about 0.33 div', ['Then add Chaos Attunement. Now you are ready for T15 maps.']),
        step('eviscerate-20', 'buy', 90, 'Buy Eviscerate level 20', '8% damage, about 3.3 div', ['It needs 20% quality again: about 0.05 div.'])] + gemLevels(8)
    targets = [
        {'level': 9, 'min': {'str': 14, 'dex': 11, 'speed': 37}, 'why': 'Agnar needs 14 Strength: wear an Amber Amulet'},
        {'level': 16, 'min': {**fcl(15), 'str': 22, 'dex': 20, 'int': 20}, 'why': 'Every new act takes 10% off your resistances'},
        {'level': 27, 'min': {**fcl(20), 'str': 40, 'dex': 28, 'int': 20}, 'why': 'Thrillsteel needs 40 Strength'},
        {'level': 31, 'min': {**fcl(30), 'str': 40, 'dex': 32, 'int': 20}, 'why': 'Act 3 takes another 10% off your resistances'},
        {'level': 41, 'min': {**fcl(35), 'str': 41, 'dex': 41, 'int': 20}, 'why': 'Eviscerate needs 41 Strength and 41 Dexterity'},
        {'level': 46, 'min': {**fcl(40), 'str': 46, 'dex': 46, 'int': 20}, 'why': 'Act 4 takes 10% more. Eviscerate needs 46 and 46'},
        {'level': 53, 'min': {**fcl(50), 'str': 51, 'dex': 51, 'int': 20}, 'why': 'Act 5 takes 40% off: fix it with runes and rings'},
        {'level': 61, 'min': {**fcl(60), 'str': 57, 'dex': 57, 'int': 20}, 'why': 'The Beast in Act 6 hits with fire, cold and lightning'},
        {'level': 65, 'min': {**fcl(60), 'str': 64, 'dex': 82, 'int': 82, 'spirit': 100, 'speed': 30}, 'why': 'The auras need 82 Dexterity and 82 Intelligence'},
        {'level': 78, 'min': {**fcl(75), 'str': 75, 'dex': 88, 'int': 82, 'spirit': 100, 'speed': 30}, 'why': 'Fire, cold and lightning at 75% come first'},
        {'level': 85, 'min': {**fcl(75), 'chaos': 50, 'shield': 3700, 'life': 1400, 'evasion': 8700, 'str': 80, 'dex': 88, 'int': 115, 'spirit': 100, 'speed': 30}, 'why': 'Enough for T15 maps'},
        {'level': 88, 'min': {**fcl(75), 'chaos': 50, 'shield': 4100, 'life': 1300, 'evasion': 11000, 'str': 80, 'dex': 88, 'int': 115, 'spirit': 148, 'speed': 30}, 'why': 'Enough for T16 maps with bad modifiers'},
        {'level': 92, 'min': {**fcl(75), 'chaos': 65, 'shield': 4100, 'life': 1300, 'evasion': 10700, 'str': 86, 'dex': 88, 'int': 115, 'spirit': 148, 'speed': 30}, 'why': 'The finished build: 30k effective life'}]
    needs = [
        {'id': 'redbeak', 'do': 'Keep one Redbeak', 'why': 'Your off hand from 65 to 77', 'step': 'keep-redbeak', 'from': 9},
        {'id': 'money', 'do': 'Keep about 3 div', 'why': 'For the cheap set and Benevolence', 'price': 'about 3 div', 'step': 'save-money', 'from': 50},
        {'id': 'gold', 'do': 'Keep gold for %d refunds' % out, 'why': 'Every refund costs gold', 'from': 55},
        {'id': 'spirit', 'do': 'Finish the quests: 24 points, 100 Spirit', 'why': 'Three auras and both weapon sets need them', 'step': 'q24', 'from': 58},
        {'id': 'benevolence', 'do': 'Buy Benevolence', 'why': 'The new tree is built for its chaos damage', 'price': 'up to 30 chaos', 'step': 'gear:weapon-benevolence', 'from': 60},
        {'id': 'belt', 'do': 'Buy Coward’s Legacy', 'why': 'With 2 charm slots. Without it: 37% less damage', 'price': 'up to 8 chaos', 'step': 'gear:belt-coward', 'from': 60},
        {'id': 'rune', 'do': 'Buy Fenumus’ Rune of Agony', 'why': 'Into Benevolence: 13% extra chaos damage', 'price': 'about 0.03 div', 'from': 60},
        {'id': 'helmet', 'do': 'Buy a helmet with two resistances', 'why': 'For example a Brigand Mask', 'price': 'up to 16 exalted', 'step': 'gear:helmet-65', 'from': 62},
        {'id': 'chest', 'do': 'Buy a chest with resistances', 'why': 'For example a Sleek Jacket', 'price': 'up to 16 exalted', 'step': 'gear:chest-65', 'from': 62},
        {'id': 'gloves', 'do': 'Buy gloves with +2 melee levels', 'why': '16% damage', 'price': 'up to 8 chaos', 'step': 'gear:gloves-melee', 'from': 62},
        {'id': 'boots', 'do': 'Buy boots with “Cannot be Frozen”', 'why': 'With 30% speed and two resistances', 'price': 'up to 5 chaos', 'step': 'gear:boots-65', 'from': 62},
        {'id': 'amulet', 'do': 'Buy an amulet with +2 melee levels', 'why': '16% damage, shield and a resistance', 'price': 'up to 23 chaos', 'step': 'gear:amulet-melee-2', 'from': 62},
        {'id': 'rings', 'do': 'Buy the two rings', 'why': 'Their Strength and Intelligence carry gems and auras', 'price': 'up to 5 chaos each', 'step': 'gear:ring1-chaos', 'from': 62},
        {'id': 'gems', 'do': 'Get the new supports and three auras', 'why': 'Eviscerate needs 20% quality', 'price': 'about 0.3 div', 'step': 'gems-65', 'from': 62}]
    twice = sum(1 for i, p in enumerate(pts) if p.get('set') and any(q['node'] == p['node'] and not q.get('out') for q in pts[:i]))
    respec = {'level': 65, 'do': 'Move to the finished build', 'why': '6 times the boss damage, and you are 9 times tougher', 'pointsOut': out, 'pointsStay': stay,
              'how': ['Do it in one go, not piece by piece.', 'First the refunds, then the new points. %d old points go later.' % bridges, '%d refunded points come back, but for one weapon set only.' % twice, 'Then sell Agnar, Seven-League Step and The Wanderer.'], 'needs': needs}
    save({'format': 1, 'id': 'shadow', 'name': 'Shadow', 'line': 'Shadow. Two buttons: stab, then jump from enemy to enemy.', 'class': 'Shadow', 'ascendancy': 'Shadow1', 'patch': '1.0.1', 'prices': '28 December 2026', 'source': 'The overlay’s own guide. Level 1 to 65 after Lazy Exile', 'sourceUrl': L['src'][1],
          'notes': ['After level 65 it is proven with Path of Building maths, not yet in the game.', 'Prices are from 28 December 2026. For cheap items the limit has some room: my estimate.', 'Resistance goals before level 78 are my estimate. The later ones are from the guide.', 'Attribute points follow what your items need, so some differ from the guide’s tree.', 'The points for weapon set 2 have my own order: in the guide’s order four hang in the air.', 'Prices of charms and flasks are a guess.'],
          'play': press(g, mark=30) + [{'from': 65, 'to': 100, 'do': ['Run into the pack. At about 2 m press Engage once, then Eviscerate.', 'Still a charge left? Open the next pack with Eviscerate.', 'Never press Engage while Eviscerate is running.'], 'boss': 'Engage three times, then Eviscerate. After that: Engage twice, Eviscerate, again and again. Leave when a red flash starts.'}],
          'points': pts, 'gear': gear, 'gems': gems, 'steps': steps, 'targets': targets, 'respec': respec})

# ==== Whirling Thunder: Monk, Martial Artist =======================================================================
def monk():
    g = load(GUIDE + 'G3.json'); L = g['lvl']; slot = {s['id']: s for s in g['gear']['slots']}; url = lambda id, k: slot[id][k]['search']['url']; buy = {b[0]: b[5] for b in L['buy']}; at = 67; end = at - 1      # 67: the Sinister Quarterstaff can't be worn earlier. The guide says 65
    # Changed against the guide, all with Path of Building numbers of 29 Dec 2026. Since 1.0 Ailith's Chimes gives one power charge per use, the guide counted one per combo: so Overflowing Power (more charges) gives nothing, Ingenuity (25 Intelligence) takes its place.
    # Chaos Inoculation only with Morior Invictus at 88: before that it makes him weaker. The late points: first what makes him tougher and the 25 Intelligence, so that no ring or boot needs attributes
    late = {67: [52971, 48736, 3251, 10131, 50755, 39567], 68: 34316, 69: 18314, 70: 58593, 71: 24165, 72: 8908, 73: 13711, 74: 30562, 75: 34621, 76: 10944, 77: 55193, 78: 19355, 79: 62230, 80: 32701, 81: 4552, 82: 17215, 83: 17668, 84: 29306, 85: 43877, 86: 51522, 87: 56493, 88: 56349, 89: 41529, 90: 29959, 91: 38541, 92: 13419}
    order = [(n, l) for l in late for n in (late[l] if isinstance(late[l], list) else [late[l]])]; moved = {n for n, l in order}; old = [x for x in g['tree']['order'] if not asc(x[0]) and x[0] != 65204]; assert moved == {n for n, l in old if l > 65} | {56349, 39567, 10944, 55193}; g['tree']['order'] = [x for x in old if x[0] not in moved] + order
    trials = {1: (22, 52295, 39595), 2: (38, 20437, 39552), 3: (65, 53280, 41751), 4: (75, 65228, 61586)}
    why = {n: w[0].upper() + w[1:] for _, n, _, w in L['stops']}
    why.update({62984: '24% evasion and energy shield', 31433: '20% elemental damage with attacks', 12611: '20% damage each for burning, chilled and shocked enemies', 39595: 'Each damage line on your gloves: 10 to 23% extra damage', 20437: '+5 to all attributes', 39552: 'Five runes on your body: up to 90% resistances', 41751: 'Two combo instead of one', 61586: 'Every hit gives combo: two buttons are enough now',
        34168: '35% damage, nearly always on', 34300: 'Skills cost 15% less, your mana comes back faster', 32671: 'For a rare Emerald', 34324: 'Evasion on your chest also gives energy shield', 39567: '25 Intelligence for Elemental Conflux', 40166: '8% attack speed, skills cost 15% less', 56349: 'Only with Morior Invictus on: your life becomes 1',
        2113: '30% critical damage and 25 Dexterity', 37514: '8% attack speed', 49356: '20% energy shield and evasion', 22613: 'For a rare Emerald', 51396: 'For a rare Emerald', 9444: 'Counts one more power charge: 3 more bolts', 25362: '20% attack damage, up to 40% more with combo', 53779: 'For a rare Emerald, later Heart of the Well', 28963: '6% attack speed and faster combo',
        53150: '50% damage against rares and bosses', 55193: 'Energy shield on your helmet also gives evasion', 31683: 'For a rare Emerald', 52971: 'Auras cost 10% less Spirit', 34316: '30% energy shield and evasion with a quarterstaff', 29306: '15% attack speed while you have mana', 56493: '6% attack speed, 30% evasion while you hit', 30562: '20% energy shield and evasion, curses are weaker', 62230: '50% energy shield, it comes back a little later',
        26598: 'Thrillsteel needs 40 Strength at level 27', 11825: 'Eviscerate needs 41 at level 41', 54984: 'Eviscerate needs 41 at level 41', 34015: 'Eviscerate needs 41 at level 41', 24287: 'Eviscerate needs 41 at level 41'})
    # While levelling as for the Shadow. After the change: 25 Strength for the red supports (Morior Invictus needs 41), 104 Dexterity for the staff, the rest Intelligence for Elemental Conflux and the helmet
    picks = {'levelling': {11825: D, 54984: D, 34015: D, 24287: D, 56045: D},
             'finished': {**{n: I for n in (61196, 16387, 51741, 16705, 42379, 31765, 3463, 59538, 722, 4328, 14267, 10131, 32701)}, **{n: S for n in (14446, 15671, 14262, 47976, 24165, 48736, 3251)}, **{n: D for n in (57821, 15775, 30808, 61403, 41017, 12253, 14658)}},
             'out': {41: 'Frenetic is better from now on', 48: 'Aspect of the Sisters now connects the big ones'},
             'why': (LEVEL_WHY, {S: 'Red supports need 25 Strength, Morior Invictus 41', D: 'Staff and Wind Dancer need 104 Dexterity', I: 'Elemental Conflux needs it, the helmet at 80 needs 115'})}
    pts, out, stay, bridges = points(g, 44683, trials, picks, why, {}, spare={63: 20024, 64: 44223, 65: (4157, 34168, 55088), 66: 23915}, at=at, after={56349: 'gear:chest-morior'})
    gear = levelling(g, [
        wear('amulet-amber', 'Amulet', 8, 'an Amber Amulet', '10 Strength, so you can hold Agnar at level 9', 'Amber Amulet', 11, must=True, how=['Any one works, even a white one.'], stats=[st('+# to Strength', 10, 15)], price='up to 5 exalted', search=link(base='Amber Amulet', level=9), buy=6),
        wear('amulet-surefooted', 'Amulet', 12, 'Surefooted Sigil', 'Longer dodge roll. Its Dexterity carries Eviscerate later', 'Jade Amulet', end, True, how=['Put on Polcirkeln first: from now on its Strength holds Agnar.'] + anoint('Honed Blade', '50% increased damage against rares and bosses', 'Guilt, Disgust, Ire, about 0.02 div'), stats=[nice('+# to Dexterity', 20, 30), nice('+# to maximum Life', 40, 60)], price='up to 2 chaos', search=buy['Surefooted Sigil'], buy=9)], end, end)
    for w in gear:
        if w['id'] == 'gloves-lochtonial': w['how'] = ['Only until your first trial: then rare gloves are better.']; del w['until'], w['runes'], w['sockets']
        if w['id'].endswith('greentusk'): w['until'] = end; w['how'] = w.get('how', []) + ['Sell them again at level %d.' % at]
        if w['slot'] == 'Life flask': w['until'] = 87      # with Chaos Inoculation he has 1 life
    lines = 'count:added damage lines'; melee = '+# to Level of all Melee Skills'; chance = '#% increased Critical Hit Chance'; bonus = '#% increased Critical Damage Bonus'; res = 'sum:elemental resistance'; speed = '#% increased Attack Speed'; dex = '+# to Dexterity'; leech = 'Leech #% of Physical Attack Damage as Mana'; miss = 'Into the sockets: Greater Runes for the resistances you miss.'; also = 'Another base with evasion and energy shield is fine too.'
    q = unpack(link(category='armour.gloves', level=22)); q['stats'].append({'type': 'count', 'value': {'min': 3}, 'filters': [{'id': 'explicit.stat_%d' % n} for n in (3032590688, 1573130764, 4067062424, 1754445556)]}); q['filters']['type_filters']['filters']['rarity'] = {'option': 'nonunique'}; three = pack(q)      # any three of physical, fire, cold and lightning
    jewel = lambda n, until=0: wear('jewel%d-emerald' % n, 'Jewel %d' % n, at, 'a rare Emerald', 'Each good one is 2 to 4% damage', 'Emerald', until, how=['Buy one after the other.', 'You die too often? Take energy shield in percent instead.'], stats=[st(bonus, 12), st(speed, 2), nice('#% increased Damage with Quarterstaves', 8)], price='about 1 chaos (a guess)', search=url('jewels', 's'), buy=at - 2)
    ring = lambda n: wear('ring%d-damage' % n, 'Ring %d' % n, at, 'a ring with 3 damage lines', 'Fire, cold and lightning damage, and your resistances', '', must=True, need=(65, 0, 0, 0), how=['A Topaz, Ruby or Sapphire Ring has 20 to 30% resistance by itself.', 'Take the resistances you still miss.'], stats=[st(lines, 3), st(res, 40)], price='up to 25 chaos', search=relink(url('ring1', 's'), at, {RES: 40}), buy=at - 3)
    gear += [
        wear('gloves-three', 'Gloves', 22, 'rare gloves with 3 damage lines', 'Each line becomes 10 to 12% extra damage', '', end, must=True, need=(22, 0, 0, 0), how=['Any three of physical, fire, cold and lightning. Small ones are fine.', 'Put them on when you have Way of the Stonefist. Their lines change.', 'Attack speed on them is a bonus: it gives you Onslaught.', 'Boar Idol in the socket: 1 Rage per hit, about 8 exalted.'], stats=[st(lines, 3), nice(speed, 5)], runes=['Boar Idol'], sockets=1, price='about 1 exalted (a guess)', search=three, buy=19, after='p:39595'),
        wear('weapon-staff', 'Weapon', at, 'a rare Sinister Quarterstaff', 'Both new skills need a quarterstaff', 'Sinister Quarterstaff', 91, must=True, how=['Any quarterstaff with these numbers is fine.', 'Attack speed is already counted in the damage per second.', 'Runes: about 0.1 div together.'], stats=[st(melee, 4), st('prop:Elemental DPS', 300), st('prop:Critical Hit Chance', 14)], runes=['Farrul’s Rune of the Hunt', 'Saqawal’s Rune of the Sky'], sockets=2, price='up to 3 div', search=relink(url('main', 's'), at), buy=64),
        wear('helmet-67', 'Helmet', at, 'a rare Brigand Mask', 'Critical chance has to come from your gear', 'Brigand Mask', 79, must=True, how=[also, miss], stats=[st(chance, 25), st(res, 25), nice('prop:Energy Shield', 60)], runes=['Greater Desert Rune'], sockets=1, price='up to 16 exalted', search=relink(url('helm', 's'), at, es=60, ev=150), buy=64),
        wear('chest-67', 'Chest', at, 'a rare Sleek Jacket with Spirit', 'The Spirit is for Direstrike II', 'Sleek Jacket', 87, must=True, how=[also, 'No Spirit on it? Then leave Direstrike II out for now.', miss], stats=[st(res, 50), st('+# to Spirit', 20, 30), nice('prop:Energy Shield', 200), nice('prop:Evasion Rating', 400)], runes=['Greater Storm Rune', 'Greater Glacial Rune'], sockets=2, price='up to 1 chaos', search=link(category='armour.chest', stats={RES: 50, 'explicit.stat_3981240776': 20}, level=at, es=120, ev=250), buy=64),
        wear('gloves-melee', 'Gloves', at, 'rare gloves with +2 melee levels', 'Two damage lines and higher skill levels', '', 88, must=True, need=(65, 0, 0, 0), how=['Read them before you put them on: then the lines change.', 'Lines like “14 to 23 fire damage” become 15 to 16% extra damage.', 'Attack speed on them is worth as much as a damage line: Onslaught.'], stats=[st(melee, 2), st(lines, 2), nice(speed, 5)], runes=['The Greatwolf’s Rune of Claws'], sockets=1, price='up to 18 chaos', search=relink(url('gloves', 's'), at), buy=64),
        wear('boots-67', 'Boots', at, 'rare Wanderer Shoes', 'Speed and two resistances', 'Wanderer Shoes', 79, must=True, how=[also, miss], stats=[st('#% increased Movement Speed', 30), st(res, 60)], runes=['Greater Glacial Rune'], sockets=1, price='up to 16 exalted', search=relink(url('boots', 's'), at, ev=150, es=45), buy=64),
        wear('belt-coward', 'Belt', at, 'Coward’s Legacy', 'You count as on low life. Without it: 39% less damage', 'Mail Belt', unique=True, must=True, how=['It must have 2 charm slots.', 'The less Strength it takes, the better.'], stats=[st('Has # Charm Slots', 2), nice(dex, 20, 30)], price='up to 5 chaos', search=relink(url('belt', 's'), more={'implicit.stat_1416292992': 2}), buy=62),
        wear('amulet-melee', 'Amulet', at, 'a rare amulet with +3 melee levels', 'Each level is about 5% damage', '', need=(65, 0, 0, 0), how=anoint('Defiance', 'up to 25% more effective life on low life', 'Envy, Guilt, Ire, about 0.02 div') + ['Too expensive now? Keep Surefooted Sigil and buy it later.'], stats=[st(melee, 3), nice(bonus, 25), nice('#% increased maximum Energy Shield', 40), nice('+# to maximum Energy Shield', 40)], price='up to 3 div', search=relink(url('amulet', 's'), at), buy=64),
        ring(1), ring(2),
        wear('charm2-hope', 'Charm 2', at, 'Nascent Hope', 'Against freezing', 'Thawing Charm', unique=True, price='up to 4 chaos', search=url('charms', 's')),
        wear('mana-flask-67', 'Mana flask', at, 'an Ultimate Mana Flask, 60% more mana', 'Mana is your limit on long bosses', 'Ultimate Mana Flask', how=['Bring its quality to 20%.'], stats=[st('#% increased Amount Recovered', 60, 70), nice('#% increased maximum Charges', 40)], price=CHEAP, search=link(base='Ultimate Mana Flask', stats={'explicit.stat_700317374': 60})),
        jewel(1, 87), jewel(2), jewel(3), jewel(4), jewel(5),
        wear('helmet-tiara', 'Helmet', 80, 'a rare Ancestral Tiara', '280 energy shield. You can keep it until the end', 'Ancestral Tiara', must=True, how=[miss], stats=[st('prop:Energy Shield', 280), st(chance, 25), st(res, 25)], runes=['Greater Desert Rune'], sockets=1, price='up to 12 exalted', search=url('helm', 's'), buy=78, after='p:32701:2'),
        wear('boots-daggerfoot', 'Boots', 80, 'rare Daggerfoot Shoes', 'The same boots with more evasion and energy shield', 'Daggerfoot Shoes', how=['You can keep them until the end.', miss], stats=[st('#% increased Movement Speed', 30, 35), st(res, 60), nice('prop:Evasion Rating', 180), nice('prop:Energy Shield', 55)], runes=['Greater Storm Rune'], sockets=1, price='up to 10 exalted', search=url('boots', 's'), buy=78),
        wear('chest-morior', 'Chest', 88, 'Morior Invictus', 'From 14k to 27k effective life: the biggest jump of all', 'Grand Regalia', unique=True, must=True, how=['Fill all four sockets: every line counts for each of them.', 'Put it on before you take Chaos Inoculation.'], stats=[st('prop:Sockets', 4), st('+# to Spirit per Socket filled', 10, 14, sure=True), st('+#% to all Elemental Resistances per Socket filled', 8, 10, sure=True)], runes=['Greater Iron Rune'] * 3 + ['Greater Glacial Rune'], sockets=4, price='up to 10 div', search=link('Morior Invictus', 'Grand Regalia', stats={'explicit.stat_4163415912': 10, 'explicit.stat_2593651571': 8}), buy=85),
        wear('jewel1-heart', 'Jewel 1', 88, 'Heart of the Well', '8% damage: the best thing for the money', 'Diamond', unique=True, how=['Into the socket next to the points Crashing Wave and Whirling Assault.', '9% and 9% are fine, 15% and 15% are perfect.'], stats=[st('Gain #% of Damage as Extra Lightning Damage', 9, 15, sure=True), st('Gain #% of Damage as Extra Cold Damage', 9, 15, sure=True)], price='up to 1 div', search=url('jewels', 'f'), buy=86),
        wear('gloves-lines', 'Gloves', 89, 'better rare gloves with 3 lines', 'The third line is 9% more damage', '', need=(65, 0, 0, 0), how=['Fire, cold and lightning, with +2 melee levels.', 'The bigger the numbers, the better: 15 to 23% extra damage each.', 'Mana leech on them? Then Oisín’s Oath instead of Efficiency II.', 'Money left? Emergent Possibility in the socket, about 6 div.'], stats=[st(melee, 2), st(lines, 3), nice(speed, 5), nice(leech, 8)], runes=['The Greatwolf’s Rune of Claws'], sockets=1, price='up to 12 div', search=url('gloves', 'f'), buy=87),
        wear('weapon-staff-360', 'Weapon', 92, 'a better rare quarterstaff', 'Only 12% more damage: buy it last', 'Sinister Quarterstaff', how=['Look between 2 and 5 div first: sometimes one is just as strong.', 'Attack speed is already counted in the damage per second.'], stats=[st(melee, 4, 5), st('prop:Elemental DPS', 360), st('prop:Critical Hit Chance', 18)], runes=['Farrul’s Rune of the Hunt', 'Saqawal’s Rune of the Sky'], sockets=2, price='up to 25 div', search=relink(url('main', 'f'), crit=18), buy=91)]
    thunder = ['Culmination II', 'Execute III', 'Elemental Armament II', 'Nova Projectiles']; assault = ['Culmination II', 'Ailith’s Chimes', 'Rage III', 'Efficiency II']; boss = 'Before a boss: Elemental Penetration instead of Nova Projectiles.'
    gems = levellingGems(g, {'bloodied-blade': 'Too little Strength at first: Elemental Armament II from level 8, Rage III from 16.', 'charged-slash': 'Give Elemental Armament II to this one first.', 'herald-of-ice': 'Gem level 5 is enough until level 30, then up to level 8.', 'freezing-mark': 'Gem level 8 is enough until level 38, then up to level 9.', 'engage': 'You tick the weapon set in the skill panel.', 'eviscerate': 'You tick the weapon set in the skill panel.'}, end, mark=30) + [
        skill('whirling-assault', 'Whirling Assault', at, assault, 'Makes your power charge, hits everything next to you', 69, note='Quality 20%.'),
        skill('falling-thunder', 'Falling Thunder', at, thunder, 'Your damage: 6 to 7 bolts in a full circle', 69, note='Quality 20%. ' + boss),
        skill('elemental-conflux', 'Elemental Conflux', at, ['Direstrike II'], 'Always on. About 20% more damage', note='Gem level 15: it needs 113 Intelligence. 60 Spirit, Direstrike II 40 more.'),
        skill('wind-dancer', 'Wind Dancer', at, ['Maim'], 'Always on. More evasion until you are hit', note='Gem level 14 is enough. 30 Spirit.'),
        skill('falling-thunder-5', 'Falling Thunder', 70, thunder + ['Heightened Charges'], 'Fifth socket: charges count double more often', note='Quality 20%. ' + boss, after='fifth-socket'),
        skill('whirling-assault-5', 'Whirling Assault', 70, assault + ['Charge Profusion II'], 'Fifth socket: 30% chance for one more charge', note='The socket needs a Perfect Jeweller’s Orb, about 0.33 div.', after='fifth-socket')]
    spirit = {'q2': '30 Spirit: enough for Herald of Ice', 'q14': '30 Spirit for the auras at %d' % at, 'q24': '40 Spirit for the auras at %d' % at}; up = lambda n, l: step('gems-%d' % n, 'change', l, 'Raise both main gems to level %d' % n, 'One gem level is about 5% damage', ['Whirling Assault and Falling Thunder.', 'Use an Uncut Skill Gem (Level %d) on each.' % n])
    steps = [start()] + quests(g, spirit, {'q11': ('+25% stun threshold', 'Pick Stun Threshold.')}) + [
        step('trial-1', 'trial', 22, 'Do the Trial of the Sekhemas', 'You become a Martial Artist', ['The key is from Balbala in the Traitor’s Passage.', 'Take Evasion and Energy Shield, then Way of the Stonefist.', 'Then put on the rare gloves with three added damage lines.'], True, area=SEKHEMAS, areaLevel=22, act=2, ascendancy=2),
        step('trial-2', 'trial', 38, 'Do the Trial of Chaos', 'Opens five places for runes on your body', ['The key is from Xyclucian in the Chimeral Wetlands.', 'Take Attributes, then Runic Meridians.', 'Then put five runes on your body.'], True, area=CHAOS, areaLevel=38, act=3, ascendancy=2),
        step('body-runes', 'change', 38, 'Put five runes on your body', '90% resistances in total, for about 5 exalted', ['Runic Meridians from the second trial opens the five places.', '2 Greater Desert, 2 Greater Storm, 1 Greater Glacial Rune.', 'One resistance is fine already? Take more of the others.', 'You can change them later, but the old ones are lost.'], True, after='p:39552'),
        change41('Refund the two small Critical Damage points, take Frenetic.'), tough(), step('save-money', 'buy', 50, 'Keep about 4 div for level %d' % at, 'Staff, gloves, belt, rings and cheap armour', ['The amulet can come later. It costs another 2 to 3 div.'], True),
        step('trial-3', 'trial', 65, 'Do the third trial', 'Two combo instead of one, after the change at %d' % at, ['Take Attack Speed and Martial Adept.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        step('gems-67', 'buy', at, 'Get the gems for the new build', 'Two attacks, two auras and supports, about 0.2 div', ['Whirling Assault and Falling Thunder: gem level 16, 20% quality.', 'Elemental Conflux and Wind Dancer are always on.', 'Ailith’s Chimes is the heart of the build, about 0.03 div.', 'All supports are on the Gems page.'], True),
        step('test-charges', 'change', 68, 'Check your charges on one lonely enemy', 'It shows whether everything is set up right', ['Hit it once with your normal attack, then Whirling Assault once.', 'You should have exactly 1 power charge.', 'None? Whirling Assault needs Culmination II and Ailith’s Chimes.'], after='gem:whirling-assault'),
        step('fifth-socket', 'buy', 70, 'Buy two Perfect Jeweller’s Orbs', 'A fifth support for both attacks, 0.33 div each', ['First Falling Thunder: add Heightened Charges.', 'Then Whirling Assault: add Charge Profusion II.']),
        up(17, 72), up(18, 78), up(19, 84),
        step('trial-4', 'trial', 75, 'Do the fourth trial', 'Every hit gives combo: two buttons are enough then', ['Take the next Attack Speed, then Martial Master.', 'From now on you don’t need the normal hit any more.'], True, area=SEKHEMAS + ' ' + CHAOS, ascendancy=2),
        step('anoint-greatsword', 'change', 88, 'Put Greatsword on your amulet', '14% more damage, but 20% less effective life', ['Guilt, Disgust, Envy, about 0.05 div.', 'You die often? Then keep Defiance.'], after='gear:chest-morior'),
        step('thunder-20', 'buy', 90, 'Raise Falling Thunder to level 20', '5% damage, about 3.5 div', ['It takes an Uncut Skill Gem (Level 20).', 'Whirling Assault can stay at 19.'])] + gemLevels(8)
    targets = [
        {'level': 9, 'min': {'str': 14, 'dex': 11, 'speed': 37}, 'why': 'Agnar needs 14 Strength: wear an Amber Amulet'},
        {'level': 16, 'min': {**fcl(15), 'str': 22, 'dex': 20, 'int': 20}, 'why': 'Every new act takes 10% off your resistances'},
        {'level': 27, 'min': {**fcl(20), 'str': 40, 'dex': 28, 'int': 20}, 'why': 'Thrillsteel needs 40 Strength'},
        {'level': 31, 'min': {**fcl(30), 'str': 40, 'dex': 32, 'int': 20}, 'why': 'Act 3 takes another 10% off your resistances'},
        {'level': 41, 'min': {**fcl(50), 'str': 41, 'dex': 41, 'int': 20}, 'why': 'The runes on your body give 90% together'},
        {'level': 46, 'min': {**fcl(50), 'str': 46, 'dex': 46, 'int': 20}, 'why': 'Act 4 takes 10% more. Eviscerate needs 46 and 46'},
        {'level': 53, 'min': {**fcl(60), 'str': 51, 'dex': 51, 'int': 20}, 'why': 'Act 5 takes 40% off: fix it with runes and rings'},
        {'level': 61, 'min': {**fcl(60), 'str': 57, 'dex': 57, 'int': 20}, 'why': 'The Beast in Act 6 hits with fire, cold and lightning'},
        {'level': at, 'min': {**fcl(60), 'str': 25, 'dex': 104, 'int': 113, 'spirit': 119, 'speed': 30}, 'why': 'The staff needs 104 Dexterity'},
        {'level': 78, 'min': {**fcl(75), 'str': 25, 'dex': 104, 'int': 113, 'spirit': 119, 'speed': 30}, 'why': 'Fire, cold and lightning at 75% come first'},
        {'level': 80, 'min': {**fcl(75), 'shield': 2600, 'evasion': 5900, 'str': 25, 'dex': 104, 'int': 115, 'spirit': 119, 'speed': 30}, 'why': 'Enough for T11 to T15 maps. Big slams still hurt'},
        {'level': 88, 'min': {**fcl(75), 'shield': 3600, 'evasion': 8600, 'str': 41, 'dex': 104, 'int': 115, 'spirit': 119, 'speed': 30}, 'why': 'Enough for T16 maps. Walk out of big slams'},
        {'level': 92, 'min': {**fcl(75), 'shield': 3900, 'evasion': 8600, 'str': 41, 'dex': 104, 'int': 115, 'spirit': 119, 'speed': 30}, 'why': 'The finished build: about 28k effective life'}]
    needs = [
        {'id': 'money', 'do': 'Keep about 4 div', 'why': 'Staff, gloves, belt, rings and cheap armour', 'price': 'about 4 div', 'step': 'save-money', 'from': 50},
        {'id': 'gold', 'do': 'Keep gold for %d refunds' % out, 'why': 'Every refund costs gold', 'from': 55},
        {'id': 'spirit', 'do': 'Finish the quests: 24 points, 100 Spirit', 'why': 'The tree and the auras need them', 'step': 'q24', 'from': 58},
        {'id': 'belt', 'do': 'Buy Coward’s Legacy', 'why': 'With 2 charm slots. Without it: 39% less damage', 'price': 'up to 5 chaos', 'step': 'gear:belt-coward', 'from': 62},
        {'id': 'staff', 'do': 'Buy a quarterstaff with +4 melee levels', 'why': 'Both new skills only work with a quarterstaff', 'price': 'up to 3 div', 'step': 'gear:weapon-staff', 'from': 64},
        {'id': 'gloves', 'do': 'Buy gloves with +2 melee levels', 'why': 'And two added damage lines', 'price': 'up to 18 chaos', 'step': 'gear:gloves-melee', 'from': 64},
        {'id': 'rings', 'do': 'Buy the two rings', 'why': 'Three damage lines and 40% resistances on each', 'price': 'up to 25 chaos each', 'step': 'gear:ring1-damage', 'from': 64},
        {'id': 'helmet', 'do': 'Buy a helmet with 25% critical chance', 'why': 'For example a Brigand Mask', 'price': 'up to 16 exalted', 'step': 'gear:helmet-67', 'from': 64},
        {'id': 'chest', 'do': 'Buy a chest with resistances and Spirit', 'why': 'For example a Sleek Jacket', 'price': 'up to 1 chaos', 'step': 'gear:chest-67', 'from': 64},
        {'id': 'boots', 'do': 'Buy boots with 30% speed', 'why': 'And 60% resistances together', 'price': 'up to 16 exalted', 'step': 'gear:boots-67', 'from': 64},
        {'id': 'gems', 'do': 'Get the new gems and supports', 'why': 'Both attacks need 20% quality', 'price': 'about 0.2 div', 'step': 'gems-67', 'from': 64}]
    respec = {'level': at, 'do': 'Move to staff, spin and thunder', 'why': '1.7 times Agnar’s boss damage, and you are much tougher', 'pointsOut': out, 'pointsStay': stay,
              'how': ['Do it in one go, and only when you have everything.', 'First the refunds, then the new points.' + (' %d old points go later.' % bridges if bridges else ''), 'Until the fourth trial: normal hit, Whirling Assault, Falling Thunder.', 'Then sell Agnar, both Greentusk, Seven-League Step and The Wanderer.'], 'needs': needs}
    save({'format': 1, 'id': 'monk', 'name': 'Whirling Thunder', 'line': 'Monk. Two buttons: spin to load up, then lightning bolts fly out all around you.', 'class': 'Monk', 'ascendancy': 'Monk1', 'patch': '1.0.1', 'prices': '29 December 2026', 'source': 'The overlay’s own guide, from an idea of Ronarray. Level 1 to 66 after Lazy Exile', 'sourceUrl': L['src'][1],
          'notes': ['Nobody has played this version yet. After level 67 it is Path of Building maths.', 'Since patch 1.0 Ailith’s Chimes gives one charge per use. The web guide counted five.', 'So it does about 1.5 million boss damage. Gloomswarm does 3.6, Shadow 7.1 million.', 'The change is at 67: the Sinister Quarterstaff can’t be worn earlier.', 'Not from the web guide: Chaos Inoculation at 88, both rings, Wind Dancer from 67.', 'Prices are from 29 December 2026, the ones for jewels are a guess.'],
          'play': press(g, end, 30) + [
              {'from': at, 'to': 74, 'do': ['Hit the pack once with your normal staff attack.', 'Whirling Assault: it makes a power charge.', 'Falling Thunder. Then the same again.'], 'boss': 'The same three, again and again. Mana flask when it drops below a third. Walk out of big slams, your charges stay.'},
              {'from': 75, 'to': 100, 'after': 'p:61586', 'do': ['Whirling Assault into the pack, then Falling Thunder.', 'In turns: each one loads the other.', 'Combo is gone after 6 seconds without a hit. Don’t stop for stragglers.'], 'boss': 'The same, in turns, right next to it. Mana flask when it drops below a third. Walk out of big slams, your charges stay.'}],
          'points': pts, 'gear': gear, 'gems': gems, 'steps': steps, 'targets': targets, 'respec': respec})

if __name__ == '__main__': gloomswarm(); shadow(); monk()
