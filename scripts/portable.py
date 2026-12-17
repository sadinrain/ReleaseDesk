"""Inspect a ReleaseDesk portable bundle and upgrade only the files it owns."""
import ctypes
from ctypes import wintypes
import hashlib
import io
import json
import os
from pathlib import Path
import re
import shutil
import sqlite3
import stat
import subprocess
import tempfile
import zipfile
from contextlib import closing, contextmanager, nullcontext
from datetime import datetime
from uuid import uuid4

from aria2_sources import archives, engine_sha256

ROOT = Path(__file__).resolve().parents[1]
APP = 'ReleaseDesk.exe'
SIG = APP + '.sig'
SUMS = 'SHA256SUMS.txt'
ENGINE = 'Engines/aria2/'
ENGINE_DOCS = {'AUTHORS', 'COPYING', 'ChangeLog', 'LICENSE.OpenSSL', 'NEWS',
               'README.html', 'README.md', 'README.mingw'}
PROGRAM = {APP, '使用说明.txt', 'THIRD-PARTY.md'}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def version_number(value):
    require(re.fullmatch(r'(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)', value, re.ASCII),
            '版本格式应为 X.Y.Z')
    return tuple(map(int, value.split('.')))


def file_version(exe):
    value = subprocess.check_output(
        ['pwsh', '-NoProfile', '-NonInteractive', '-Command',
         '$ErrorActionPreference="Stop"; (Get-Item -LiteralPath $env:RD_CHECK_EXE).VersionInfo.ProductVersion'],
        env={**os.environ, 'RD_CHECK_EXE': str(exe)}, text=True).strip().split('+')[0]
    version_number(value)
    return value


def assets_for(version):
    version_number(version)
    return {f'ReleaseDesk-{version}-win-x64.zip', APP, SIG, SUMS}


def check_sources(data):
    with zipfile.ZipFile(io.BytesIO(data)) as sources:
        items = sources.infolist()
        require(len(items) == len(set(sources.namelist())) and
                sum(x.file_size for x in items) < 256 * 1024**2, 'aria2 源码归档异常')
        require(sources.testzip() is None and sources.read('BUILD.md'), '缺少构建说明或源码损坏')
        origins = sources.read('SHA256-ORIGINS.txt').decode('utf-8').splitlines()
        require(origins == [f'{h}  {url}' for url, h in archives], 'aria2 来源清单与仓库固定版本不符')
        for url, expected in archives[1:]:
            name = url.rsplit('/', 1)[1]
            require(hashlib.sha256(sources.read(name)).hexdigest() == expected, '源码摘要错误 ' + name)


def allowed_file(name):
    if name in PROGRAM:
        return True
    if name.startswith(ENGINE):
        leaf = name[len(ENGINE):]
        return leaf in ENGINE_DOCS | {'aria2c.exe', 'Source.zip'} or bool(
            re.fullmatch(r'[\w.-]+-(?:LICENSE(?:\.md)?|COPYING(?:\.LESSERv3)?)\.txt', leaf, re.ASCII))
    return bool(re.fullmatch(r'licenses/[\w.-]+\.(txt|md)', name, re.IGNORECASE | re.ASCII))


