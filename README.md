<div align="center">
  <img src="src/Logo.png" width="88" alt="ReleaseDesk">
  <h1>ReleaseDesk</h1>
  <p>在 Windows 上定时检查 GitHub Releases，把 Android 和 Windows 安装包整理到指定文件夹。</p>
  <p><a href="https://github.com/sadinrain/ReleaseDesk/releases/latest"><strong>下载绿色版</strong></a> · <a href="使用说明.txt">使用说明</a> · <a href="CHANGELOG.md">更新历史</a> · <a href="https://github.com/sadinrain/ReleaseDesk/issues/new/choose">反馈问题</a></p>
</div>

![软件管理界面，使用示例仓库演示](docs/library.png)

## 目录清理与外观

- 编辑仓库启用或更换独立目录后，自动检查该仓库在全局目录中的同内容安装包。也可在偏好设置中点击「清理重复文件」手动扫描。
- 根据已登记的安装包和 SHA-256 核对，跨目录时保留独立目录中的文件。请核对保留路径和副本路径，勾选确认后才会移入回收站。缺少有效原件或文件已改动时跳过。
- 颜色模式支持浅色、深色和跟随 Windows 应用颜色。调整按钮悬停和按下时的背景，保持文字对比度。
- 侧栏只显示任务状态和定时信息。仍可在偏好设置中刷新 API 额度，限流保护继续生效。

## 下载目录与迁移

新安装默认使用 `Downloads/平台/软件名`，例如 `Downloads/Android/Kazumi`。也可选择 `Downloads/软件名/平台` 或 `Downloads/平台` 集中存放。旧配置升级保留原规则，独立目录和明确选择不分平台的仓库继续按原设置保存。

在偏好设置的「下载与存储」中选择新结构，点击「预览并迁移安装包」，核对路径后确认。该按钮仅保存根目录与目录结构。迁移包括当前规则路径下经 SHA-256 验证的已登记安装包和扫描识别的文件。未登记的文件、个人文件及独立目录中的内容不会随全局结构移动。

同目录同扩展名的相同内容会复用，同名不同内容会自动编号。先复制并核验，再一次性提交配置和索引，最后清理原件与空目录。提交前失败会撤销本次复制，提交后无法清理的原件会保留并提示。迁移期间需预留副本空间。

## 下载引擎

默认使用独立的 aria2 1.37.0 下载发行附件，支持分段、暂停、断点续传、限速和失败回退。偏好设置中可切换 HttpClient、调整连接数、检查更新、选择外部引擎或恢复内置版本。外部引擎路径仅保存在本机。切换引擎可能需要从头下载未完成的文件，已有下载记录继续用于去重。

请完整解压绿色包。Engines/aria2 包含 GPL 许可、对应源码 Source.zip、依赖源码及构建说明。再分发请保留完整目录。 [许可和构建说明](docs/aria2.md)

## 开始使用

1. 在 [Releases](https://github.com/sadinrain/ReleaseDesk/releases) 下载名称以 `win-x64.zip` 结尾的文件，解压到有写入权限的固定位置。Windows 10 / 11 x64 无需另装 .NET。
2. 运行 `ReleaseDesk.exe`，打开「偏好设置」，选择根目录和每日时间。例如 `08:00,18:30`。保存时会按勾选项注册当前用户的计划任务和登录启动。
3. 在「软件管理」添加 `owner/repo`，按回车识别平台，预览文件名并确认架构。也可以批量导入，每行一个仓库。
4. 点击「检查全部」。开启自动下载时，程序会下载符合条件的新版本。关闭窗口会最小化到系统托盘，右击托盘图标可完全退出。

默认下载位置为程序旁的 `Downloads/平台/软件名`。公开仓库不需要 Token。首次匹配建议检查文件名，特别是同时发布安装版、便携版和命令行版的项目。

## 常见任务

| 想做什么 | 操作 |
| --- | --- |
| 只下载特定安装包 | 编辑仓库，选择平台、CPU 架构和包类型，可设置关键词、后缀或正则表达式 |
| 让软件跟着移动硬盘走 | 全局目录选「随程序移动」，或使用相对路径。独立目录支持 `%DOWNLOADS%` 等变量 |
| 换电脑并保留记录 | 在偏好设置创建迁移包，按需包含安装包和加密 Token。在新电脑上选择「从迁移包恢复」 |
| 识别已有文件 | 使用「扫描本地文件」，按大小及 SHA-256 匹配。遇到限流时可选仅离线扫描 |
| 清理重复安装包 | 扫描同目录及独立目录与全局目录之间的重复内容，勾选并确认后移入回收站 |
| 减少 GitHub API 请求 | 普通检查复用 10 分钟缓存，支持 ETag。偏好设置可查看额度和恢复时间 |

![使用示例数据生成的更新记录](docs/history.png)

## 更新与数据安全

- 本机升级前从托盘退出。保留 `Data` 和下载目录，只替换原目录的 EXE。旧版用户可在偏好设置选择「使用官方更新源」并保存。
- 新配置使用 `sadinrain/ReleaseDesk` 和[内置公钥](src/UpdatePublicKey.txt)。程序只会在验证新版 EXE 的 RSA 签名后执行自身更新。清空应用更新仓库可关闭。第三方安装包不会自动执行。
- 签名文件 `ReleaseDesk.exe.sig` 采用 RSA PKCS#1 v1.5 / SHA-256，用于应用内验签，与 Windows Authenticode 证书签名用途不同。
- 可选的 GitHub Token 由当前 Windows 用户加密保存。迁移包中只有 Token 会用密码加密，路径、配置和日志仍可读。请勿公开迁移包、个人数据库或敏感日志。
- 发布者未提供哈希值且没有可信历史时，可能需要下载一次再比对内容。文件完整性校验不能保证第三方程序安全。请仅使用可信来源。

## 验证下载

从同一版本的 Release 下载 SHA256SUMS.txt，使用 PowerShell 计算 ZIP 哈希并核对。

```powershell
Get-FileHash .\ReleaseDesk-1.2.2-win-x64.zip -Algorithm SHA256
```

若已取得可信的本仓库源码，将独立 EXE 和对应的 .sig 一起放在 dist 目录，然后在仓库根目录执行 `./scripts/verify.ps1` 核验签名。

## 开发与发布

在 Windows 上安装 .NET SDK 10.0.405（见 global.json） 和 PowerShell 7，然后运行：

```powershell
./scripts/package.ps1
```

绿色版输出到 dist。依赖锁定在 [packages.lock.json](src/packages.lock.json)。[维护指南](docs/maintenance.md)说明测试、签名和标签发布流程。

## 使用授权

此仓库暂未为 ReleaseDesk 原创代码和资源授予通用开源许可。第三方组件各自的条款见 [THIRD-PARTY.md](THIRD-PARTY.md)。
