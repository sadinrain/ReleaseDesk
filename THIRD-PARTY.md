# 随包分发的第三方组件

下列许可仅覆盖相应的依赖组件。完整文本见 licenses 目录。

| 组件 | 许可 | 来源 |
| --- | --- | --- |
| .NET Runtime、Windows Desktop Runtime 和 WPF | MIT，另含第三方声明 | https://github.com/dotnet/runtime 和 https://github.com/dotnet/wpf |
| Microsoft.Data.Sqlite | MIT | https://github.com/dotnet/efcore |
| WPF UI、WPF UI Abstractions | MIT，另含第三方声明 | https://github.com/lepoco/wpfui |
| SQLitePCLRaw 和原生打包组件 | Apache-2.0 | https://github.com/ericsink/SQLitePCL.raw |
| SQLite | Public Domain | https://sqlite.org/copyright.html |

依赖版本及内容哈希见 src/packages.lock.json。应用运行时由用户选择下载的安装包按各自发布者的条款使用。

独立程序 aria2 1.37.0 依据 GPL-2.0-or-later 分发。详见绿色包 Engines/aria2 下的 COPYING、Source.zip 和构建说明，以及 https://github.com/sadinrain/ReleaseDesk/blob/v1.2.0/docs/aria2.md 。
