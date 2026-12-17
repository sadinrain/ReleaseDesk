"""Build a redistributable, self-contained aria2 directory from pinned upstream archives."""
from aria2_sources import archives, engine_sha256
from aria2_fetch import fetch_archives
import hashlib, pathlib, shutil, sys, tarfile, zipfile

root = pathlib.Path(__file__).resolve().parent.parent
cache = root / 'artifacts' / 'aria'
dest = pathlib.Path(sys.argv[1]) / 'Engines' / 'aria2'
dest.mkdir(parents=True, exist_ok=True)

binary, *sources = fetch_archives(cache, archives)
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
