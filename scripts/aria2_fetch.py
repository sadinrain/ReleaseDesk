"""Fetch pinned aria2 archives, keeping partial downloads out of the cache."""
import hashlib
import io
import shutil
import tempfile
import time
import zipfile
from concurrent.futures import ThreadPoolExecutor
from http.client import HTTPException
from pathlib import Path
from urllib.request import urlopen

from aria2_sources import source_backup


def matches(path, expected):
    if not path.is_file() or path.is_symlink():
        return False
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest() == expected


def download(pair, path, timeout):
    url, expected = pair
    with urlopen(url, timeout=timeout) as response, path.open('wb') as output:
        shutil.copyfileobj(response, output)
    if not matches(path, expected):
        raise ValueError('SHA-256 mismatch')


def restore_sources(missing, scratch):
    """Open only Source.zip from the pinned release. Validate each requested archive separately."""
    bundle = scratch / 'backup.zip'
    download(source_backup, bundle, timeout=60)
    member = Path(source_backup[0]).stem + '/Engines/aria2/Source.zip'
    with zipfile.ZipFile(bundle) as package:
        data = package.read(member)
    with zipfile.ZipFile(io.BytesIO(data)) as sources:
        for target, (_, expected) in missing.items():
            if target.name not in sources.namelist():
                continue
            temp = scratch / target.name
            with sources.open(target.name) as source, temp.open('wb') as output:
                shutil.copyfileobj(source, output)
            if matches(temp, expected):
                temp.replace(target)
                print(f'aria2: recovered {target.name} from verified Source.zip')
            else:
                print(f'aria2: rejected {target.name} from Source.zip (SHA-256 mismatch)')


def fetch_archives(cache, archives):
    """The first archive is the official binary. Only subsequent archives are source files."""
    cache.mkdir(parents=True, exist_ok=True)
    targets = {cache / url.rsplit('/', 1)[1]: (url, sha) for url, sha in archives}
    binary = next(iter(targets))
    pending = [path for path, (_, sha) in targets.items() if not matches(path, sha)]
    print(f'aria2: verified cache {len(targets) - len(pending)}/{len(targets)}')
    if not pending:
        return list(targets)

    with tempfile.TemporaryDirectory(dir=cache) as tmp, ThreadPoolExecutor(max_workers=5) as pool:
        scratch = Path(tmp)

        def attempt(path):
            temp = scratch / path.name
            try:
                download(targets[path], temp, timeout=timeout)
                temp.replace(path)
            except (OSError, HTTPException, ValueError) as exc:
                print(f'aria2: {path.name} attempt {number} failed ({exc})')
                return path

        for number, timeout in enumerate((15, 30, 60), 1):
            if number > 1:
                time.sleep(2 ** (number - 1))
            pending = [path for path in pool.map(attempt, pending) if path is not None]
            if number == 1:
                sources = {path: targets[path] for path in pending if path != binary}
                if sources:
                    try:
                        restore_sources(sources, scratch)
                    except (OSError, HTTPException, ValueError, KeyError, zipfile.BadZipFile) as exc:
                        print(f'aria2: source backup unavailable ({exc})')
                    pending = [p for p in pending if not matches(p, targets[p][1])]
            if not pending:
                return list(targets)
    raise RuntimeError('aria2: cannot verify ' + ', '.join(p.name for p in pending))