def verify_assets(folder, version, *, signed=True, extract=None):
    """Only a fresh local build may omit the detached signature."""
    required = assets_for(version)
    if not signed:
        required.remove(SIG)
    for name in required:
        require((folder / name).is_file(), '缺少发布文件 ' + name)
    checks = {}
    for line in (folder / SUMS).read_text(encoding='utf-8-sig').splitlines():
        match = re.fullmatch(r'([0-9a-fA-F]{64})  ([\w.-]+)', line, re.ASCII)
        require(match and match[2] not in checks, '校验清单格式错误或重复')
        checks[match[2]] = match[1].lower()
    require(set(checks) == required - {SUMS}, '校验清单与预期的版本或文件不一致')
    for name, expected in checks.items():
        require(digest(folder / name) == expected, 'SHA-256 不匹配 ' + name)
    if signed:
        subprocess.run(['pwsh', '-NoProfile', '-NonInteractive', '-File', str(ROOT / 'scripts/verify.ps1'),
                        '-Folder', str(folder)], check=True, stdout=subprocess.DEVNULL)
    require(file_version(folder / APP) == version, 'EXE 版本与目标版本不符')
    prefix = f'ReleaseDesk-{version}-win-x64/'
    with zipfile.ZipFile(folder / (prefix[:-1] + '.zip')) as z:
        items = z.infolist()
        require(len(items) <= 200 and sum(x.file_size for x in items) < 512 * 1024**2, 'ZIP 大小或文件数异常')
        files = {}
        for item in items:
            require(item.filename.startswith(prefix), 'ZIP 根目录或版本错误')
            name = item.filename[len(prefix):]
            if item.is_dir():
                require(name in {'', 'licenses/', 'Engines/', ENGINE}, '意外目录')
                continue
            require(allowed_file(name) and not stat.S_ISLNK(item.external_attr >> 16)
                    and name.casefold() not in files and not (os.path.isreserved(name) if hasattr(os.path, 'isreserved') else Path(name).is_reserved())
                    and item.file_size > 0, 'ZIP 包含非发布文件、重名文件或空文件')
            files[name.casefold()] = (name, item)
        mandatory = PROGRAM | {ENGINE + n for n in ('Source.zip', 'aria2c.exe', 'COPYING', 'README.md')}
        mandatory.update('licenses/' + p.name for p in (ROOT / 'licenses').iterdir()
                         if p.suffix.lower() in {'.txt', '.md'})
        require(mandatory <= {x[0] for x in files.values()}, '绿色包缺少组件、许可或使用说明')
        for name, item in files.values():
            data = z.read(item)
            if name == APP:
                require(hashlib.sha256(data).hexdigest() == checks[APP], 'ZIP 内外 EXE 不一致')
            elif name == ENGINE + 'aria2c.exe':
                require(hashlib.sha256(data).hexdigest() == engine_sha256, 'aria2 引擎摘要不符')
            elif name == ENGINE + 'Source.zip':
                check_sources(data)
            elif name == ENGINE + 'COPYING':
                require(b'GNU GENERAL PUBLIC LICENSE' in data, 'aria2 许可不正确')
            if extract is not None:
                dest = extract / name
                dest.parent.mkdir(parents=True, exist_ok=True)
                with dest.open('xb') as f:
                    f.write(data)
    return checks


