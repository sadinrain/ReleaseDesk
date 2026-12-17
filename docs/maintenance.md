# 维护附录

常用测试、打包、发布、升级和只读核对步骤见 [RELEASE.md](../RELEASE.md)。新增模块的入口见 [PROJECT.md](../PROJECT.md)。

## 可选手动测试

仅在独立解压的测试副本中使用以下 EXE 参数。程序会在旁边写入结果。

- `--screenshots` 用示例数据生成 preview 截图。
- `--test` 联网下载 LocalSend，并创建后移除临时计划任务。
- `--test-engines --live-github` 验证真实下载，需网络。普通 `check` 包含常规双引擎测试。

## 维护签名和发布

- 签名公钥位于 `src/UpdatePublicKey.txt`。仅维护者可管理仓库 Actions Secret `RELEASE_SIGNING_KEY`，其格式为 Base64 编码的 PKCS#8 RSA 私钥。独立保管加密备份。私钥不得写入仓库、命令行参数或日志。
- 限制工作流写入和创建发布标签的权限。应用只接受版本更高且签名有效的更新。切换公钥前先安排受旧版信任的升级路径。
- 已有标签但首次上传中断时，先检查工作流及草稿。确需恢复可在 main 的 Windows 工作流手动填写 `release_tag`。工作流核对标签和当前发布源码，只更新草稿，拒绝覆盖已公开版本。
- 升级 aria2 时同步核对上游二进制、对应源码、许可、固定摘要及测试。详见 [aria2 分发说明](aria2.md)。
