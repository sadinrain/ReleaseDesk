"""Offline tests. No GitHub writes, credentials or live application data."""
import contextlib
import hashlib
import io
import sqlite3
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import aria2_fetch as fetch
import maintain
import portable as p


def archive(entries):
    data = io.BytesIO()
    with zipfile.ZipFile(data, 'w') as bundle:
        for name, content in entries.items():
            bundle.writestr(name, content)
    return data.getvalue()


def pin(name, data):
    return 'https://example.invalid/' + name, hashlib.sha256(data).hexdigest()


class AriaFetchTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.cache = Path(tmp.name)
        self.binary = pin('bin.zip', b'official')
        (self.cache / 'bin.zip').write_bytes(b'official')
        self.sources = [pin('a.tar', b'a'), pin('b.tar', b'b')]
        self.enterContext(patch.object(fetch.time, 'sleep'))
        self.enterContext(contextlib.redirect_stdout(io.StringIO()))

    def test_outage_uses_one_backup_then_offline_cache(self):
        (self.cache / 'a.tar').write_bytes(b'broken')
        data = archive({'prior/Engines/aria2/Source.zip': archive({'a.tar': b'a', 'b.tar': b'b'})})
        backup = pin('prior.zip', data)
        def offline(url, timeout):
            if url == backup[0]:
                return io.BytesIO(data)
            raise TimeoutError()
        with patch.object(fetch, 'source_backup', backup), patch.object(fetch, 'urlopen', side_effect=offline) as get:
            paths = fetch.fetch_archives(self.cache, [self.binary, *self.sources])
            self.assertEqual([p.read_bytes() for p in paths], [b'official', b'a', b'b'])
            self.assertEqual(get.call_count, 3)
            get.reset_mock()
            self.assertEqual(fetch.fetch_archives(self.cache, [self.binary, *self.sources]), paths)
            get.assert_not_called()

    def test_reject_modified_pack_and_wrong_nested_source(self):
        for outer_tamper in (True, False):
            content = b'a' if outer_tamper else b'wrong'
            data = archive({'prior/Engines/aria2/Source.zip': archive({'a.tar': content})})
            backup = pin('prior.zip', b'other' if outer_tamper else data)
            with self.subTest(outer_tamper=outer_tamper), patch.object(fetch, 'source_backup', backup), \
                    patch.object(fetch, 'urlopen', side_effect=[TimeoutError(), io.BytesIO(data),
                                                               TimeoutError(), TimeoutError()]):
                with self.assertRaisesRegex(RuntimeError, 'a.tar'):
                    fetch.fetch_archives(self.cache, [self.binary, self.sources[0]])
                self.assertEqual(list(self.cache.iterdir()), [self.cache / 'bin.zip'])

    def test_binary_retries_only_official_source(self):
        (self.cache / 'bin.zip').write_bytes(b'partial')
        with patch.object(fetch, 'urlopen', side_effect=[io.BytesIO(b'bad'), TimeoutError(),
                                                       io.BytesIO(b'official')]) as get:
            paths = fetch.fetch_archives(self.cache, [self.binary])
            self.assertEqual(paths[0].read_bytes(), b'official')
            self.assertEqual([call.args[0] for call in get.call_args_list], [self.binary[0]] * 3)

    def test_backup_unavailable_retries_upstream(self):
        with patch.object(fetch, 'urlopen', side_effect=[TimeoutError(), TimeoutError(), io.BytesIO(b'a')]):
            paths = fetch.fetch_archives(self.cache, [self.binary, self.sources[0]])
            self.assertEqual(paths[1].read_bytes(), b'a')


class MaintenanceTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        self.live, self.stage = root / 'app with spaces', root / 'stage'
        (self.live / 'Data').mkdir(parents=True)
        (self.live / 'Downloads').mkdir()
        (self.live / 'Downloads/app.apk').write_bytes(b'known package')
        (self.live / p.APP).write_bytes(b'old')
        (self.live / 'THIRD-PARTY.md').write_text('old terms')
        with contextlib.closing(sqlite3.connect(self.live / 'Data/desk.db')) as db:
            db.execute('create table kv(k text primary key, v text)')
            db.executemany('insert into kv values(?,?)', [('config', '{"Repos":[]}'), ('files', '[{}]'),
                           ('logs', '[{}]'), ('token', '"placeholder"'), ('registered', 'true')])
            db.commit()
        self.stage.mkdir()
        (self.stage / p.APP).write_bytes(b'new')
        (self.stage / 'THIRD-PARTY.md').write_text('new terms')

    def saved(self):
        with contextlib.redirect_stdout(io.StringIO()):
            return p.backup(self.live)

    def test_backup_and_replace_preserve_data(self):
        before = p.database_state(self.live)
        saved = self.saved()
        p.replace_program(self.live, self.stage, saved)
        self.assertEqual(p.database_state(self.live), before)
        self.assertEqual((self.live / p.APP).read_bytes(), b'new')
        self.assertEqual((saved / p.APP).read_bytes(), b'old')
        self.assertFalse((saved / 'Downloads').exists())
        self.assertEqual((self.live / 'Downloads/app.apk').read_bytes(), b'known package')

    def test_failure_rolls_back_files(self):
        saved = self.saved()
        (self.stage / '使用说明.txt').write_text('new')
        replace = p.os.replace

        def interrupted(src, dest):
            if dest.name == p.APP:
                raise PermissionError('test locked executable')
            replace(src, dest)

        with patch.object(p.os, 'replace', interrupted), self.assertRaises(PermissionError):
            p.replace_program(self.live, self.stage, saved)
        self.assertEqual((self.live / 'THIRD-PARTY.md').read_text(), 'old terms')
        self.assertFalse((self.live / '使用说明.txt').exists())
        self.assertEqual((self.live / p.APP).read_bytes(), b'old')

    def test_reject_user_data_and_paths(self):
        for name in ('Data/desk.db', 'Downloads/app.apk', '../ReleaseDesk.exe',
                     'licenses/../../notes.txt', 'Engines/aria2/fake.exe', 'licenses/a.txt:secret'):
            self.assertFalse(p.allowed_file(name))
        (self.stage / 'Data').mkdir()
        (self.stage / 'Data/desk.db').write_bytes(b'unwanted')
        with self.assertRaises(ValueError):
            p.replace_program(self.live, self.stage, self.saved())
        self.assertEqual(p.database_state(self.live)[1], (0, 1, 1))

    def test_tampered_package_rejected_before_extraction(self):
        names = p.assets_for('2.0.0') - {p.SUMS}
        for name in names:
            (self.stage / name).write_bytes(b'payload')
        lines = [p.digest(self.stage / n) + '  ' + n for n in names]
        (self.stage / p.SUMS).write_text('\n'.join(lines))
        (self.stage / p.APP).write_bytes(b'tampered')
        with self.assertRaisesRegex(ValueError, 'SHA-256'):
            p.verify_assets(self.stage, '2.0.0')

    def test_one_install_lock(self):
        with p.idle_install(self.live):
            with self.assertRaises(ValueError), p.idle_install(self.live):
                self.fail('re-entered')

    def test_safe_dry_run(self):
        with patch.object(maintain, 'preflight', return_value='1234'), patch.object(maintain, 'git') as git, \
             patch.object(maintain, 'gh') as gh, contextlib.redirect_stdout(io.StringIO()):
            maintain.publish('v2.0.0', False)
            git.assert_not_called()
            gh.assert_not_called()
        with patch.object(p, 'file_version', return_value='1.4.0'), patch.object(p, 'verify_assets') as verify, \
             contextlib.redirect_stdout(io.StringIO()):
            p.upgrade(self.live, self.stage, '2.0.0', False)
            verify.assert_called_once()
            with self.assertRaises(ValueError):
                p.upgrade(self.live, self.stage, '1.4.0', False)
        self.assertFalse((self.live / 'Backup').exists())

    def test_failed_checks_cannot_push(self):
        with patch.object(maintain, 'preflight', return_value='abc'), patch.object(maintain, 'gh'), \
             patch.object(maintain, 'git', return_value='') as git, patch.dict(p.os.environ), \
             patch.object(maintain, 'check', side_effect=ValueError('test failure')), self.assertRaises(ValueError):
            maintain.publish('v2.0.0', True)
        self.assertFalse(any('push' in call.args for call in git.call_args_list))

    def test_publish_uses_exact_tested_commit_and_tag(self):
        with patch.object(maintain, 'preflight', return_value='abc'), patch.object(maintain, 'gh'), \
             patch.object(maintain, 'git', return_value='') as git, patch.dict(p.os.environ), \
             patch.object(maintain, 'check') as checks, patch.object(maintain, 'fetch') as fetch, \
             contextlib.redirect_stdout(io.StringIO()):
            maintain.publish('v2.0.0', True)
        checks.assert_called_once()
        pushes = [call.args for call in git.call_args_list if 'push' in call.args]
        self.assertEqual(len(pushes), 1)
        self.assertEqual(pushes[0][-5:], ('push', '--atomic', 'origin', 'abc:refs/heads/main', 'abc:refs/tags/v2.0.0'))
        fetch.assert_called_once_with('v2.0.0', wait=1200, commit='abc')

    def test_changed_commit_cannot_push(self):
        with patch.object(maintain, 'preflight', side_effect=['abc', 'def']), patch.object(maintain, 'gh'), \
             patch.object(maintain, 'git', return_value='') as git, patch.dict(p.os.environ), \
             patch.object(maintain, 'check'), self.assertRaises(ValueError):
            maintain.publish('v2.0.0', True)
        self.assertFalse(any('push' in call.args for call in git.call_args_list))

    def test_tag_validation(self):
        for v in ('../bad', '1.4.0-rc', '1.4.0 --force', '10.0', '1.04.0'):
            with self.assertRaises(ValueError):
                p.version_number(v)


if __name__ == '__main__':
    unittest.main()
