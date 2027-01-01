"""Creates the GitHub releases of the HoverHere helicopter packs and the download catalog (HELICOPTER_PACK_SPEC.md chapter 10).

For every folder HoverHere-data/HoverHere-Heli-<id> (repositories of create_repositories.py) the script

1. reads the exported pack 004_Pack/<id>/ (run the Blender exporter or export_all_packs.py first); the version comes from
   its manifest <id>_pack.xml, i.e. from <version> of 005_Parameter/<id>_information_file.xml,
2. zips the pack folder into <out>/<id>.zip (the zip holds the folder <id>/; same files -> same bytes -> same SHA-256)
   and computes size and SHA-256,
3. creates the release v<version> of github.com/<owner>/HoverHere-Heli-<id> (tag on master) if it does not exist and
   uploads <id>.zip and <id>_preview_image.jpg; assets that are already there with the same content are kept, a
   different asset with the same name is only replaced with --replace (better: raise the version),
4. writes the entry of the helicopter into the catalog HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml of the
   game repository (commit and push it afterwards: the game reads it from GitHub).

The game downloads release assets without a token, so only public repositories get a catalog entry; a private
repository gets its release, but no entry (make it public and run the script again, the release is reused).

Without --execute nothing is changed (dry run): the zips are built and the planned steps are printed. --local-only makes
no GitHub requests: for releases created by hand (see the release guide in HELICOPTER_PACK_SPEC.md chapter 10) it
builds the zips and, with --execute, writes the catalog entries with the download addresses of GitHub.

Usage (Python 3.8+):
    python create_releases.py                                 dry run for all helicopters
    python create_releases.py --execute                       releases, uploads and catalog for all
    python create_releases.py --execute --only AH56_Cheyenne Bell222
    python create_releases.py --execute --local-only --only AH56_Cheyenne    catalog entry for a release made by hand

The token comes from GITHUB_TOKEN or GH_TOKEN or `gh auth token` (classic token with the scope "repo", or a
fine-grained token with Contents read/write) and must belong to --owner. Default data folder: HoverHere-data next to
the HoverHere repository; default exclusions: TEMPLATE, RAH66_Comanche (Common has no pack); ids given with --only are
processed even if excluded.
HH_GITHUB_API and HH_GITHUB_UPLOADS override the API and upload base URL (tests).
"""
import argparse
import datetime
import hashlib
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from xml.sax.saxutils import escape

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import create_repositories as cr  # noqa: E402  (token, repository folders, GitHub API)

UPLOADS = os.environ.get('HH_GITHUB_UPLOADS', 'https://uploads.github.com').rstrip('/')
CATALOG_FORMAT = '1'
CATALOG_FIELDS = ['id', 'name', 'author', 'version', 'date', 'info', 'license', 'homepagelink', 'format_version',
                  'parameter_schema_version', 'min_game_version', 'zip_url', 'zip_size', 'zip_sha256', 'preview_url']
ZIP_DATE = (2020, 1, 1, 0, 0, 0)
SKIP_FILES = {'thumbs.db', 'desktop.ini', '.ds_store'}
VERSION_PATTERN = re.compile(r'^[0-9A-Za-z][0-9A-Za-z._-]*$')
Failure = cr.Failure


