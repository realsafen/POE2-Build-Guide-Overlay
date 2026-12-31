#!/usr/bin/env python3
"""Makes a new version of the program. GitHub runs this after every change (.github/workflows/build.yml), in three steps:
  python tools/release.py           next version number, Build Guide.exe, self test, zip and version.txt, all into the folder "out"
  python tools/release.py publish   makes the release on GitHub. Only this step gets the key (GH_TOKEN)
  python tools/release.py check     the version before this one updates itself to the new one, on GitHub's Windows, the way it goes on a player's PC
With BACK_TO=1.1.4 it first puts all files back to how they were in that version: that undoes a bad update.
version.txt is what every running program reads: version, SHA-256 and size of the exe, and up to 3 lines "new="."""
import gzip, hashlib, json, os, re, shutil, subprocess, sys, time, urllib.error, urllib.request, zipfile
FIRST = '1.1'          # the first two numbers of the version. The third goes up by itself
EXE = 'Build Guide.exe'; WINDOWS = os.name == 'nt'; os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); sys.stdout.reconfigure(encoding='utf-8')
KEEP = [':(exclude).github', ':(exclude)tools/release.py']          # an undo leaves the building itself alone: GitHub's key may not change workflow files

def stop(why, where='', head='No new version.'): print('::error%s::%s' % (where, why)); summary('**%s** %s' % (head, why)); sys.exit(1)
def summary(text):
    print(text); f = os.environ.get('GITHUB_STEP_SUMMARY')
    if f: open(f, 'a', encoding='utf-8').write(text + '\n\n')
def run(*cmd, **more): return subprocess.run(cmd, capture_output=True, encoding='utf-8', errors='replace', **more)
def git(*cmd):
    r = run('git', *cmd)
    if r.returncode: stop('git %s: %s' % (cmd[0], r.stderr.strip()))
    return r.stdout

def number(tags, runs):
    """Higher than every version before, also when a release was deleted or this file has moved to a new workflow."""
    have = [tuple(int(x) for x in m.groups()) for m in (re.fullmatch(r'v(\d+)\.(\d+)\.(\d+)', t) for t in tags) if m]; line = max([tuple(int(x) for x in FIRST.split('.'))] + [h[:2] for h in have])
    return '%d.%d.%d' % (*line, max([runs] + [h[2] + 1 for h in have if h[:2] == line]))
def news(messages):
    """Up to 3 short lines out of the commit messages, the newest first: of one change all lines, of several the first line of each."""
    clean = [[l for l in (re.sub(r'^[-*#\s]+', '', x).strip() for x in m.split('\n')) if l and not re.match(r'(Add files via upload|Initial commit|Merge |(Create|Update|Delete|Rename) \S*(build\.yml|\.md|\.gitignore|release\.py)|(Co-authored|Signed-off)-by:)', l)] for m in messages]
    clean = [c for c in clean if c]; lines = clean[0] if len(clean) == 1 else list(dict.fromkeys(c[0] for c in clean)); return [l if len(l) <= 90 else l[:89].rsplit(' ', 1)[0].rstrip(' ,.;') + '…' for l in lines[:3]]

def builds():
    """builds/*.json go into the exe packed, as data/build-*.gz."""
    for f in sorted(os.listdir('builds')):
        if not f.endswith('.json'): continue
        text = open('builds/' + f, encoding='utf-8-sig').read()
        try: b = json.loads(text)
        except json.JSONDecodeError as e: stop('builds/%s, line %d: here the file stops making sense (%s). Often a comma or a quotation mark is missing, one line above.' % (f, e.lineno, e.msg), ' file=builds/%s,line=%d,col=%d' % (f, e.lineno, e.colno))
        if b.get('format') != 1 or b.get('id') != f[:-5]: stop('builds/%s: "format" has to stay 1 and "id" has to stay "%s".' % (f, f[:-5]))
        with open('data/build-%s.gz' % f[:-5], 'wb') as out, gzip.GzipFile('', 'wb', 9, out, 0) as z: z.write(text.encode())

