#!/usr/bin/env python3
"""What reaches the players without a new version: the builds in builds/*.json and the emergency switch in live/switch.json (src/Live.cs reads it).
  python tools/live.py test      builds the program with these builds and lets it play each of them through. Nothing goes out when that fails
  python tools/live.py switch    turns one part off or on (PART, STATE, WHY, UP_TO) and writes that into live/switch.json
  python tools/live.py check     starts the program as a player does and looks whether it can read the page
  python tools/live.py publish   puts everything into the branch "live". Only the newest state stays there. With KEEP_BUILDS=yes the builds stay as they are out there
The list is live.json. Each file carries the start of its SHA-256 in its name, so an old copy somewhere on the way can never be taken for the new one."""
import gzip, hashlib, json, os, re, subprocess, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import release
from release import git, run, stop, summary
PARTS = ['look', 'bag', 'skills', 'sheet', 'tree', 'items', 'file', 'fetch', 'options', 'art', 'prices', 'builds', 'report']; SWITCH = 'live/switch.json'; BOT = ['-c', 'user.name=github-actions[bot]', '-c', 'user.email=41898282+github-actions[bot]@users.noreply.github.com']

def said(why): return stop(why, head='Nothing went out.')
def switch():
    try: s = json.load(open(SWITCH, encoding='utf-8-sig'))
    except json.JSONDecodeError as e: said('%s, line %d makes no sense: %s' % (SWITCH, e.lineno, e.msg))
    v = r'(\d{1,5}(\.\d{1,5}){1,3})?'
    if not re.fullmatch(v, s.get('builds_from', '')): said('%s: "builds_from" has to be a version like 1.1.13' % SWITCH)
    for o in s.get('off', []):
        if o.get('part') not in PARTS: said('%s: there is no part "%s". There are: %s' % (SWITCH, o.get('part'), ', '.join(PARTS)))
        if not all(re.fullmatch(v, o.get(k, '')) for k in ('from', 'to')): said('%s: "from" and "to" have to be versions like 1.1.13' % SWITCH)
    return s
def newest(): return max((t[1:] for t in git('tag', '--list', 'v*').split()), key=lambda t: [int(x) for x in re.findall(r'\d+', t)], default='')

def flip():
    part, off, why, to = os.environ['PART'], os.environ['STATE'] == 'off', re.sub(r'\s+', ' ', os.environ.get('WHY', '')).strip()[:120], os.environ.get('UP_TO', '').strip().lstrip('vV') or newest(); s = switch()
    s['off'] = [o for o in s.get('off', []) if o['part'] != part] + ([{'part': part, 'to': to, 'why': why}] if off else []); open(SWITCH, 'w', encoding='utf-8', newline='\n').write(json.dumps(s, indent=2, ensure_ascii=False) + '\n'); switch()
    if run('git', 'diff', '--quiet', '--', SWITCH).returncode:
        key(); git(*BOT, 'commit', '-m', 'Switch: %s %s' % (part, 'off' if off else 'on'), '--', SWITCH); git('push', 'origin', 'HEAD:refs/heads/' + os.environ.get('GITHUB_REF_NAME', 'main'))
def key():
    if os.environ.get('GH_TOKEN'):
        g = run('gh', 'auth', 'setup-git')
        if g.returncode: said('gh auth setup-git: ' + g.stderr.strip())

def test():
    switch(); os.makedirs('out', exist_ok=True); release.make('1.0.0', os.environ.get('GITHUB_REPOSITORY', '')); wrong = [l.strip() for l in run(sys.executable, '-I', 'tools/check-build.py').stdout.split('\n') if 'WRONG' in l]
    if wrong: said('A build has a mistake. ' + ' | '.join(wrong[:5]))
def blob(raw): return subprocess.run(['git', 'hash-object', '-w', '--stdin'], input=raw, capture_output=True, check=True).stdout.decode().strip()
def publish():
    s = switch(); builds, files = [], {}
    if os.environ.get('KEEP_BUILDS') == 'yes' and run('git', 'fetch', 'origin', 'live').returncode == 0:
        builds = json.loads(git('show', 'FETCH_HEAD:live.json'))['builds']
        for l in git('ls-tree', 'FETCH_HEAD').splitlines():
            h, name = l.split('\t'); files[name] = h.split()[2]
        files.pop('live.json')
    else:
        for f in sorted(os.listdir('builds')):
            if not f.endswith('.json'): continue
            raw = gzip.compress(open('builds/' + f, encoding='utf-8-sig', newline='').read().encode(), 9, mtime=0); sha = hashlib.sha256(raw).hexdigest(); id = f[:-5]; name = '%s-%s.gz' % (id, sha[:12]); files[name] = blob(raw)
            builds.append({'id': id, 'file': name, 'sha256': sha, 'size': len(raw), 'from': s['builds_from'], 'note': git('log', '-1', '--format=%B', '--', 'builds/' + f).strip().split('\n')[0][:120]})
    at = time.strftime('%Y-%m-%d %H:%M:%S', time.gmtime()); files['live.json'] = blob((json.dumps({'format': 1, 'at': at, 'builds': builds, 'off': s.get('off', [])}, indent=1, ensure_ascii=False) + '\n').encode())
    tree = subprocess.run(['git', 'mktree'], input=''.join('100644 blob %s\t%s\n' % (h, n) for n, h in sorted(files.items())).encode(), capture_output=True, check=True).stdout.decode().strip(); c = git(*BOT, 'commit-tree', tree, '-m', 'What the program reads, ' + at).strip()
    key(); git('push', '--force', 'origin', c + ':refs/heads/live'); summary('Out: %d builds, switched off: %s. The programs ask every 15 minutes.' % (len(builds), ', '.join(o['part'] for o in s.get('off', [])) or 'nothing'))

def check():
    if not os.path.exists(release.EXE): return
    d = os.path.abspath('out/live'); os.makedirs(d, exist_ok=True); open(d + '/none.txt', 'w').close(); open(d + '/settings.txt', 'w').write('Build=monk\nTalk=later\n'); p = release.start(os.path.abspath(release.EXE), d); end = time.time() + 90
    while time.time() < end and p.poll() is None and 'live | ' not in release.diary(d): time.sleep(1)
    time.sleep(5); t = release.diary(d); p.kill(); p.wait(); print('--- its diary\n' + t)
    if 'live | the page answers' not in t or os.path.exists(d + '/live') is False: stop('The program could not read what was just put out. Its diary in the log of this step says why.', head='The part for build fixes does not work.')
    summary('Tried out: the program reads the page.')

if __name__ == '__main__': {'test': test, 'switch': flip, 'publish': publish, 'check': check}[sys.argv[1]]()
