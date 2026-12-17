# ReleaseDesk 交接速览

**快照日期为 2026-12-17**。实际版本和改动以 `python scripts/maintain.py status` 及本次用户任务为准。

- 上次正式版为 [v1.4.0](https://github.com/sadinrain/ReleaseDesk/releases/tag/v1.4.0)，基线提交 `c9e61e9`。软件管理、下载任务、更新记录三页已完成改版。
- 本次维护提交包含四份文档和 [维护脚本](scripts/maintain.py)，应用版本不变。推送到 main 会运行 [Windows 工作流](https://github.com/sadinrain/ReleaseDesk/actions/workflows/windows.yml) 中的 `check`，不会发布新版本。
- 云端构建加入 aria2 归档缓存。上游超时时，从已核验的 v1.4.0 绿色包恢复缺失源码。排查时在构建日志搜索 `aria2:`，详见[依赖下载说明](RELEASE.md#aria2-依赖下载)。
- 已通过脚本自检、绿色包七组测试及 v1.4.0 正式资产离线核验。临时目录已演练从 v1.3.1 升到 v1.4.0，配置、索引和示例安装包保留。自动发布脚本的推送步骤仅做模拟验证。
- 本机曾用缓存核对，已匹配全部选中资产，无重复候选。此结论只对应当时的本地数据。升级时按实际 EXE 路径定位，保留在用目录，切勿按目录名选择最高版本。

## 新对话

先看 [AGENTS.md](AGENTS.md)。只在定位模块时看 [PROJECT.md](PROJECT.md)，测试、发布、升级和核对命令见 [RELEASE.md](RELEASE.md)。没有待自动执行的发布或清理任务。

```text
继续维护 ReleaseDesk，默认 GPT-6.3 Astra 轻度，单代理。先读 AGENTS.md 和 HANDOFF.md，运行 python scripts/maintain.py status。按需查项目和发布文档，只看相关代码，保留现有改动、配置和下载记录。按本次授权决定是否推送、发布、升级或清理。简报结果、测试和遗留问题。
本次任务为【填写需求】。
```
