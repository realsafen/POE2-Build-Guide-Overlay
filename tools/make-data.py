#!/usr/bin/env python3
"""Makes the small data files inside the program from Path of Building's tree (MIT licence) and the repoe-fork export of the game's own tables."""
import json, math, re, gzip, sys, os, glob
# Put these two next to the program's folder first (or set BUILDGUIDE_SOURCES to where they are):
#   ref/PathOfBuilding-PoE2-dev      https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2 , branch dev
#   gamedata/poe2-master             https://github.com/repoe-fork/poe2
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); G = os.environ.get('BUILDGUIDE_SOURCES', os.path.dirname(APP)) + '/'
P = G + 'ref/PathOfBuilding-PoE2-dev/src/'; R = G + 'gamedata/poe2-master/data/'; O = APP + '/data/'
def load(p): return json.load(open(p, encoding='utf-8'))
def clean(s): return re.sub(r'\[([^\]|]*\|)?([^\]]*)\]', r'\2', s).replace('\n', ' ')
def save(name, d):
    s = json.dumps(d, ensure_ascii=False, separators=(',', ':')); open(O + name + '.json', 'w', encoding='utf-8').write(s)
    b = gzip.compress(s.encode('utf-8'), 9, mtime=0); open(O + name + '.gz', 'wb').write(b); print(name, len(s) // 1024, 'KB, packed', len(b) // 1024, 'KB')

# ---- the passive tree -------------------------------------------------------------------------------------------
T = load(P + 'TreeData/1_0/tree.json'); C = T['constants']; radii = C['orbitRadii']; per = C['skillsPerOrbit']; angles = C.get('orbitAnglesByOrbit')
groups = T['groups']; nodes = []; edges = set(); keep = {}
def angle(o, i):
    if angles: return angles[o][i]
    n = per[o]
    if n == 16: return math.radians([0, 30, 45, 60, 90, 120, 135, 150, 180, 210, 225, 240, 270, 300, 315, 330][i])
    if n == 40: return math.radians([0, 10, 20, 30, 40, 45, 50, 60, 70, 80, 90, 100, 110, 120, 130, 135, 140, 150, 160, 170, 180, 190, 200, 210, 220, 225, 230, 240, 250, 260, 270, 280, 290, 300, 310, 315, 320, 330, 340, 350][i])
    return 2 * math.pi * i / n
for k, v in T['nodes'].items():
    if v.get('isOnlyImage'): continue
    g = groups[v['group'] - 1]
    if not g: continue
    a = angle(v['orbit'], v['orbitIndex']); r = radii[v['orbit']]; x = g['x'] + math.sin(a) * r; y = g['y'] - math.cos(a) * r
    t = 5 if v.get('classesStart') else 4 if v.get('isAscendancyStart') else 2 if v.get('isKeystone') else 3 if v.get('isJewelSocket') else 1 if v.get('isNotable') else 6 if v.get('isAttribute') else 0
    n = [int(k), v['stringId'], round(x), round(y), t, clean(v['name']), [clean(s) for s in v['stats']]]
    extra = {}
    if v.get('ascendancyName'): extra['asc'] = v['ascendancyName']
    if v.get('isSwitchable') and isinstance(v.get('options'), dict): extra['alt'] = {c: [clean(o.get('name', v['name'])), [clean(s) for s in o.get('stats', [])]] for c, o in v['options'].items() if isinstance(o, dict)}
    if v.get('isQuestReward') or v.get('isQuestFlagNode'): extra['quest'] = 1
    if v.get('isFreeAllocate'): extra['free'] = 1
    if v.get('isOnlyWeaponSet'): extra['setOnly'] = 1
    if v.get('unlockConstraint'): extra['need'] = v['unlockConstraint']['nodes']
    n.append(extra) if extra else None; nodes.append(n); keep[int(k)] = v
at = {n[0]: n for n in nodes}; bends = {}      # bends: the circle a link runs on (number in orbitRadii), minus = its middle lies on the other side
for k, v in keep.items():
    for c in v['connections']:
        j = c['id']; w = keep.get(j)
        if not w: continue
        o = c.get('orbit', 0); p, q = min(k, j), max(k, j); edges.add((p, q))
        if o and abs(o) < len(radii): bends[p, q] = o if k == p else -o
        elif o == 0 and v['group'] == w['group'] and v['orbit'] == w['orbit'] and v['orbit']:
            g = groups[v['group'] - 1]; dx, dy = at[q][2] - at[p][2], at[q][3] - at[p][3]; side = (g['x'] - (at[p][2] + at[q][2]) / 2) * dy - (g['y'] - (at[p][3] + at[q][3]) / 2) * dx; bends[p, q] = v['orbit'] if side >= 0 else -v['orbit']
classes = []
for c in T['classes']:
    if not c: continue
    start = [k for k, v in keep.items() if c['name'] in str(v.get('classesStart', ''))]
    classes.append({'name': c['name'], 'str': c['base_str'], 'dex': c['base_dex'], 'int': c['base_int'], 'start': start[0] if start else 0, 'id': c.get('integerId'), 'asc': [{'id': a['internalId'], 'name': a['name']} for a in c.get('ascendancies', []) if isinstance(a, dict)]})
save('tree', {'version': '1_0', 'nodes': nodes, 'edges': [[p, q, bends[p, q]] if (p, q) in bends else [p, q] for p, q in sorted(edges)], 'classes': classes})

# ---- areas ------------------------------------------------------------------------------------------------------
W = load(R + 'world_areas.json'); areas = []
for k, v in W.items():
    if not v.get('name') or v['name'] == 'NULL' or re.search(r'(?i)test|^NULL|Design|CharacterSelect', k): continue
    kind = 'town' if v['is_town'] else 'hideout' if k.startswith('Hideout') else 'trial' if re.match(r'(?i)sanctum|trial|ultimatum|chaos', k) or v['name'] in ('Trial of the Sekhemas', 'The Trial of Chaos') else 'campaign' if re.match(r'G\d', k) else 'map' if v['area_level'] >= 65 else 'other'
    areas.append([k, v['name'], v['act'], v['area_level'], kind, sorted(set(v['connections'])), 1 if v['has_waypoint'] else 0])
save('areas', areas)

# ---- gems -------------------------------------------------------------------------------------------------------
# The last entry of a support is its category ("Rapid Attacks"): one skill can't hold two of the same. Left out where it is the name without its number.
# How much level, Strength, Dexterity and Intelligence a gem level needs is the same rule for all gems, it stands in Game.cs. Here it is only checked.
S = load(R + 'skill_gems.json'); gems = []; LUA = open(P + 'Data/Gems.lua', encoding='utf-8').read(); family = {}; effect = {}
for m in re.finditer(r'\n\t\["Metadata/Items/Gems?/[^"]+"\] = \{\n(.*?)\n\t\},', LUA, re.S):
    f = dict(re.findall(r'\t\t(\w+) = "?([^",\n]*)"?,', m[1])); family[f['gameId']] = f.get('gemFamily', ''); effect[f['gameId']] = f.get('grantedEffectId', '')
NEEDS = [0, 3, 6, 10, 14, 18, 22, 26, 31, 36, 41, 46, 52, 58, 64, 66, 72, 78, 84, 90]; table = {}
for f in glob.glob(P + 'Data/Skills/*.lua'):
    for m in re.finditer(r'\nskills\["([^"]+)"\] = \{\n(.*?)\n\}', open(f, encoding='utf-8').read(), re.S): table[m[1]] = [int(x) for _, x in sorted((int(a), int(b)) for a, b in re.findall(r'\n\t\t\[(\d+)\] = \{[^\n]*?levelRequirement = (\d+)', m[2]))][:20]
for k, v in S.items():
    b = v['base_item']
    if b.get('release_state') not in ('released', None) or not b['display_name'] or 'DNT' in b['display_name']: continue
    w = v.get('requirement_weights') or {}; name = b['display_name']; fam = family.get(b['id'], '') if v['gem_type'] == 'support' else ''
    g = [name, b['id'], v['gem_type'], v.get('color'), [w.get('strength', 0), w.get('dexterity', 0), w.get('intelligence', 0)], v.get('crafting_level'), 1 if v.get('is_lineage') else 0, v.get('tags') or []]
    if fam and fam != re.sub(r' (I{1,3}|IV|V)$', '', name): g.append(fam)
    if v['gem_type'] != 'support' and v.get('crafting_level') and table.get(effect.get(b['id'], ''), NEEDS) != NEEDS: print('  other levels than in Game.cs:', name, table[effect[b['id']]])
    gems.append(g)
save('gems', gems)

# ---- things to wear, by base name -------------------------------------------------------------------------------
B = load(R + 'base_items.json'); bases = {}; 
WEAR = re.compile(r'Weapons/|Armours/|Rings/|Amulets/|Belts/|Quivers/|Flasks/|Jewels/|Charms|Shield|Focus|Focii')
for k, v in B.items():
    if not v.get('name') or v.get('release_state') not in ('released', 'unique_only') or not WEAR.search(k): continue
    q = v.get('requirements') or {}; p = v['properties']
    d = [v['item_class'], v['drop_level'], q.get('strength', 0) or 0, q.get('dexterity', 0) or 0, q.get('intelligence', 0) or 0, q.get('level', 0) or 0, p['physical_damage_min'] or 0, p['physical_damage_max'] or 0, p['critical_strike_chance'] or 0, p['attack_time'] or 0, p['life_per_use'] or p['mana_per_use'] or 0]
    if v['name'] not in bases: bases[v['name']] = d
U = load(R + 'uniques.json'); uniques = sorted({v['name'] for v in U.values() if v.get('name')}); 
A = load(R + 'augments.json'); runes = []
for k, v in A.items():
    b = B.get(k, {}); runes.append([b.get('name', k.split('/')[-1]), k, {c: [clean(s) for s in (x.get('stat_text') or [])] for c, x in v['categories'].items()}])
save('items', {'bases': bases, 'uniques': uniques, 'runes': runes})

# ---- gloves of a Monk with "Way of the Stonefist" ----------------------------------------------------------------
# While he wears them every line is another one. Pairs: [lines on the market, lines while worn]. Armour, evasion and energy shield are left out: Fists of Stone have their own
L = open(P + 'Data/ModItem.lua', encoding='utf-8').read(); mods = {m[1]: re.findall(r'"([^"]*)"', m[2]) for m in re.finditer(r'\["(\w+)"\] = \{ type = "\w+", affix = "[^"]*", ((?:"[^"]*", )+)statOrder', L)}
save('gloves', [[mods[k[9:]], v] for k, v in mods.items() if k.startswith('HandWraps') and k[9:] in mods and not k.startswith('HandWrapsLocal')])
