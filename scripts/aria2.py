"""Build a redistributable, self-contained aria2 directory from pinned upstream archives."""
from aria2_sources import archives, engine_sha256
import concurrent.futures, hashlib, pathlib, shutil, sys, tarfile, time, urllib.request, zipfile

root = pathlib.Path(__file__).resolve().parent.parent
cache = root / 'artifacts' / 'aria'
cache.mkdir(parents=True, exist_ok=True)
dest = pathlib.Path(sys.argv[1]) / 'Engines' / 'aria2'
dest.mkdir(parents=True, exist_ok=True)


def get(pair):
    url, digest = pair
    file = cache / url.split('/')[-1]
    for attempt in range(4):
        try:
            if not file.exists() or attempt:
                with urllib.request.urlopen(url,timeout=90) as response, file.open('wb') as output:
                    shutil.copyfileobj(response,output)
            if hashlib.sha256(file.read_bytes()).hexdigest() != digest:
                raise ValueError('SHA256 mismatch for '+file.name)
            return file
        except Exception:
            if attempt==3: raise
            time.sleep(2**attempt)
with concurrent.futures.ThreadPoolExecutor(5) as pool:
    binary,*sources = pool.map(get,archives)
with zipfile.ZipFile(binary) as z:
    for member in z.namelist():
        if not member.endswith('/'):
            (dest / pathlib.PurePosixPath(member).name).write_bytes(z.read(member))
if hashlib.sha256((dest/'aria2c.exe').read_bytes()).hexdigest() != engine_sha256:
    raise ValueError('unexpected engine')
with zipfile.ZipFile(dest/'Source.zip','w') as out:
    for src in sources:
        out.write(src,src.name)
        if src.suffix=='.zip': continue
        with tarfile.open(src) as tar:
            for item in tar.getmembers():
                if item.name.count('/')!=1 or not item.isfile():continue
                folder, name=item.name.split('/')
                if name in ['LICENSE','COPYING','LICENSE.md','COPYING.LESSERv3']:
                    (dest/(folder+'-'+name+'.txt')).write_bytes(tar.extractfile(item).read())
                if name in ['Dockerfile.mingw','mingw-config','mingw-release','mingw-build-memo']:
                    out.writestr(name,tar.extractfile(item).read())
    out.writestr('SHA256-ORIGINS.txt',''.join(h+'  '+url+'\n' for url,h in archives))
    out.write(root/'docs'/'aria2.md','BUILD.md')
shutil.copyfile(root/'docs'/'aria2.md',dest/'README.md')
