"""Creates and updates the GitHub repositories of the HoverHere helicopter sources (HELICOPTER_PACK_SPEC.md chapter 10).

Every folder HoverHere-data/HoverHere-Heli-<id> (and HoverHere-Heli-Common) becomes the git repository
github.com/<owner>/HoverHere-Heli-<id> with the branch master. Per repository the script

1. renames the folder to HoverHere-Heli-<id>, where <id> comes from 005_Parameter/<id>_information_file.xml
   (e.g. HoverHere-Heli-Belll222 -> HoverHere-Heli-Bell222),
2. packs every .psd into <name>.psd.7z (7-Zip, ultra; split into 90 MB volumes <name>.psd.7z.001, ... if the archive
   is still too big for GitHub), only when the .psd is newer than its archive, ignores *.psd in .gitignore and
   writes unzip_psds.bat, which unpacks the archives after a clone and keeps existing .psd files (7z -aos),
3. fixes the README title left over from the template and adds the preview image 005_Parameter/<id>_preview_image.jpg,
4. initialises git (branch master, author and committer zulugithub <zgrad@web.de> in the repository config),
   checks that no file to commit is bigger than 95 MB and commits all changes,
5. creates the GitHub repository if it does not exist yet (private unless listed with --public; the visibility of an
   existing repository is never changed) and pushes master (never forced).

Without --execute nothing is changed (dry run). The token comes from GITHUB_TOKEN or GH_TOKEN or `gh auth token`
(classic token with the scope "repo", or a fine-grained token with Administration and Contents read/write); it is
only passed to git through the environment and never written to a file or a remote URL. The script stops if the token
does not belong to --owner.

Usage (Python 3.8+, git, 7-Zip):
    python create_repositories.py                              dry run for all repositories
    python create_repositories.py --execute                    create / update / push all
    python create_repositories.py --execute --only Bell222 Common
    python create_repositories.py --execute --public Logo600SE_V3
    python create_repositories.py --execute --local-only       local steps only (no GitHub, no token)

Default data folder: HoverHere-data next to the HoverHere repository; default exclusions: TEMPLATE, RAH66_Comanche
(ids given with --only are processed even if excluded).
HH_GITHUB_API and HH_GIT_REMOTE_BASE override the API and remote base URL (tests).
"""

import argparse
import base64
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET

OWNER = 'zulugithub'
AUTHOR_NAME = 'zulugithub'
AUTHOR_EMAIL = 'zgrad@web.de'
BRANCH = 'master'
PREFIX = 'HoverHere-Heli-'
COMMON_ID = 'Common'
DEFAULT_EXCLUDE = ['TEMPLATE', 'RAH66_Comanche']
MAX_FILE_BYTES = 95 * 1024 * 1024
WARN_PUSH_BYTES = 1800 * 1024 * 1024  # GitHub rejects pushes over 2 GB
SPLIT_VOLUME = '90m'
SKIP_DIRS = {'.git', '004_Pack'}
API = os.environ.get('HH_GITHUB_API', 'https://api.github.com').rstrip('/')
REMOTE_BASE = os.environ.get('HH_GIT_REMOTE_BASE', 'https://github.com/')

GITIGNORE_BLOCK = ['# Photoshop files: committed as 7-Zip archives <name>.psd.7z, unpack them with unzip_psds.bat',
                   '*.psd', '*.PSD', '*.7z.part*']
README_BEGIN = '<!-- hoverhere-header begin: written by create_repositories.py -->'
README_END = '<!-- hoverhere-header end -->'
README_PSD = ('Photoshop files are stored as 7-Zip archives `*.psd.7z`: run `unzip_psds.bat` after cloning to unpack '
              'them (existing `.psd` files are kept).')

