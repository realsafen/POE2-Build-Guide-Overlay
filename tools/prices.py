#!/usr/bin/env python3
"""Fetches the prices from poe.ninja and puts them into the branch "prices", where every overlay reads them (src/Prices.cs).
poe.ninja asks for exactly that (https://poe.ninja/docs/api): programs on players' PCs don't call it, one place does it for all of them, says who it is, one request after the other. Its lists change about once an hour, GitHub runs this every two hours.
  python tools/prices.py           fetches and checks, writes out/prices.gz
  python tools/prices.py publish   puts that file into the branch
  python tools/prices.py pack      for a release: the newest file from the branch into data/prices.gz, so there are prices without internet too. Keeps the old one when that fails
Only the league that runs now, softcore. The file: {"format":1, "at": UTC, "league", "rates": {"exalted","chaos"} for one divine, "uniques": {"name|base": [divine, how many are for sale]}, "things": {"name": divine}}, all names in small letters."""
import gzip, json, os, re, subprocess, sys, time, urllib.parse, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import release
from release import git, run, stop, summary
API = 'https://poe.ninja/poe2/api/economy/'; ME = 'BuildGuide-PoE2 (+https://github.com/realsafen/POE2-Build-Guide-Overlay/issues)'
STASH = ['UniqueWeapons', 'UniqueArmours', 'UniqueAccessories', 'UniqueFlasks', 'UniqueCharms', 'UniqueJewels']; TRADE = ['Currency', 'UncutGems', 'Runes', 'LineageSupportGems', 'SoulCores', 'Idols']; FILE = 'out/prices.gz'

def said(why): return stop(why, head='No new prices.')
def ask(path, **q):
    r = urllib.request.Request(API + path + ('?' + urllib.parse.urlencode(q) if q else ''), headers={'User-Agent': ME, 'Accept': 'application/json', 'Accept-Encoding': 'gzip'})
    for again in (True, False):
        try:
            with urllib.request.urlopen(r, timeout=40) as a: raw = a.read(); time.sleep(1); return json.loads(gzip.decompress(raw) if a.headers.get('Content-Encoding') == 'gzip' else raw)
        except (OSError, ValueError) as e:
            if not again: said('poe.ninja: %s, %s' % (path.split('/')[-1] + ' ' + q.get('type', ''), e))
            time.sleep(20)
name = lambda s: re.sub(r'\s+', ' ', s.replace('’', "'")).strip().lower(); short = lambda v: float('%.4g' % v)
def build(leagues, stash, trade):
    """From poe.ninja's answers to our file. Lists of what `ask` gives."""
    core = trade['Currency']['core']; rates = core['rates']
    if core['primary'] != 'divine' or not all(rates.get(k, 0) > 0 for k in ('exalted', 'chaos')): said('The rates have changed their form: %s' % json.dumps(core)[:300])
    uniques, things = {}, {}
    for d in stash.values():
        if d['core']['primary'] != 'divine': said('The uniques are not in divine any more.')
        for l in d['lines']:
            v, n = l.get('primaryValue') or 0, l.get('listingCount') or 0
            if v <= 0 or l.get('corrupted'): continue
            k = name(l['name']) + '|' + name(l['baseType']); old = uniques.get(k); uniques[k] = [short(min(v, old[0]) if old else v), n + (old[1] if old else 0)]
    for d in trade.values():
        called = {i['id']: i['name'] for i in d['items'] + d['core']['items']}
        for l in d['lines']:
            if (l.get('primaryValue') or 0) > 0 and l['id'] in called: things[name(called[l['id']])] = short(l['primaryValue'])
    if len(uniques) < 300 or len(things) < 150: said('Too few prices: %d uniques, %d other things.' % (len(uniques), len(things)))
    return {'format': 1, 'at': time.strftime('%Y-%m-%d %H:%M:%S', time.gmtime()), 'league': leagues[0]['name'], 'rates': {k: short(rates[k]) for k in ('exalted', 'chaos')}, 'uniques': uniques, 'things': things}
def fetch():
    l = ask('leagues'); q = l[0]['id']; p = build(l, {t: ask('stash/current/item/overview', league=q, type=t) for t in STASH}, {t: ask('exchange/current/overview', league=q, type=t) for t in TRADE})
    os.makedirs('out', exist_ok=True); open(FILE, 'wb').write(gzip.compress(json.dumps(p, separators=(',', ':'), sort_keys=True, ensure_ascii=False).encode(), 9, mtime=0)); summary('%s: %d uniques, %d other things, 1 divine = %s exalted = %s chaos, %d bytes' % (p['league'], len(p['uniques']), len(p['things']), p['rates']['exalted'], p['rates']['chaos'], os.path.getsize(FILE)))
def publish():
    import live; tree = subprocess.run(['git', 'mktree'], input=('100644 blob %s\tprices.gz\n' % live.blob(open(FILE, 'rb').read())).encode(), capture_output=True, check=True).stdout.decode().strip()
    c = git(*live.BOT, 'commit-tree', tree, '-m', 'Prices from poe.ninja, ' + time.strftime('%Y-%m-%d %H:%M', time.gmtime())).strip(); live.key(); git('push', '--force', 'origin', c + ':refs/heads/prices')
def pack():
    r = subprocess.run(['git', 'fetch', 'origin', 'prices'], capture_output=True)
    if r.returncode == 0: r = subprocess.run(['git', 'show', 'FETCH_HEAD:prices.gz'], capture_output=True)
    if r.returncode == 0 and json.loads(gzip.decompress(r.stdout)).get('format') == 1: open('data/prices.gz', 'wb').write(r.stdout); print('Prices packed: %d bytes' % len(r.stdout))
    else: print('::warning::The newest prices could not be packed, the old ones stay in.')

if __name__ == '__main__': {'publish': publish, 'pack': pack}.get(''.join(sys.argv[1:]), fetch)()