def make(version, source):
    """The program, built with the same build.bat as on a PC, and its own self test."""
    if not re.fullmatch(r'[\w.-]+/[\w.-]+', source): source = ''
    text = open('src/Version.cs', encoding='utf-8-sig').read(); text, n = re.subn(r'Version = "[^"]*", Source = "[^"]*"', 'Version = "%s", Source = "%s"' % (version, source), text)
    if n != 1: stop('src/Version.cs has changed its form, so the version can\'t be written into it.')
    text = re.sub(r'Built = "[^"]*"', 'Built = "%s"' % time.strftime('%Y-%m-%d %H:%M:%S', time.gmtime()), text)          # missing in versions up to 1.1.12, which an undo may bring back
    open('src/Version.cs', 'w', encoding='utf-8', newline='').write(text); builds()
    if os.path.exists(EXE): os.remove(EXE)
    r = run('cmd', '/c', '.\\build.bat', stdin=subprocess.DEVNULL) if WINDOWS else run('./make.sh', EXE); print(r.stdout, r.stderr)
    for m in re.finditer(r'(?m)^(\S.*?)\((\d+),(\d+)\): error (\w+): (.*?)\s*$', r.stdout + r.stderr): print('::error file=%s,line=%s,col=%s::%s %s' % (m[1].replace('\\', '/'), m[2], m[3], m[4], m[5]))
    if not os.path.exists(EXE): stop('The program could not be built. The lines above say where it went wrong.')
    note = os.path.abspath('out/selftest.txt'); exe = os.path.abspath(EXE)
    try: subprocess.run([exe, '--selftest', note] if WINDOWS else ['mono', exe, '--selftest', note], timeout=120)
    except (OSError, subprocess.TimeoutExpired) as e: stop('The new program does not start: %s' % e)
    said = open(note, encoding='utf-8').read().split('\n') if os.path.exists(note) else []; said = [l.strip() for l in said if l.strip()]; print('\n'.join(said))
    for l in said:
        if l.startswith('HINT '): print('::warning::' + l[5:])
    if not said or said[-1] != 'OK ' + version: stop('The new program fails its own test. ' + '; '.join(l[6:] for l in said if l.startswith('WRONG ')))
    if 'BUILDGUIDE_UPDATE_TEST'.encode('utf-16le') in open(EXE, 'rb').read(): stop('A test file got into the program (test/UpdateHook.cs).')

def start(exe, d, *more): return subprocess.Popen([exe, '--folder', d, '--logfile', os.path.join(d, 'none.txt'), '--pobfolder', d, '--documents', d, *more])
def diary(d): f = os.path.join(d, 'log.txt'); return open(f, encoding='utf-8', errors='replace').read() if os.path.exists(f) else ''
def tryout():
    """Starts the program as a player does, with an empty folder of its own, and looks whether it stays up. A mistake that only shows in the window would hit everybody at once, and take the way to the next update with it."""
    d = os.path.abspath('out/try'); os.makedirs(d); p = start(os.path.abspath(EXE), d)
    end = time.time() + 40; up = 0
    while time.time() < end and p.poll() is None and up < 10: time.sleep(0.5); up += 'loaded: ' in diary(d)
    dead = p.poll() is not None; print('--- its diary\n' + diary(d)); wrong = re.findall(r'(?m)^\S+ ERROR (.*)$', diary(d)); p.kill(); p.wait()
    if dead or wrong and not up: stop('The program stops right after its start. ' + (wrong[-1][:300] if wrong else 'Its diary says nothing about it, exit code %s.' % p.returncode))      # Windows may keep a crashed program open with a message
    for w in wrong[:5]: print('::warning::In the first seconds: ' + w[:300])
    if not up: print('::warning::The program did not get ready within 40 seconds.')
    shutil.rmtree(d, True)

def pack(version, lines, back, before):
    exe = open(EXE, 'rb').read(); sha = hashlib.sha256(exe).hexdigest(); top = 'Build Guide/'; open('out/BuildGuide.exe', 'wb').write(exe)
    with zipfile.ZipFile('out/BuildGuide.zip', 'w', zipfile.ZIP_DEFLATED) as z:          # the same folders as in the zip made by hand
        z.writestr(top + EXE, exe)
        if os.path.exists('README.txt'): t = open('README.txt', encoding='utf-8-sig').read(); z.writestr(top + 'README.txt', re.sub(r'(SHA-256 of [^:\n]*: )\S+', lambda m: m[1] + sha, t).replace('\r\n', '\n').replace('\n', '\r\n'))
        for f in sorted(set(git('ls-files', '-z').split('\0')) | {'data/' + x for x in os.listdir('data') if x.startswith('build-') or x == 'prices.gz'}):
            if f and f != 'data/art.bin' and os.path.isfile(f): z.write(f, top + 'source code/' + f)
    open('out/version.txt', 'w', encoding='utf-8', newline='\n').write('version=%s\nsha256=%s\nsize=%d\n' % (version, sha, len(exe)) + ''.join('new=%s\n' % l for l in lines))
    open('out/notes.md', 'w', encoding='utf-8').write(''.join('- %s\n' % l for l in lines) + '\nThe program finds this version by itself: press Update in the overlay. New here? Load BuildGuide.zip, unpack it and start "Build Guide.exe".\n\nSHA-256 of the exe: `%s`\n' % sha)
    json.dump({'version': version, 'back': back, 'before': before}, open('out/release.json', 'w')); summary('Version %s is built: %d bytes, SHA-256 %s' % (version, len(exe), sha))

