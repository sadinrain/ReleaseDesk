# ReleaseDesk 交接速览

**快照日期为 2026-12-23**。实际版本和改动以 `python scripts/maintain.py status` 及本次用户任务为准。

- v1.4.3 历史包修复见 [Retention.cs](src/Retention.cs)。旧版成功日志缺少最终路径，扫描或去重后的外部副本默认受保护。软件管理 → 更多操作 → 管理历史安装包可逐项确认，立即仅对勾选项应用保留设置，后续下载自动管理。要求成功记录、资产摘要、当前目录及文件内容匹配；跳过和失败原因见更新记录。已通过 `python scripts/maintain.py check` 七组测试。发布状态以 GitHub Releases 为准。
- [v1.4.2](https://github.com/sadinrain/ReleaseDesk/releases/tag/v1.4.2) 已正式发布，下载后清理修复：当前发布的匹配安装包从详情页、任务重试或更新记录重试下载时保留清理资格；所有匹配文件完成 SHA-256 核验后按平台执行保留版本数策略，兼顾前一轮已完成的平台。外部文件、共享路径及内容已修改的文件仍受保护。本地完整七组及云端测试、签名验签均通过；本机已原位升级并重启，从已安装 EXE 复验 `workspace locations` 通过。
- [v1.4.1](https://github.com/sadinrain/ReleaseDesk/releases/tag/v1.4.1) 为主题修复版。发布状态以 GitHub Releases 为准，正式资产可用 `python scripts/maintain.py verify v1.4.1` 离线核验。
- 切换时仅替换主题资源，保留 Windows 原生标题栏。隔离窗口实测浅→深→浅，标题和底色正常，未升级本机程序。新增回归检查在修复前失败，修复后通过 `python scripts/maintain.py test api settings workspace`。
- 云端构建加入 aria2 归档缓存。上游超时时，从已核验的 v1.4.0 绿色包恢复缺失源码。排查时在构建日志搜索 `aria2:`，详见[依赖下载说明](RELEASE.md#aria2-依赖下载)。
- 已通过脚本自检、绿色包七组测试及 v1.4.0 正式资产离线核验。临时目录已演练从 v1.3.1 升到 v1.4.0，配置、索引和示例安装包保留。自动发布脚本的推送步骤仅做模拟验证。
- 升级按实际 EXE 路径定位，保留在用目录，切勿按目录名选择最高版本。

## 新对话

先看 [AGENTS.md](AGENTS.md)。只在定位模块时看 [PROJECT.md](PROJECT.md)，测试、发布、升级和核对命令见 [RELEASE.md](RELEASE.md)。没有待自动执行的发布或清理任务。

```text
继续维护 ReleaseDesk，默认 GPT-6.3 Astra 轻度，单代理。先读 AGENTS.md 和 HANDOFF.md，运行 python scripts/maintain.py status。按需查项目和发布文档，只看相关代码，保留现有改动、配置和下载记录。按本次授权决定是否推送、发布、升级或清理。简报结果、测试和遗留问题。
本次任务为【填写需求】。
```
