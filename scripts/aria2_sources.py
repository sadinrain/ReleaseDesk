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
engine_sha256 = 'be2099c214f63a3cb4954b09a0becd6e2e34660b886d4c898d260febfe9d70c2'

# A previously distributed copy of the same sources. Never take executables from it.
source_backup = (
    'https://github.com/sadinrain/ReleaseDesk/releases/download/v1.4.0/ReleaseDesk-1.4.0-win-x64.zip',
    'af62949942670f5e69b746409164084bcc648f05dbe28d04265a62e807201017',
)
