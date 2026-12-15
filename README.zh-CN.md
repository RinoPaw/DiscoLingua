# DiscoLingua

《极乐迪斯科：最终剪辑版》双语学习模组，面向 Windows x64 IL2CPP 版本。

## 安装

准备合法安装的游戏和 Python 3.12 或更新版本，关闭游戏。下载 Releases 中的 DiscoLingua-win-x64.zip 并解压，在解压目录打开 PowerShell，运行：

    powershell -ExecutionPolicy Bypass -File .\install.ps1 -GamePath "D:\Games\DiscoElysium"

请将路径换成自己的游戏安装目录。安装器会读取本机游戏资源，生成语言数据，下载固定版本的 BepInEx 和 ECDICT Ultimate，精简词库，并安装插件。首次启动游戏时 BepInEx 会生成互操作程序集，可能需要联网。发布包不要求 .NET SDK。

打开游戏语言设置，选择不同的主语言和第二语言。英文单词支持离线查词；有原版语音的台词支持重放。

如已有原始依赖，可通过 -BepInExZip、-DictionaryDb 或 -DictionaryZip 参数复用。旧版 DiscoLingua 文件会保存在 .install-cache 下的备份中。

## 卸载

关闭游戏，删除 BepInEx/plugins 中的 DiscoLingua.dll、DiscoLingua.languages 和 DiscoLingua.dictionary。若还有其他模组使用 BepInEx，请保留框架。

## 注意事项

目前验证的是 Windows Epic Games 版与 BepInEx 6.0.0-be.793。其他平台或游戏版本未完成兼容验证。游戏资源和词库数据均由用户本机准备，不随发布包分发。项目尚未选定开源许可证。

当前版本为 0.4.34 预发布版；检定结果语音重放及新版技能名称显示策略仍需要专项游戏内回归测试。