UNZIP_BAT = r'''@echo off
REM Unpacks the Photoshop files of this repository: <name>.psd.7z (or <name>.psd.7z.001, ...) -> <name>.psd.
REM Existing .psd files are kept (7z -aos). Written by HoverHere create_repositories.py.
REM Usage: unzip_psds.bat [/nopause]
setlocal EnableExtensions
set "SEVENZIP="
for %%Z in (7z.exe) do if not "%%~$PATH:Z"=="" set "SEVENZIP=%%~$PATH:Z"
if not defined SEVENZIP if exist "%ProgramFiles%\7-Zip\7z.exe" set "SEVENZIP=%ProgramFiles%\7-Zip\7z.exe"
if not defined SEVENZIP if exist "%ProgramFiles(x86)%\7-Zip\7z.exe" set "SEVENZIP=%ProgramFiles(x86)%\7-Zip\7z.exe"
set /a FAILED=0
if not defined SEVENZIP (
    echo ERROR: 7-Zip not found, install it from https://www.7-zip.org
    set /a FAILED=1
    goto finish
)
for /r "%~dp0" %%F in (*.psd.7z *.psd.7z.001) do (
    echo %%~nxF
    "%SEVENZIP%" x -aos -bso0 -bsp0 -o"%%~dpF." "%%F"
    if errorlevel 1 set /a FAILED+=1
)
echo %FAILED% archives failed
:finish
if /i not "%~1"=="/nopause" pause
if not "%FAILED%"=="0" exit /b 1
exit /b 0
'''


class Failure(Exception):
    pass


def mb(n):
    return '%.1f MB' % (n / 1048576.0)


def git_env(extra=None):
    env = dict(os.environ)
    env.update({'GIT_AUTHOR_NAME': AUTHOR_NAME, 'GIT_AUTHOR_EMAIL': AUTHOR_EMAIL,
                'GIT_COMMITTER_NAME': AUTHOR_NAME, 'GIT_COMMITTER_EMAIL': AUTHOR_EMAIL,
                'GIT_TERMINAL_PROMPT': '0'})
    env.update(extra or {})
    return env


def run(args, cwd, env=None, check=True, capture=True):
    p = subprocess.run(args, cwd=cwd, env=env or git_env(), stdout=subprocess.PIPE if capture else None,
                       stderr=subprocess.PIPE if capture else None)
    out = p.stdout.decode('utf-8', 'replace') if capture else ''
    if check and p.returncode != 0:
        err = p.stderr.decode('utf-8', 'replace').strip() if capture else ''
        raise Failure('%s failed (%d): %s' % (' '.join(args[:3]), p.returncode, err or out.strip()))
    return p.returncode, out


def find_7zip():
    for c in (shutil.which('7z'), os.path.join(os.environ.get('ProgramFiles', ''), '7-Zip', '7z.exe'),
              os.path.join(os.environ.get('ProgramFiles(x86)', ''), '7-Zip', '7z.exe')):
        if c and os.path.isfile(c):
            return c
    return None