def regular(path):
    """Reject Windows junctions, symlinks and other reparse points, including broken links."""
    try:
        info = path.lstat()
    except FileNotFoundError:
        return
    require(not getattr(info, 'st_file_attributes', 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
            and not stat.S_ISLNK(info.st_mode), '遇到链接或重解析点，已停止 ' + str(path))


def install_path(path):
    base = Path(os.path.abspath(path))
    require(base.parent != base, '不能使用卷根目录')
    for parent in [*reversed(base.parents), base, base / APP, base / 'Data', base / 'Data/desk.db']:
        regular(parent)
    require((base / APP).is_file() and (base / 'Data/desk.db').is_file(), '请指定已使用的 ReleaseDesk 安装目录')
    return base


@contextmanager
def idle_install(base):
    # Same identity as SystemTasks.Id. Keep the mutex until all replacements have finished.
    identity = hashlib.sha256((str(base) + '\\').upper().encode()).hexdigest()[:12].upper()
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    create = kernel.CreateMutexW
    create.argtypes = (wintypes.LPVOID, wintypes.BOOL, wintypes.LPCWSTR)
    create.restype = wintypes.HANDLE
    kernel.CloseHandle.argtypes = (wintypes.HANDLE,)
    kernel.ReleaseMutex.argtypes = (wintypes.HANDLE,)
    ctypes.set_last_error(0)
    handle = create(None, True, 'ReleaseDesk-' + identity)
    error = ctypes.get_last_error()
    if not handle:
        raise ctypes.WinError(error)
    try:
        require(error != 183, 'ReleaseDesk 正在运行。请从托盘退出后重试，未结束进程。')
        yield
    finally:
        if error != 183:
            kernel.ReleaseMutex(handle)
        kernel.CloseHandle(handle)


def database_state(base):
    db = base / 'Data/desk.db'
    with closing(sqlite3.connect(db.as_uri() + '?mode=ro', uri=True)) as con:
        require(con.execute('PRAGMA integrity_check').fetchall() == [('ok',)], '数据库完整性检查失败')
        rows = dict(con.execute('SELECT k,v FROM kv'))
    require('config' in rows, '数据库没有已保存的配置')
    counts = (len(json.loads(rows['config'])['Repos']), len(json.loads(rows.get('files', '[]'))),
              len(json.loads(rows.get('logs', '[]'))))
    return rows, counts


def installed_files(base):
    for name in sorted(PROGRAM):
        regular(base / name)
        if (base / name).is_file():
            yield Path(name)
    for name in ('Data', 'Engines', 'licenses'):
        root = base / name
        regular(root)
        if root.exists():
            for item in root.rglob('*'):
                regular(item)
                if item.is_file():
                    yield item.relative_to(base)


def backup(base):
    """Caller holds the install mutex. Backups never enter the source tree or dist."""
    before, counts = database_state(base)
    regular(base / 'Backup')
    target = base / 'Backup' / ('pre-' + datetime.now().strftime('%Y%m%d-%H%M%S-') + uuid4().hex[:8])
    target.mkdir(parents=True)
    for rel in installed_files(base):
        dest = target / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(base / rel, dest)
        require(digest(base / rel) == digest(dest), '备份校验失败')
    require(database_state(target)[0] == before, '备份数据库与原始数据不一致')
    print(f'备份通过，仓库 {counts[0]}，索引 {counts[1]}，日志 {counts[2]}。{target}', flush=True)
    return target


def replace_program(base, staged, saved):
    # Temp files on the same volume allow atomic file replacement, including rollback.
    entries = sorted((p.relative_to(staged) for p in staged.rglob('*') if p.is_file()),
                     key=lambda p: (p.name == APP, str(p)))
    require(Path(APP) in entries, '缺少程序文件')
    for rel in entries:
        require(allowed_file(rel.as_posix()), '拒绝覆盖非程序文件')
        for part in list(reversed(rel.parents)) + [rel]:
            regular(base / part)
        dest = base / rel
        require(not dest.exists() or (dest.is_file() and (saved / rel).is_file()
                and digest(dest) == digest(saved / rel)), '安装目录已变化或备份不完整')
    changed = []
    try:
        for rel in entries:
            dest = base / rel
            dest.parent.mkdir(parents=True, exist_ok=True)
            expected = digest(staged / rel)
            os.replace(staged / rel, dest)
            changed.append(rel)
            require(digest(dest) == expected, '替换后的文件校验失败')
        require(database_state(base) == database_state(saved), '升级期间发现数据库变化')
    except BaseException:
        for rel in reversed(changed):
            dest, old = base / rel, saved / rel
            if old.exists():
                shutil.copy2(old, staged / rel)
                os.replace(staged / rel, dest)
            else:
                dest.unlink()
        raise


def upgrade(base, assets, version, apply):
    current = file_version(base / APP)
    with (idle_install(base) if apply else nullcontext()), tempfile.TemporaryDirectory(
            prefix='rd-stage-', dir=base if apply else None) as tmp:
        staged = Path(tmp)
        verify_assets(assets, version, extract=staged)
        print(f'已核验正式包，当前 {current}，目标 {version}。')
        require(version_number(version) > version_number(current), '已是相同或更高版本，不覆盖。')
        if not apply:
            print('预演通过。未更改安装目录。')
            return
        require(file_version(base / APP) == current, '程序版本已变化，请重试')
        require(not any((base / 'Data' / p).exists() for p in ('verified.exe', 'pending.exe', 'pending.exe.sig')),
                '存在待处理的程序更新，请先检查')
        saved = backup(base)
        replace_program(base, staged, saved)
        print('原位升级完成，数据库全部键值一致。')
