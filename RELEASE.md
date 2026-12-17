# 维护、发布与本机升级

在仓库根目录使用 Windows x64、PowerShell 7、Python 3.11+、Git 与 [global.json](global.json) 指定的 .NET SDK（当前为 10.0.405）。脚本优先复用同级 `ReleaseDesk/.sdk` 中匹配的 SDK。首次还原依赖和取得 aria2 归档需要联网。访问 GitHub 发布功能另需已登录的 GitHub CLI（`gh`）。

## 本地验证

| 任务 | PowerShell 命令 |
| --- | --- |
| 查看版本、提交和改动 | `python scripts/maintain.py status` |
| 锁定依赖并编译 | `python scripts/maintain.py build` |
| 仅测试相关模块，可选多组 | `python scripts/maintain.py test workspace settings` |
| 只运行维护脚本自检 | `python scripts/test_maintenance.py` |
| 构建并核验本地绿色包 | `python scripts/maintain.py package` |
| 自检、打包、解压核验、全部七组应用测试 | `python scripts/maintain.py check` |

本地未签名产物在 `dist/local/`。`check` 与 Windows 工作流共用同一入口。每组要求进程正常退出且新生成的 `test.txt` 首行为 `OK`。测试不需要在用数据库。

### aria2 依赖下载

本地和 GitHub Actions 都会逐个校验 `artifacts/aria/` 中的归档。云端缓存键包含 `scripts/aria2_sources.py` 的摘要。日志中搜索 `aria2:` 可查看缓存命中数、失败文件名和备用来源的恢复结果。

- 缓存未命中时先访问上游。源码下载失败会从固定的 v1.4.0 绿色包中读取 `Source.zip`。脚本先核对整包 SHA-256，再逐个核对缺失的源码归档。程序二进制包仅从 aria2 官方渠道取得。
- 仍缺失的文件会重试上游。所有途径都无法取得匹配的文件时停止构建。临时下载不会当作有效缓存。
- 更换引擎或依赖时，核对上游地址、摘要和备用包对应的源码。备用包只有在包含目标源码且摘要一致时才能恢复该文件。无需为了更新缓存而发布版本。

### 测试组

| 组名 | 重点 |
| --- | --- |
| `workspace` | 三页主题、窄窗口、选包、回环 HTTP 队列、重试和防重复 |
| `settings` | 偏好设置、草稿、主题和输入校验 |
| `api` | 限流、缓存、断网和恢复 |
| `portable` | 测试凭据、迁移和损坏回滚 |
| `locations` | 路径、冲突保护和数据库 |
| `index` | 索引与重复处理，会将临时样本移入回收站 |
| `engines` | aria2 和 HttpClient |

额外的手动测试见 [维护附录](docs/maintenance.md)。发布和升级相互独立。下面的 `vX.Y.Z` 均需换成目标版本，`$app` 应指向在用 EXE 所在目录。每一步检查退出码，失败先排查。

## 发布到 GitHub

1. 核对 `src/ReleaseDesk.csproj` 中的 Version、`CHANGELOG.md` 和 `docs/vX.Y.Z.md`。审核本次改动并提交。脚本不会代为暂存或提交。
2. `python scripts/maintain.py publish vX.Y.Z` 仅执行本地预检。要求干净的 main 分支、正确的 origin、匹配且递增的版本、未占用的本地标签和版本说明。
3. 获得发布授权后运行 `python scripts/maintain.py publish vX.Y.Z --apply`。脚本核对登录和远端标签，执行 `check`，再次核对提交，再原子推送 main 和标签到 `sadinrain/ReleaseDesk`。无需提前再跑一遍相同的完整测试。
4. [Windows 工作流](.github/workflows/windows.yml) 重新构建、测试、签名、验签并发布。脚本每 45 秒检查一次，约 20 分钟后超时。推送后若中断，先查远端标签、工作流和草稿，避免重推或覆盖。仅需补取成品时使用 `fetch`。

`python scripts/maintain.py fetch vX.Y.Z` 取得正式版并比对 GitHub 摘要，保存在 `artifacts/maintenance/releases/vX.Y.Z/`。已有目录会重新核验。`python scripts/maintain.py verify vX.Y.Z` 可离线复核，另存的资产可用 `--assets <目录>` 指定。

应有版本 ZIP、`ReleaseDesk.exe`、`ReleaseDesk.exe.sig`、`SHA256SUMS.txt`。核对摘要、EXE 的分离签名与版本、压缩包路径和内容、内外 EXE 一致性，以及内置引擎、许可和对应源码。仅用核验通过的正式包升级。密钥管理和补发流程见[维护附录](docs/maintenance.md)。

## 在原目录升级

先核实在用进程路径和 EXE 版本，目录名可能保留旧版本号。路径应包含 `ReleaseDesk.exe` 和 `Data/desk.db`，使用原 Windows 账户。

```powershell
$app = 'D:\示例\ReleaseDesk'
python scripts/maintain.py upgrade vX.Y.Z --install $app
```

默认只验证包和版本并预演。`upgrade` 支持与 `verify` 相同的 `--assets` 参数。若只想备份，先从托盘退出程序，再运行 `python scripts/maintain.py backup --install $app`。

获准升级且程序已退出后运行 `python scripts/maintain.py upgrade vX.Y.Z --install $app --apply`。脚本拒绝同版和降级，检测运行实例和待处理的更新，自动备份到 `Backup/pre-时间-随机串`，校验文件和数据库，再逐个替换程序文件，最后替换 EXE。保留原 Data 和下载目录，核对数据库键值。备份含私人数据，请妥善保管，下载库需另行备份。

替换出错会尝试回滚。断电或回滚失败时保持程序关闭，先保存现场，再从同一次已核验备份恢复程序文件。恢复 Data 前单独核实是否存在较新的记录。成功后按需从原路径启动，脚本不会代为重启。

## 只读核对重复下载

```powershell
python scripts/maintain.py audit --install $app
python scripts/maintain.py audit --install $app --online 2
```

默认以当前源码匹配数据库的内存副本和本地缓存，统计同目录及跨目录重复候选。`--online 1` 或 `--online 2` 额外读取最新 GitHub 发布元数据，不下载安装包，不改真实索引，不执行清理。联网时各轮结果共同决定退出码，缓存只作参考。`--details` 会显示本地文件名和路径，仅在需要定位问题时使用。

| 退出码 | 含义及处理 |
| --- | --- |
| 0 | 所检查范围内无未判定仓库、重复候选或启用项待下载 |
| 1 | 工具运行失败，查看错误 |
| 2 | 启用项未命中，先确认是否真的有新版 |
| 3 | 存在重复候选，先核实保留位置和内容 |
| 4 | 无法判定，检查缓存、匹配规则、账户凭据或网络 |

停用项未命中单独统计。缓存核对无法保证远端没有新版本。若多种情况并存，以逐项输出为准。