def sha256_of(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for block in iter(lambda: f.read(1 << 20), b''):
            h.update(block)
    return h.hexdigest()


def xml_text(root, tag):
    e = root.find(tag)
    return ' '.join(e.text.split()) if e is not None and e.text else ''


class Pack:
    """The exported pack 004_Pack/<id>/ of a helicopter repository folder."""

    def __init__(self, repo):
        self.id = repo.id
        self.repo = repo
        self.folder = os.path.join(repo.folder, '004_Pack', repo.id)
        manifest = os.path.join(self.folder, repo.id + '_pack.xml')
        if not os.path.isfile(manifest):
            raise Failure('no pack 004_Pack/%s/%s_pack.xml: export the pack first' % (repo.id, repo.id))
        root = ET.parse(manifest).getroot()
        self.version = xml_text(root, 'version')
        if not VERSION_PATTERN.match(self.version):
            raise Failure('the pack version "%s" cannot be a release tag (letters, digits, . _ -; set <version> in '
                          '005_Parameter/%s_information_file.xml and export again)' % (self.version, repo.id))
        self.tag = 'v' + self.version
        self.name = xml_text(root, 'name') or repo.id
        self.fields = {
            'id': repo.id, 'name': self.name, 'author': xml_text(root, 'author'), 'version': self.version,
            'date': xml_text(root, 'date'), 'info': xml_text(root, 'info'), 'license': xml_text(root, 'license'),
            'homepagelink': xml_text(root, 'homepagelink'),
            'format_version': root.get('format_version', ''),
            'parameter_schema_version': xml_text(root, 'parameter_schema_version') or '0',
        }
        model = xml_text(root, 'model')
        if not model or not os.path.isfile(os.path.join(self.folder, model)):
            raise Failure('the model %s of the pack is missing' % (model or '<model>'))
        preview = os.path.join(self.folder, xml_text(root, 'preview') or repo.id + '_preview_image.jpg')
        self.preview = preview if os.path.isfile(preview) else None
        self.preview_asset = repo.id + '_preview_image' + (os.path.splitext(preview)[1].lower() or '.jpg')
        self.warnings = []
        for f in ('LICENSE.txt', 'CREDITS.md'):
            if not os.path.isfile(os.path.join(self.folder, f)):
                self.warnings.append('the pack has no %s' % f)
        info = os.path.join(repo.folder, '005_Parameter', repo.id + '_information_file.xml')
        if os.path.isfile(info):
            try:
                info_version = xml_text(ET.parse(info).getroot(), 'version')
                if info_version and info_version != self.version:
                    self.warnings.append('005_Parameter says version %s, the exported pack %s: export the pack again?'
                                         % (info_version, self.version))
            except ET.ParseError:
                pass
        self.zip = None
        self.size = 0
        self.sha256 = None

    def files(self):
        found = []
        for dirpath, dirnames, files in os.walk(self.folder):
            dirnames[:] = sorted(d for d in dirnames if not d.startswith('.'))
            for f in files:
                if f.startswith('.') or f.lower() in SKIP_FILES or f.endswith('.meta'):
                    continue
                found.append(os.path.relpath(os.path.join(dirpath, f), self.folder).replace('\\', '/'))
        return sorted(found)

    def build_zip(self, out_dir):
        """<out_dir>/<id>.zip with the folder <id>/; fixed dates and order, so the same files give the same bytes."""
        os.makedirs(out_dir, exist_ok=True)
        path = os.path.join(out_dir, self.id + '.zip')
        temp = path + '.tmp'
        with zipfile.ZipFile(temp, 'w') as z:
            for rel in self.files():
                info = zipfile.ZipInfo(self.id + '/' + rel, ZIP_DATE)
                info.compress_type = zipfile.ZIP_DEFLATED
                info.create_system = 3
                info.external_attr = 0o100644 << 16
                with open(os.path.join(self.folder, rel), 'rb') as f:
                    z.writestr(info, f.read(), compresslevel=9)
        os.replace(temp, path)
        self.zip = path
        self.size = os.path.getsize(path)
        self.sha256 = sha256_of(path)


class ReleaseApi(cr.GitHub):
    """GitHub requests with binary uploads; waits and retries when GitHub's (secondary) rate limit blocks a request."""

    def call(self, method, path, body=None, data=None, content_type=None):
        url = path if path.startswith('http') else cr.API + path
        payload = data if data is not None else (json.dumps(body).encode() if body is not None else None)
        for attempt in range(6):
            req = urllib.request.Request(url, method=method, data=payload)
            req.add_header('Authorization', 'Bearer ' + self.token)
            req.add_header('Accept', 'application/vnd.github+json')
            req.add_header('X-GitHub-Api-Version', '2022-11-28')
            if payload is not None:
                req.add_header('Content-Type', content_type or 'application/json')
            try:
                with urllib.request.urlopen(req, timeout=900) as r:
                    raw = r.read()
                    result = r.status, (json.loads(raw) if raw else None)
                if method != 'GET':
                    time.sleep(1)  # GitHub: at least one second between requests that create content
                return result
            except urllib.error.HTTPError as e:
                raw = e.read()
                try:
                    answer = json.loads(raw) if raw else None
                except ValueError:
                    answer = None
                message = answer.get('message', '') if isinstance(answer, dict) else ''
                if e.code in (403, 429) and 'rate limit' in message.lower() and attempt < 5:
                    wait = int(e.headers.get('Retry-After') or 0) or 60 * (attempt + 1)
                    if e.headers.get('X-RateLimit-Remaining') == '0' and e.headers.get('X-RateLimit-Reset'):
                        wait = max(wait, int(e.headers['X-RateLimit-Reset']) - int(time.time()) + 5)
                    print('    GitHub rate limit, waiting %d s ...' % wait)
                    time.sleep(wait)
                    continue
                return e.code, answer
            except OSError as e:  # URLError, timeouts: no connection
                raise Failure('cannot reach %s (%s): check the internet connection or the proxy (HTTPS_PROXY)'
                              % (url.split('/repos/')[0], getattr(e, 'reason', e)))
        raise Failure('GitHub keeps refusing %s %s (rate limit): try again later' % (method, url))


def message_of(answer):
    return (answer or {}).get('message') if isinstance(answer, dict) else answer


def read_catalog(path):
    entries = {}
    if not os.path.isfile(path):
        return entries
    root = ET.parse(path).getroot()
    if root.get('format_version') != CATALOG_FORMAT:
        raise Failure('%s: format_version %s is not supported' % (path, root.get('format_version')))
    for h in root.findall('helicopter'):
        entry = {f: xml_text(h, f) for f in CATALOG_FIELDS}
        if entry['id']:
            entries[entry['id']] = entry
    return entries


def write_catalog(path, entries):
    updated = datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<!-- Downloadable helicopter packs (HELICOPTER_PACK_SPEC.md, chapter 10), written by '
             'HelperFiles/HelicopterPack/create_releases.py -->',
             '<stru_helicopter_catalog format_version="%s" updated="%s">' % (CATALOG_FORMAT, updated)]
    for id_ in sorted(entries):
        lines.append('  <helicopter>')
        for f in CATALOG_FIELDS:
            value = entries[id_].get(f)
            if value not in (None, ''):
                lines.append('    <%s>%s</%s>' % (f, escape(str(value)), f))
        lines.append('  </helicopter>')
    lines.append('</stru_helicopter_catalog>')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')