def github_token():
    for key in ('GITHUB_TOKEN', 'GH_TOKEN'):
        if os.environ.get(key, '').strip():
            return os.environ[key].strip()
    if shutil.which('gh'):
        p = subprocess.run(['gh', 'auth', 'token'], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
        if p.returncode == 0 and p.stdout.strip():
            return p.stdout.decode().strip()
    return None


class GitHub:
    def __init__(self, token):
        self.token = token

    def request(self, method, path, body=None):
        req = urllib.request.Request(API + path, method=method, data=json.dumps(body).encode() if body else None)
        req.add_header('Authorization', 'Bearer ' + self.token)
        req.add_header('Accept', 'application/vnd.github+json')
        req.add_header('X-GitHub-Api-Version', '2022-11-28')
        if body:
            req.add_header('Content-Type', 'application/json')
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                return r.status, json.loads(r.read() or b'null')
        except urllib.error.HTTPError as e:
            try:
                data = json.loads(e.read() or b'null')
            except ValueError:
                data = None
            return e.code, data
        except OSError as e:  # URLError, timeouts: no connection
            raise Failure('cannot reach %s (%s): check the internet connection or the proxy (HTTPS_PROXY)'
                          % (API, getattr(e, 'reason', e)))

    def login(self):
        status, data = self.request('GET', '/user')
        if status != 200:
            raise Failure('GitHub token rejected (%d): %s' % (status, (data or {}).get('message')))
        return data['login']

    def repository(self, owner, name):
        status, data = self.request('GET', '/repos/%s/%s' % (owner, name))
        if status == 404:
            return None
        if status != 200:
            raise Failure('GitHub: reading %s failed (%d): %s' % (name, status, (data or {}).get('message')))
        return data

    def create(self, name, private, description):
        status, data = self.request('POST', '/user/repos', {
            'name': name, 'private': private, 'description': description,
            'has_wiki': False, 'has_projects': False, 'auto_init': False})
        if status != 201:
            raise Failure('GitHub: creating %s failed (%d): %s' % (name, status, (data or {}).get('message')))
        return data

    def push_env(self):
        basic = base64.b64encode(('x-access-token:' + self.token).encode()).decode()
        return git_env({'GIT_CONFIG_COUNT': '3',
                        'GIT_CONFIG_KEY_0': 'http.https://github.com/.extraheader',
                        'GIT_CONFIG_VALUE_0': 'AUTHORIZATION: basic ' + basic,
                        'GIT_CONFIG_KEY_1': 'credential.helper', 'GIT_CONFIG_VALUE_1': '',
                        'GIT_CONFIG_KEY_2': 'http.postBuffer', 'GIT_CONFIG_VALUE_2': '524288000'})


class GitView:
    """git commands for a work tree; without .git (dry run, before init) they use a temporary empty repository."""

    def __init__(self, folder):
        self.folder = folder
        self.temp = None

    def args(self):
        if os.path.isdir(os.path.join(self.folder, '.git')):
            return ['git']
        if not self.temp:
            self.temp = tempfile.mkdtemp(prefix='hh_git_')
            run(['git', 'init', '-q', '--bare', self.temp], cwd=self.folder)
        return ['git', '--git-dir=' + self.temp, '--work-tree=' + self.folder]

    def candidates(self):
        """Files that git would commit (tracked or untracked, not ignored), relative paths."""
        _, out = run(self.args() + ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], cwd=self.folder)
        return sorted({p for p in out.split('\0') if p})

    def ignored(self, rel_paths):
        if not rel_paths:
            return set()
        p = subprocess.run(self.args() + ['check-ignore', '--no-index', '--stdin', '-z'], cwd=self.folder,
                           input='\0'.join(rel_paths).encode('utf-8'), stdout=subprocess.PIPE,
                           stderr=subprocess.PIPE, env=git_env())
        if p.returncode not in (0, 1):
            raise Failure('git check-ignore failed: ' + p.stderr.decode('utf-8', 'replace'))
        return {x for x in p.stdout.decode('utf-8').split('\0') if x}

    def close(self):
        if self.temp:
            shutil.rmtree(self.temp, ignore_errors=True)
            self.temp = None


class Repo:
    def __init__(self, data_dir, folder_name):
        self.folder = os.path.join(data_dir, folder_name)
        suffix = folder_name[len(PREFIX):]
        self.common = suffix == COMMON_ID
        self.suffix = suffix
        self.id = suffix
        self.name = 'Common parts' if self.common else suffix
        if not self.common:
            infos = glob.glob(os.path.join(glob.escape(self.folder), '005_Parameter', '*_information_file.xml'))
            if len(infos) == 1:
                self.id = os.path.basename(infos[0])[:-len('_information_file.xml')]
                try:
                    e = ET.parse(infos[0]).getroot().find('name')
                    if e is not None and e.text and e.text.strip():
                        self.name = ' '.join(e.text.split())
                except ET.ParseError:
                    pass
        self.repo_name = PREFIX + self.id
        self.target = os.path.join(data_dir, self.repo_name)
        self.preview = None
        if not self.common:
            rel = '005_Parameter/%s_preview_image.jpg' % self.id
            if os.path.isfile(os.path.join(self.folder, rel)):
                self.preview = rel

    def description(self):
        if self.common:
            return 'Parts shared by the HoverHere helicopter sources'
        return 'Source files of the %s helicopter for the HoverHere RC helicopter simulator' % self.name


