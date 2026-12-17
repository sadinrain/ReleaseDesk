# 项目速查

[ReleaseDesk](https://github.com/sadinrain/ReleaseDesk) 是 Windows x64 绿色桌面程序。它按仓库和平台选择 GitHub Release 资产，支持手动或定时下载。项目为 .NET 10 WPF，界面和业务分别由 `Desk`、`Engine` 的多个 partial 文件组成。以下路径相对于 `src/`。

| 要改的功能 | 优先查看 |
| --- | --- |
| 入口、单实例、系统计划任务 | `SystemTasks.cs`、`Desk.cs` |
| 软件管理、下载任务、更新记录 | `Workspace.cs` 共用布局，`Library.cs`、`TaskPage.cs`、`HistoryPage.cs` 分页 |
| 对话框、选包、主题 | `Dialogs.cs`、`ChoosePackages.cs`、`Appearance.cs` |
| 偏好设置 | `Preferences.cs`、`PreferenceStorage.cs`、`PreferenceActions.cs`、`PreferenceStyles.xaml`、`EngineSettings.cs` |
| 仓库配置、持久化、请求和缓存 | `Core.cs` 的 Config、Repo、Store，`Api.cs` |
| 任务调度、引擎和回退 | `DownloadQueue.cs`、`Engines.cs`、`AriaSession.cs` |
| 保存位置、目录模式、迁移 | `Paths.cs`、`Locations.cs`、`Layouts.cs` |
| 下载记录、重复文件和清理 | `Index.cs`、`CrossDirectory.cs`、`Maintenance.cs` |
| 迁移包、软件自更新 | `Bundle.cs`、`PortableDialog.cs`、`Official.cs`、`UpdatePublicKey.txt` |

## 维护时最容易影响用户的地方

- 程序根目录参与实例标识和计划任务命名。版本看 `ReleaseDesk.csproj` 和 EXE 文件版本，旧目录名可能仍在使用。默认沿用原路径。
- `Data/desk.db` 的 `kv` 保存配置、文件索引、日志及其他状态。令牌由 Windows DPAPI 保护。跨设备使用迁移功能，保留 v1.1.3 迁移包兼容性。
- 核对下载从 `Snapshot` 或 `Fetch` 开始，再看 `Match` 和 `Current`。全局目录、仓库独立目录、历史路径和目录模式会影响命中。核对使用 `inspectOnly: true`，未命中先区分新版本、规则变动、路径问题和文件缺失。
- 默认引擎为 aria2，备用引擎为 HttpClient。调整内置引擎时同步核对 [GPL 分发说明](docs/aria2.md)、`scripts/aria2_sources.py` 中的摘要、对应源码和许可。
- 原创代码的授权状态见 [README](README.md)。构建与测试入口见 [RELEASE.md](RELEASE.md)，当前进度见 [HANDOFF.md](HANDOFF.md)。