class Runner:
    def __init__(self, options):
        self.o = options
        self.dry = not options.execute
        self.api = None
        self.results = []
        self.catalog = read_catalog(options.catalog)
        self.catalog_changed = False

    def step(self, text):
        print('    %s%s' % ('would ' if self.dry else '', text))

    def download_url(self, pack, asset):
        return 'https://github.com/%s/%s/releases/download/%s/%s' % (
            self.o.owner, pack.repo.repo_name, urllib.parse.quote(pack.tag), urllib.parse.quote(asset))

    def notes(self, pack):
        if self.o.notes:
            return self.o.notes
        return ('HoverHere helicopter pack **%s** %s.\n\n'
                'The game downloads it in its helicopter selection. To install it by hand, unzip `%s.zip` into '
                '`%%USERPROFILE%%\\AppData\\LocalLow\\HoverHere\\HoverHere\\Helicopters\\` (the zip holds the folder `%s`).\n\n'
                'License: %s, see `LICENSE.txt` and `CREDITS.md` in the zip.'
                % (pack.name, pack.version, pack.id, pack.id, pack.fields['license'] or 'see LICENSE.txt'))

    # ---------------------------------------------------------------- GitHub
    def repository(self, pack):
        status, repo = self.api.call('GET', '/repos/%s/%s' % (self.o.owner, pack.repo.repo_name))
        if status == 404:
            raise Failure('the repository %s does not exist: run create_repositories.py first' % pack.repo.repo_name)
        if status != 200:
            raise Failure('reading %s failed (%d): %s' % (pack.repo.repo_name, status, message_of(repo)))
        return repo

    def release(self, pack):
        path = '/repos/%s/%s/releases' % (self.o.owner, pack.repo.repo_name)
        status, rel = self.api.call('GET', path + '/tags/' + urllib.parse.quote(pack.tag))
        if status == 200:
            print('    release %s exists' % pack.tag)
            return rel
        if status != 404:
            raise Failure('reading release %s failed (%d): %s' % (pack.tag, status, message_of(rel)))
        self.step('create release %s on %s' % (pack.tag, cr.BRANCH))
        if self.dry:
            return None
        status, rel = self.api.call('POST', path, {
            'tag_name': pack.tag, 'target_commitish': cr.BRANCH, 'name': '%s %s' % (pack.name, pack.version),
            'body': self.notes(pack), 'draft': False, 'prerelease': False})
        if status != 201:
            raise Failure('creating release %s failed (%d): %s' % (pack.tag, status, message_of(rel)))
        return rel

    def upload(self, pack, rel, file, name, content_type, sha256):
        size = os.path.getsize(file)
        for asset in (rel or {}).get('assets', []):
            if asset['name'] != name:
                continue
            digest = asset.get('digest') or ''
            if asset['size'] == size and (not digest or digest == 'sha256:' + sha256):
                print('    %s is already uploaded' % name)
                return asset['browser_download_url']
            if not self.o.replace:
                raise Failure('release %s already has another %s: raise <version> in 005_Parameter/%s_information_file.xml '
                              'and export the pack again (or use --replace)' % (pack.tag, name, pack.id))
            self.step('delete the old %s' % name)
            if not self.dry:
                status, answer = self.api.call('DELETE', '/repos/%s/%s/releases/assets/%d'
                                               % (self.o.owner, pack.repo.repo_name, asset['id']))
                if status != 204:
                    raise Failure('deleting %s failed (%d): %s' % (name, status, message_of(answer)))
        self.step('upload %s (%s)' % (name, cr.mb(size)))
        if self.dry:
            return self.download_url(pack, name)
        upload_url = rel['upload_url'].split('{')[0]
        if UPLOADS != 'https://uploads.github.com':
            upload_url = UPLOADS + urllib.parse.urlparse(upload_url).path
        with open(file, 'rb') as f:
            status, asset = self.api.call('POST', upload_url + '?name=' + urllib.parse.quote(name), data=f.read(),
                                          content_type=content_type)
        if status != 201:
            raise Failure('uploading %s failed (%d): %s' % (name, status, message_of(asset)))
        return asset['browser_download_url']

    # ---------------------------------------------------------------- one helicopter
    def process(self, repo):
        pack = Pack(repo)
        for w in pack.warnings:
            print('    WARNING: %s' % w)
        pack.build_zip(self.o.out)
        print('    %s %s: %s, SHA-256 %s' % (pack.id, pack.version, cr.mb(pack.size), pack.sha256))
        print('    zip: %s' % pack.zip)

        listed = self.catalog.get(pack.id)
        if listed and cr_compare(listed.get('version'), pack.version) > 0:
            raise Failure('the catalog already lists the newer version %s' % listed['version'])

        public = True
        if self.api:
            repo_info = self.repository(pack)
            public = not repo_info.get('private')
            rel = self.release(pack)
            zip_url = self.upload(pack, rel, pack.zip, pack.id + '.zip', 'application/zip', pack.sha256)
            preview_url = ''
            if pack.preview:
                preview_url = self.upload(pack, rel, pack.preview, pack.preview_asset,
                                          'image/png' if pack.preview_asset.endswith('.png') else 'image/jpeg',
                                          sha256_of(pack.preview))
        else:
            zip_url = self.download_url(pack, pack.id + '.zip')
            preview_url = self.download_url(pack, pack.preview_asset) if pack.preview else ''
            print('    release by hand: create the release %s of %s and attach %s%s' % (
                pack.tag, pack.repo.repo_name, pack.zip, ' and ' + pack.preview if pack.preview else ''))

        if not public:
            print('    WARNING: %s is private: the game cannot download its release, no catalog entry (make the '
                  'repository public and run the script again)' % pack.repo.repo_name)
            return 'release only (private repository)'
        entry = dict(pack.fields)
        entry.update({'zip_url': zip_url, 'zip_size': str(pack.size), 'zip_sha256': pack.sha256, 'preview_url': preview_url,
                      'min_game_version': self.o.min_game_version or (listed or {}).get('min_game_version', '')})
        if listed == entry:
            print('    catalog entry is up to date')
            return 'ok'
        self.step('write the catalog entry %s %s' % (pack.id, pack.version))
        self.catalog[pack.id] = entry
        self.catalog_changed = True
        return 'ok'

    def main(self):
        data = os.path.abspath(self.o.data)
        if not os.path.isdir(data):
            raise Failure('data folder %s not found' % data)
        if not self.o.local_only:
            token = cr.github_token()
            if token:
                self.api = ReleaseApi(token)
                login = self.api.login()
                if login.lower() != self.o.owner.lower():
                    raise Failure('the token belongs to %s, not to %s' % (login, self.o.owner))
            elif not self.dry:
                raise Failure('no GitHub token: set GITHUB_TOKEN (or use --local-only)')
            else:
                print('No GitHub token: the dry run does not read the releases on GitHub.')
        folders = sorted(f for f in os.listdir(data)
                         if f.startswith(cr.PREFIX) and os.path.isdir(os.path.join(data, f)))
        only = {i.lower() for i in self.o.only}
        exclude = {i.lower() for i in self.o.exclude}
        for folder in folders:
            repo = cr.Repo(data, folder)
            if repo.common or (only and repo.id.lower() not in only) or (not only and repo.id.lower() in exclude):
                continue
            print('\n%s (%s)' % (repo.id, folder))
            try:
                self.results.append((repo.id, self.process(repo)))
            except (Failure, ET.ParseError, OSError) as e:
                print('    ERROR: %s' % e)
                self.results.append((repo.id, 'ERROR: %s' % e))
        if self.catalog_changed:
            print('\n%s %s' % ('would write' if self.dry else 'writing', self.o.catalog))
            if not self.dry:
                write_catalog(self.o.catalog, self.catalog)
                print('Commit and push catalog.xml in the game repository: the game reads it from GitHub.')
        print('\nSummary%s:' % (' (dry run, nothing changed on GitHub or in the catalog; run with --execute)' if self.dry else ''))
        for name, state in self.results:
            print('  %-30s %s' % (name, state))
        return 1 if any(s.startswith('ERROR') for _, s in self.results) else 0


