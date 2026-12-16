# aria2 1.37.0 · Windows x64

ReleaseDesk 随绿色包分发上游官方发布的独立、未经修改的 aria2c.exe（win-64bit-build1）。通过标准本机 JSON-RPC 交互，不链接 libaria2。可在偏好设置中切换至 HttpClient 或自行提供兼容的 aria2c。

aria2 © 2006–2019 Tatsuhiro Tsujikawa 及贡献者。依据 GNU GPL v2 或后续版本发布，不提供担保。完整条款见 COPYING，作者见 AUTHORS。你可以按该许可使用、修改、重新构建并再分发 aria2。相应源码随同二进制放在 Source.zip 中，不需要另行向作者索取。ReleaseDesk 主程序的授权范围不变。

## 对应源码

Source.zip 包含 aria2-1.37.0.tar.xz、全部六个静态依赖的源码归档、SQLite 原始源码与 amalgamation、构建脚本以及 SHA256-ORIGINS.txt。上游发布页 https://github.com/aria2/aria2/releases/tag/release-1.37.0 。

- GMP 6.3.0（GNU LGPL v3 或 GNU GPL v2，见源码中的 COPYING、COPYING.LESSERv3）
- Expat 2.5.0（MIT）
- SQLite 3.43.1（公有领域）
- zlib 1.3（zlib）
- c-ares 1.19.1（MIT 风格许可）
- libssh2 1.11.0（BSD 风格许可）

各组件的原始许可随源码保留，另在引擎目录附上许可文本。README.mingw 含官方 Windows 构建说明。以上条款只适用于相应组件。

## 构建

在 Ubuntu 环境解压 Source.zip，以 Dockerfile.mingw 为准，使用 x86_64-w64-mingw32 目标。联网可在脚本目录运行下列命令。历史下载地址不可用时，请使用同包的源码。

    docker build -f Dockerfile.mingw -t aria2-win64 --build-arg HOST=x86_64-w64-mingw32 --build-arg ARIA2_VERSION=release-1.37.0 --build-arg ARIA2_REF=refs/tags/release-1.37.0 .

也可将 Dockerfile 中的 curl 下载步骤替换为 COPY 对应源码归档，在构建依赖后用已解压的 aria2-1.37.0 源码代替 git clone，设置 HOST=x86_64-w64-mingw32，按 mingw-config 和 Dockerfile 的参数运行 ./mingw-config、make 和 $HOST-strip src/aria2c.exe。保留原始源文件、构建脚本及版权声明。不同编译环境产生的文件哈希可能不同，可通过外部引擎选项加载自行构建的版本。
