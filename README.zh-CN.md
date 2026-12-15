# DiscoLingua

《极乐迪斯科：最终剪辑版》双语学习模组，面向 Windows x64 IL2CPP 版本。

词典提示框右上角提供镂空复制按钮，仅复制选中的原文，不包含释义和音标。

## 安装

准备合法安装的游戏和 Python 3.12 或更新版本，关闭游戏。下载 Releases 中的 DiscoLingua-win-x64.zip 并解压，在解压目录打开 PowerShell，运行：

    powershell -ExecutionPolicy Bypass -File .\install.ps1 -GamePath "D:\Games\DiscoElysium"

请将路径换成自己的游戏安装目录。安装器会读取本机游戏资源，生成语言数据，下载固定版本的 BepInEx 和 ECDICT Ultimate，精简词库，并安装插件。首次启动游戏时 BepInEx 会生成互操作程序集，可能需要联网。发布包不要求 .NET SDK。

打开游戏语言设置，选择不同的主语言和第二语言。英文单词支持离线查词；有原版语音的台词支持重放。

如已有原始依赖，可通过 -BepInExZip、-DictionaryDb 或 -DictionaryZip 参数复用。旧版 DiscoLingua 文件会保存在 .install-cache 下的备份中。

## 额外下载与空间需求

安装前需自行安装 [64 位 Python 3.12 或更新版本](https://www.python.org/downloads/windows/)，并确认终端中的 python 命令可用。游戏需提前安装，系统还需具备 Windows PowerShell 和 curl.exe。

| 自动下载的依赖 | 下载大小 |
| --- | ---: |
| [BepInEx IL2CPP x64 build 793](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) | 34.3 MB |
| [ECDICT Ultimate SQLite 1.0.0](https://github.com/skywind3000/ECDICT-ultimate/releases/download/1.0.0/ecdict-ultimate-sqlite.zip) | 297.2 MB |
| [UnityPy 1.25.2](https://pypi.org/project/UnityPy/1.25.2/) 及依赖包 | 随 Python 版本变化 |
| [Unity 基础程序集](https://unity.bepinex.dev/libraries/2020.3.12.zip)，首次启动时下载 | 实测版本 1.45 MB |

三项固定大小的下载合计约 333 MB，不含 Python 本体及 Python 依赖包。建议额外预留至少 3 GB 磁盘空间，用于解压、生成数据和安装缓存；升级保留备份时需要更多空间。实测安装后的 BepInEx、随附运行时和插件数据合计约 551 MB，其中精简词库约 243 MB，13 种语言文件约 143 MB。语言文件由本机游戏资源生成，无需下载。

已有依赖可复用。若自动下载失败，可通过表中链接下载原始压缩包，传入 -BepInExZip 和 -DictionaryZip 指定本地文件（已解压的 SQLite 词库使用 -DictionaryDb）。Python 依赖及 Unity 基础程序集仍可能需要联网。普通玩家无需另行安装 .NET SDK 或运行时。

## 卸载

关闭游戏，删除 BepInEx/plugins 中的 DiscoLingua.dll、DiscoLingua.languages 和 DiscoLingua.dictionary。若还有其他模组使用 BepInEx，请保留框架。

## 注意事项

目前验证的是 Windows Epic Games 版与 BepInEx 6.0.0-be.793。其他平台或游戏版本未完成兼容验证。游戏资源和词库数据均由用户本机准备，不随发布包分发。项目尚未选定开源许可证。

当前版本为 0.4.36 预发布版；检定结果语音重放及新版技能名称显示策略仍需要专项游戏内回归测试。