def cr_compare(a, b):
    """Like HelicopterPackCatalog.Compare_Versions of the game."""
    def parts(v):
        v = (v or '').strip()
        v = v[1:] if v[:1] in ('v', 'V') else v
        return re.split(r'[._\- ]', v) if v else []
    pa, pb = parts(a), parts(b)
    for i in range(max(len(pa), len(pb))):
        x = pa[i] if i < len(pa) else '0'
        y = pb[i] if i < len(pb) else '0'
        if x.isdigit() and y.isdigit():
            r = (int(x) > int(y)) - (int(x) < int(y))
        else:
            r = (x > y) - (x < y)
        if r:
            return r
    return 0


def parse(argv):
    here = os.path.dirname(os.path.abspath(__file__))
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--data', default=os.path.join(here, '..', '..', '..', 'HoverHere-data'),
                   help='folder with the HoverHere-Heli-* folders (default: HoverHere-data next to the repository)')
    p.add_argument('--owner', default=cr.OWNER, help='GitHub account (default %(default)s)')
    p.add_argument('--only', nargs='+', default=[], metavar='ID',
                   help='process only these ids (e.g. AH56_Cheyenne); they are processed even if excluded')
    p.add_argument('--exclude', nargs='+', default=cr.DEFAULT_EXCLUDE, metavar='ID',
                   help='ids to skip when --only is not given (default: %s)' % ' '.join(cr.DEFAULT_EXCLUDE))
    p.add_argument('--out', default=None, help='folder for the zips (default: <data>/_release_zips)')
    p.add_argument('--catalog', default=os.path.join(here, '..', '..', 'HoverHere', 'Assets', 'StreamingAssets',
                                                     'Helicopters', 'catalog.xml'),
                   help='catalog file of the game repository')
    p.add_argument('--min-game-version', default='', help='oldest HoverHere version (Application.version, e.g. '
                                                         '2027.01.01) for the processed packs; default: none')
    p.add_argument('--notes', default='', help='release text (default: install hint and license)')
    p.add_argument('--replace', action='store_true', help='replace different assets of an existing release')
    p.add_argument('--local-only', action='store_true', help='no GitHub access (releases made by hand)')
    p.add_argument('--execute', action='store_true', help='make the changes (default: dry run)')
    o = p.parse_args(argv)
    o.out = os.path.abspath(o.out or os.path.join(o.data, '_release_zips'))
    o.catalog = os.path.abspath(o.catalog)
    return o


if __name__ == '__main__':
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(errors='replace')
    try:
        sys.exit(Runner(parse(sys.argv[1:])).main())
    except Failure as e:
        print('ERROR: %s' % e)
        sys.exit(1)
