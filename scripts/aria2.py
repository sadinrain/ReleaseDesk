"""Build a redistributable, self-contained aria2 directory from pinned upstream archives."""
import concurrent.futures, hashlib, pathlib, shutil, sys, tarfile, time, urllib.request, zipfile

root = pathlib.Path(__file__).resolve().parent.parent
cache = root / 'artifacts' / 'aria'
cache.mkdir(parents=True, exist_ok=True)
dest = pathlib.Path(sys.argv[1]) / 'Engines' / 'aria2'
dest.mkdir(parents=True, exist_ok=True)
base = 'https://github.com/aria2/aria2/releases/download/release-1.37.0/'
archives = [
 (base+'aria2-1.37.0-win-64bit-build1.zip','67d015301eef0b612191212d564c5bb0a14b5b9c4796b76454276a4d28d9b288'),
 (base+'aria2-1.37.0.tar.xz','60a420ad7085eb616cb6e2bdf0a7206d68ff3d37fb5a956dc44242eb2f79b66b'),
 ('https://ftp.gnu.org/gnu/gmp/gmp-6.3.0.tar.xz','a3c2b80201b89e68616f4ad30bc66aee4927c3ce50e33929ca819d5c43538898'),
 ('https://github.com/libexpat/libexpat/releases/download/R_2_5_0/expat-2.5.0.tar.bz2','6f0e6e01f7b30025fa05c85fdad1e5d0ec7fd35d9f61b22f34998de11969ff67'),
 ('https://www.sqlite.org/2023/sqlite-autoconf-3430100.tar.gz','39116c94e76630f22d54cd82c3cea308565f1715f716d1b2527f1c9c969ba4d9'),
 ('https://www.sqlite.org/2023/sqlite-src-3430100.zip','22e9c2ef49fe6f8a2dbc93c4d3dce09c6d6a4f563de52b0a8171ad49a8c72917'),
 ('https://zlib.net/fossils/zlib-1.3.tar.gz','ff0ba4c292013dbc27530b3a81e1f9a813cd39de01ca5e0f8bf355702efa593e'),
 ('https://github.com/c-ares/c-ares/releases/download/cares-1_19_1/c-ares-1.19.1.tar.gz','321700399b72ed0e037d0074c629e7741f6b2ec2dda92956abe3e9671d3e268e'),
 ('https://libssh2.org/download/libssh2-1.11.0.tar.bz2','e56d81f01f090d3c6eaf5f56c645610fd1a90d92819541d0079ae363d1eed11e')
]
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
if hashlib.sha256((dest/'aria2c.exe').read_bytes()).hexdigest() != 'be2099c214f63a3cb4954b09a0becd6e2e34660b886d4c898d260febfe9d70c2':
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
