# 维护指南

## 验证

使用 Windows x64、.NET 10 SDK 及 PowerShell 7。运行 ./scripts/package.ps1 后，可在单独的测试目录运行 EXE。

| 参数 | 范围 |
| --- | --- |
| --test-workspace | 三页深浅主题和窄窗口、模拟发布选包、真实回环 HTTP 队列、按包重试和重复检查 |
| --test-settings | 偏好设置、草稿、主题和输入验证 |
| --test-api | 模拟限流、缓存、断网和额度恢复 |
| --test-portable | 临时数据、测试凭据、路径迁移和损坏回滚 |
| --test-locations | 路径、冲突保护和数据库 |
| --screenshots | 用示例数据生成 preview 截图 |

上述命令在临时目录创建隔离数据，在程序旁写入结果。另有两个手工集成测试。--test-index 会把一个临时样本文件放入回收站。--test 会联网下载 LocalSend，并创建后移除一个临时计划任务。

## 发布

1. 更新 src/ReleaseDesk.csproj 中的 Version 和 CHANGELOG.md，推送到 main。先确认 Windows 工作流通过。
2. 签名公钥在 src/UpdatePublicKey.txt。仅维护者可管理仓库的 Actions Secret **RELEASE_SIGNING_KEY**，其格式为 Base64 编码的 PKCS#8 RSA 私钥。妥善保存独立的密钥备份。切勿将私钥写进仓库、命令行参数或日志。
3. 在可信提交创建并推送与版本号一致的 vX.Y.Z 标签。标签推送会触发测试、打包、签名、验签和发布。签名只在原仓库的发布任务中使用。不要给不可信的协作者分配写入工作流或创建发布标签的权限。
4. 检查 Release 中的 ZIP、EXE、签名和 SHA256SUMS.txt。若发布步骤失败，先检查工作流日志和已有草稿，避免覆盖已公开版本。

应用更新仅接受版本号更高且签名通过的程序。维护者应保护工作流和发布密钥。切换公钥时需先安排受旧版信任的升级路径。
若已有版本标签但首次上传中断，可在 main 的 Windows 工作流手动填写 release_tag。工作流必须验证标签与当前发布源码一致，只会更新草稿，拒绝覆盖已公开的版本。
打包还需要 Python 3.11+ 和网络。scripts/aria2.py 会验证上游二进制和所有源码归档的 SHA-256。升级引擎须同步更新对应源码、许可、固定摘要和测试。解压后运行 ReleaseDesk.exe --test-engines 可测试双引擎，追加 --live-github 可验证真实下载。