def main():
    shutil.rmtree('out', True); os.makedirs('out'); tags = git('tag', '--list', 'v*').split(); version = number(tags, int(os.environ.get('GITHUB_RUN_NUMBER', 0))); back = os.environ.get('BACK_TO', '').strip().lstrip('vV')
    if back:
        if 'v' + back not in tags: stop('There is no version "%s" to go back to. The newest ones are: %s' % (back, ', '.join(t[1:] for t in sorted(tags, key=lambda t: [int(x) for x in re.findall(r'\d+', t)])[-8:][::-1]) or 'none yet'))
        git('restore', '--source=v' + back, '--staged', '--worktree', '--', '.', *KEEP); lines = ['Back to how it was in %s' % back]
    else:
        last = run('git', 'describe', '--tags', '--abbrev=0', '--match', 'v*').stdout.strip(); lines = news(git('log', '-n', '20', '--format=%B%x00', *([last + '..HEAD'] if last else ['-n', '1'])).split('\0'))
    if os.path.exists('tools/prices.py'): print(run(sys.executable, 'tools/prices.py', 'pack').stdout)          # the prices of today go into the program
    make(version, os.environ.get('GITHUB_REPOSITORY', ''))
    if WINDOWS: tryout()
    if os.path.exists('tools/check-build.py'):          # what it finds is worth a look, but no reason to hold the version back
        for l in run(sys.executable, '-I', 'tools/check-build.py').stdout.split('\n'):
            if 'WRONG' in l: print('::warning::' + l.strip())
    pack(version, lines, back, max(tags, key=lambda t: [int(x) for x in re.findall(r'\d+', t)], default='')[1:])

def publish():
    r = json.load(open('out/release.json')); version, back = r['version'], r['back']; branch = os.environ.get('GITHUB_REF_NAME', 'main')
    if back and run('git', 'diff', '--cached', '--quiet').returncode:          # the old files become the newest ones, so the next change starts from a good state
        git('-c', 'user.name=github-actions[bot]', '-c', 'user.email=41898282+github-actions[bot]@users.noreply.github.com', 'commit', '-m', 'Back to ' + back); g = run('gh', 'auth', 'setup-git')
        if g.returncode: stop('gh auth setup-git: ' + g.stderr.strip())
        git('push', 'origin', 'HEAD:refs/heads/' + branch)
    g = run('gh', 'release', 'create', 'v' + version, 'out/BuildGuide.exe', 'out/BuildGuide.zip', 'out/version.txt', '--title', 'Build Guide ' + version, '--notes-file', 'out/notes.md', '--latest', '--target', git('rev-parse', 'HEAD').strip())
    if g.returncode: stop('GitHub did not take the release: ' + g.stderr.strip())
    summary('**Version %s is out.** Everybody who uses the program gets it with the button "Update". %s' % (version, g.stdout.strip()))

def check():
    """Old and new are the real programs, the way between them is the real GitHub. So this shows whether the button works for the players."""
    r = json.load(open('out/release.json')); new, old = r['version'], r['before']; d = os.path.abspath('out/check'); exe = os.path.join(d, EXE); shutil.rmtree(d, True); os.makedirs(d + '/data')
    if not old: return summary('This is the first version, so there is no older one that could update itself.')
    try: urllib.request.urlretrieve('https://github.com/%s/releases/download/v%s/BuildGuide.exe' % (os.environ['GITHUB_REPOSITORY'], old), exe)
    except urllib.error.HTTPError as e: return summary('Version %s is not there any more (%d), so nobody tried to update from it.' % (old, e.code))
    for _ in range(4):          # right after a release GitHub may still name the one before for a moment
        p = start(exe, d + '/data', '--update-now'); end = time.time() + 120; done = lambda: 'start %s' % new in diary(d + '/data') and not os.path.exists(os.path.join(d, 'Build Guide.old.exe'))
        while time.time() < end and not done() and ' | there is %s, ' % old not in diary(d + '/data'): time.sleep(1)
        if ' | there is %s, ' % old not in diary(d + '/data'): break
        p.kill(); p.wait(); time.sleep(20); os.remove(d + '/data/log.txt')
    fine = done(); print('--- the diary of both\n' + diary(d + '/data')); run('taskkill', '/F', '/IM', EXE) if WINDOWS else None
    if not fine: stop('Version %s is out, but version %s could not update itself to it in the test, so players may have to load it from the page by hand. The diary in the log of this step says why.' % (new, old), head='The update button does not work.')
    summary('Tried out: version %s updated itself to %s with the button, and the old file is gone.' % (old, new))

if __name__ == '__main__': {'publish': publish, 'check': check}.get(''.join(sys.argv[1:]), main)()