class Runner:
    def __init__(self, options):
        self.o = options
        self.dry = not options.execute
        self.sevenzip = find_7zip()
        self.github = None
        self.results = []

    def step(self, text):
        print('    %s%s' % ('would ' if self.dry else '', text))

    # ---------------------------------------------------------------- psd archives
    def psd_archives(self, psd):
        single = psd + '.7z'
        volumes = sorted(glob.glob(glob.escape(psd) + '.7z.[0-9][0-9][0-9]'))
        return ([single] if os.path.isfile(single) else []) + volumes

    def psd_files(self, repo, view):
        found = []
        for dirpath, dirnames, files in os.walk(repo.folder):
            dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
            found += [os.path.join(dirpath, f) for f in files if f.lower().endswith('.psd')]
        # a probe file per folder: with CRLF .gitignore files git matches every "dir/" path against blank lines
        probe = 'hh_psd_probe_file'
        rel_dirs = {p: os.path.relpath(os.path.dirname(p), repo.folder).replace('\\', '/') for p in found}
        probes = {d: probe if d == '.' else d + '/' + probe for d in set(rel_dirs.values())}
        ignored = view.ignored(sorted(probes.values()))
        return sorted(p for p in found if probes[rel_dirs[p]] not in ignored)

    def compress(self, psd):
        folder, name = os.path.split(psd)
        part = name + '.7z.part'
        for old in glob.glob(os.path.join(glob.escape(folder), glob.escape(part) + '*')):
            os.remove(old)
        base = [self.sevenzip, 'a', '-t7z', '-mx=9', '-mmt=on', '-bso0', '-bsp0']
        run(base + [part, name], cwd=folder, env=dict(os.environ))
        if os.path.getsize(os.path.join(folder, part)) > MAX_FILE_BYTES:
            os.remove(os.path.join(folder, part))
            run(base + ['-v' + SPLIT_VOLUME, part, name], cwd=folder, env=dict(os.environ))
        for old in self.psd_archives(psd):
            os.remove(old)
        final = []
        for p in sorted(glob.glob(os.path.join(glob.escape(folder), glob.escape(part) + '*'))):
            final.append(os.path.join(folder, name + '.7z' + os.path.basename(p)[len(part):]))
            os.rename(p, final[-1])
        return sum(os.path.getsize(p) for p in final), len(final)

    def update_psds(self, repo, view):
        psds = self.psd_files(repo, view)
        todo = []
        for psd in psds:
            archives = self.psd_archives(psd)
            single_and_volumes = os.path.isfile(psd + '.7z') and len(archives) > 1
            if not archives or single_and_volumes or min(os.path.getmtime(a) for a in archives) < os.path.getmtime(psd):
                todo.append(psd)
        if todo and not self.sevenzip:
            raise Failure('7-Zip not found (needed for %d .psd files)' % len(todo))
        for psd in todo:
            rel = os.path.relpath(psd, repo.folder)
            if self.dry:
                self.step('pack %s (%s)' % (rel, mb(os.path.getsize(psd))))
                continue
            print('    packing %s (%s) ...' % (rel, mb(os.path.getsize(psd))), end='', flush=True)
            size, volumes = self.compress(psd)
            print(' %s%s' % (mb(size), ' in %d volumes' % volumes if volumes > 1 else ''))
        if psds and not todo:
            print('    %d .psd archives up to date' % len(psds))
        others = [os.path.relpath(os.path.join(d, f), repo.folder) for d, dn, fs in os.walk(repo.folder)
                  if not (set(os.path.relpath(d, repo.folder).split(os.sep)) & SKIP_DIRS)
                  for f in fs if '.7z' in f.lower() and '.psd.7z' not in f.lower()]
        for o in others:
            print('    NOTE: %s is no .psd archive of this script and is committed as it is' % o)
        return psds

    # ---------------------------------------------------------------- text files
    def write_text(self, repo, rel, text, crlf=False):
        path = os.path.join(repo.folder, rel)
        data = text.replace('\r\n', '\n')
        if crlf:
            data = data.replace('\n', '\r\n')
        old = None
        if os.path.isfile(path):
            with open(path, 'r', encoding='utf-8', newline='') as f:
                old = f.read()
        if old == data:
            return
        self.step(('update ' if old is not None else 'write ') + rel)
        if not self.dry:
            with open(path, 'w', encoding='utf-8', newline='') as f:
                f.write(data)

    def read_text(self, repo, rel):
        path = os.path.join(repo.folder, rel)
        if not os.path.isfile(path):
            return ''
        with open(path, 'r', encoding='utf-8', newline='') as f:
            return f.read()

    def update_gitignore(self, repo):
        text = self.read_text(repo, '.gitignore')
        crlf = '\r\n' in text
        lines = text.replace('\r\n', '\n').split('\n')
        missing = [p for p in GITIGNORE_BLOCK[1:] if p not in (l.strip() for l in lines)]
        if not missing:
            return
        body = text.replace('\r\n', '\n').rstrip('\n')
        body += ('\n\n' if body else '') + '\n'.join([GITIGNORE_BLOCK[0]] + missing) + '\n'
        self.write_text(repo, '.gitignore', body, crlf)

    def readme_header(self, repo):
        lines = [README_BEGIN, '# ' + repo.repo_name, '',
                 'Source files of the %s helicopter for [HoverHere](https://github.com/zulugithub/HoverHere),' % repo.name,
                 'an RC helicopter simulator.']
        if repo.preview:
            lines += ['', '![%s](%s)' % (repo.name, repo.preview)]
        return lines + [README_END]

    def update_readme(self, repo, has_psds):
        text = self.read_text(repo, 'README.md')
        crlf = '\r\n' in text
        lines = text.replace('\r\n', '\n').split('\n') if text else []
        if README_BEGIN in lines and README_END in lines:
            b, e = lines.index(README_BEGIN), lines.index(README_END)
            lines = lines[:b] + self.readme_header(repo) + lines[e + 1:]
        elif not repo.common:
            end = next((i for i, l in enumerate(lines) if i > 0 and (l.startswith('|') or l.startswith('## '))),
                       len(lines))
            if not lines or lines[0].strip() != '# ' + repo.repo_name:
                lines = self.readme_header(repo) + [''] + lines[end:]
            elif repo.preview and repo.preview not in text:
                while end > 0 and not lines[end - 1].strip():
                    end -= 1
                lines = lines[:end] + ['', '![%s](%s)' % (repo.name, repo.preview), ''] + lines[end:]
                while len(lines) > end + 3 and not lines[end + 3].strip():
                    del lines[end + 3]
        if has_psds and 'unzip_psds.bat' not in '\n'.join(lines):
            at = next((i for i, l in enumerate(lines) if l.startswith('## License')), len(lines))
            lines = lines[:at] + [README_PSD, ''] + lines[at:]
        new = '\n'.join(lines)
        if not new.endswith('\n'):
            new += '\n'
        self.write_text(repo, 'README.md', new, crlf)

    # ---------------------------------------------------------------- git
    def check_sizes(self, repo, view, psds):
        psd_rel = {os.path.relpath(p, repo.folder).replace('\\', '/') for p in psds}
        files = [f for f in view.candidates() if f not in psd_rel]
        sizes = {f: os.path.getsize(os.path.join(repo.folder, f)) for f in files
                 if os.path.isfile(os.path.join(repo.folder, f))}
        too_big = [(f, s) for f, s in sizes.items() if s > MAX_FILE_BYTES]
        total = sum(sizes.values())
        print('    %d files, %s to commit%s' % (len(sizes), mb(total),
                                                  ' (without the .psd archives still to pack)' if self.dry else ''))
        if total > WARN_PUSH_BYTES:
            print('    WARNING: more than %s - GitHub rejects pushes over 2 GB' % mb(WARN_PUSH_BYTES))
        if too_big:
            raise Failure('files bigger than %s (GitHub limit 100 MB): %s' % (
                mb(MAX_FILE_BYTES), ', '.join('%s (%s)' % (f, mb(s)) for f, s in too_big)))

    def commit(self, repo):
        folder = repo.folder
        if not os.path.isdir(os.path.join(folder, '.git')):
            self.step('git init (branch %s)' % BRANCH)
            if self.dry:
                return
            run(['git', 'init', '-q', '-b', BRANCH], cwd=folder)
        for key, value in (('user.name', AUTHOR_NAME), ('user.email', AUTHOR_EMAIL)):
            code, out = run(['git', 'config', '--local', key], cwd=folder, check=False)
            if code != 0 or out.strip() != value:
                self.step('set %s %s' % (key, value))
                if not self.dry:
                    run(['git', 'config', '--local', key, value], cwd=folder)
        if self.dry:
            _, out = run(['git', 'status', '--porcelain'], cwd=folder)
            if out.strip():
                self.step('commit %d changed paths' % len(out.strip().splitlines()))
            return
        run(['git', 'add', '-A'], cwd=folder)
        if run(['git', 'diff', '--cached', '--quiet'], cwd=folder, check=False)[0] == 0:
            print('    nothing to commit')
            return
        has_head = run(['git', 'rev-parse', '-q', '--verify', 'HEAD'], cwd=folder, check=False)[0] == 0
        message = ('Update %s sources' if has_head else 'Add %s sources') % repo.name
        run(['git', 'commit', '-q', '-m', message], cwd=folder)
        _, out = run(['git', 'log', '-1', '--format=%h %an <%ae> / %cn <%ce>'], cwd=folder)
        print('    committed ' + out.strip())

    def publish(self, repo):
        owner = self.o.owner
        remote = REMOTE_BASE + owner + '/' + repo.repo_name + '.git'
        public = {p.lower() for p in self.o.public}
        private = not ({'all', repo.id.lower(), repo.suffix.lower()} & public)
        existing = self.github.repository(owner, repo.repo_name) if self.github else None
        if existing is None:
            self.step('create GitHub repository %s/%s (%s)' % (owner, repo.repo_name,
                                                              'private' if private else 'public'))
            if not self.dry:
                self.github.create(repo.repo_name, private, repo.description())
        else:
            visibility = 'private' if existing.get('private') else 'public'
            note = '' if existing.get('private') == private else ' (unchanged, change it on GitHub)'
            print('    GitHub repository exists (%s)%s' % (visibility, note))
        has_git = os.path.isdir(os.path.join(repo.folder, '.git'))
        code, out = run(['git', 'remote', 'get-url', 'origin'], cwd=repo.folder, check=False) if has_git else (1, '')
        if code != 0:
            self.step('add remote origin ' + remote)
            if not self.dry:
                run(['git', 'remote', 'add', 'origin', remote], cwd=repo.folder)
        elif out.strip() != remote:
            self.step('set remote origin %s (was %s)' % (remote, out.strip()))
            if not self.dry:
                run(['git', 'remote', 'set-url', 'origin', remote], cwd=repo.folder)
        self.step('push %s' % BRANCH)
        if self.dry:
            return
        code, _ = run(['git', 'push', '-u', 'origin', BRANCH], cwd=repo.folder, env=self.github.push_env(),
                      check=False, capture=False)
        if code != 0:
            raise Failure('push failed (no force push - check the remote history)')

    # ---------------------------------------------------------------- main
    def process(self, repo):
        print('\n%s  (id %s, "%s")' % (os.path.basename(repo.folder), repo.id, repo.name))
        if os.path.normcase(repo.folder) != os.path.normcase(repo.target):
            if os.path.exists(repo.target):
                raise Failure('cannot rename to %s: the folder exists' % repo.repo_name)
            self.step('rename folder to ' + repo.repo_name)
            if not self.dry:
                try:
                    os.rename(repo.folder, repo.target)
                except OSError as e:
                    raise Failure('rename failed (file open in Blender?): %s' % e)
                repo.folder = repo.target
        view = GitView(repo.folder)
        try:
            psds = self.update_psds(repo, view)
            if psds:
                self.update_gitignore(repo)
                self.write_text(repo, 'unzip_psds.bat', UNZIP_BAT, crlf=True)
            self.update_readme(repo, bool(psds))
            self.check_sizes(repo, view, psds)
        finally:
            view.close()
        self.commit(repo)
        if not self.o.local_only:
            self.publish(repo)

    def main(self):
        data = os.path.abspath(self.o.data)
        if not os.path.isdir(data):
            raise Failure('data folder not found: ' + data)
        if not shutil.which('git'):
            raise Failure('git not found')
        exclude = {e.lower() for e in self.o.exclude}
        only = {e.lower() for e in self.o.only}
        repos = []
        for name in sorted(os.listdir(data)):
            if not name.startswith(PREFIX) or not os.path.isdir(os.path.join(data, name)):
                continue
            repo = Repo(data, name)
            keys = {repo.id.lower(), repo.suffix.lower()}
            if (only and not keys & only) or (not only and keys & exclude):
                continue
            repos.append(repo)
        print('%s: %d repositories in %s, owner %s%s' % ('EXECUTE' if not self.dry else 'DRY RUN', len(repos), data,
                                                         self.o.owner, ', local only' if self.o.local_only else ''))
        if not self.o.local_only:
            token = github_token()
            if token:
                self.github = GitHub(token)
                login = self.github.login()
                if login.lower() != self.o.owner.lower():
                    raise Failure('the token belongs to %s, not to %s' % (login, self.o.owner))
                print('GitHub login %s' % login)
            elif not self.dry:
                raise Failure('no GitHub token: set GITHUB_TOKEN (or log in with gh), or use --local-only')
            else:
                print('no GitHub token: the existence of the GitHub repositories is not checked')
        for repo in repos:
            try:
                self.process(repo)
                self.results.append((repo.repo_name, 'ok'))
            except Failure as e:
                print('    ERROR: %s' % e)
                self.results.append((repo.repo_name, 'ERROR: %s' % e))
        print('\nSummary%s:' % (' (dry run, nothing changed; run with --execute)' if self.dry else ''))
        for name, state in self.results:
            print('  %-40s %s' % (name, state))
        return 1 if any(s != 'ok' for _, s in self.results) else 0


def parse(argv):
    here = os.path.dirname(os.path.abspath(__file__))
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--data', default=os.path.join(here, '..', '..', '..', 'HoverHere-data'),
                   help='folder with the HoverHere-Heli-* folders (default: HoverHere-data next to the repository)')
    p.add_argument('--owner', default=OWNER, help='GitHub account (default %(default)s)')
    p.add_argument('--only', nargs='+', default=[], metavar='ID',
                   help='process only these ids (e.g. Bell222 Common); they are processed even if excluded')
    p.add_argument('--exclude', nargs='+', default=DEFAULT_EXCLUDE, metavar='ID',
                   help='ids to skip when --only is not given (default: %s)' % ' '.join(DEFAULT_EXCLUDE))
    p.add_argument('--public', nargs='+', default=[], metavar='ID',
                   help='create these repositories public ("all" for every one); default private')
    p.add_argument('--local-only', action='store_true', help='no GitHub access: rename, pack, commit only')
    p.add_argument('--execute', action='store_true', help='make the changes (default: dry run)')
    return p.parse_args(argv)


if __name__ == '__main__':
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(errors='replace')
    try:
        sys.exit(Runner(parse(sys.argv[1:])).main())
    except Failure as e:
        print('ERROR: %s' % e)
        sys.exit(1)
