# PCL-CE-SKY（Windows）

主播「天真SkyerNovie」与群友自用的特供版本。基于 PCL CE 开源代码整理，只保留 Windows 平台实现，源码公开在 GitHub。

- 仓库：`https://github.com/skyernovie/PCL-CE-SKY`
- 启动器介绍页：`https://bomod.cn/pclsky`
- 更新检查：`https://bomod.cn/pclsky/latest.json`（设计见 [更新检查设计](更新检查设计.md)）
- 主播网站：`https://skyernovie.cn/`
- 运行平台：仅 Windows（x64 / ARM64）
- 运行环境：[.NET 10 桌面运行时](https://get.dot.net/10)
- 问题反馈：把日志发送到 `zhcool520@qq.com`

## 这个版本是什么

- 它是主播「天真SkyerNovie」与群友自己用的特供版，基于 PCL CE 整理，与个人版同源但**代码独立维护**，不与人版共享编译产物。
- 启动器在界面、窗口标题与产品信息中显示为 **PCL-CE-SKY**，发布后成品 exe 也叫 `PCL-CE-SKY.exe`（程序集名仍是 `PCL.Launcher`，由发布脚本改名）。
- 版本定位是自用：不对外发布、不做功能承诺，作者不会开发新功能。
- 启动器自身的在线更新已关闭，也不支持自动替换：只在「软件更新」页做一次最简检查，有新版本会引导到 GitHub Releases 手动下载并替换文件。
- 联机已恢复（IPv6 直连 + EasyTier 大厅 + 樱花映射入口），位于标题栏「联机」页。

## 关于页展示的内容

「设置 → 软件信息」中依次展示：

1. 维护者 BOMOD 的头像与作者信息
2. 启动器介绍页 `https://bomod.cn/pclsky`（可点击打开，介绍本版的用途与来源）
3. 主播「天真SkyerNovie」的头像、主播网站 `https://skyernovie.cn/`
4. 当前版本号与 GitHub 仓库入口 `https://github.com/skyernovie/PCL-CE-SKY`

## 代码结构

解决方案为 `PCL Community Edition.slnx`，按「核心库 → 业务层 → 界面层」分层：

| 项目 | 作用 |
| --- | --- |
| `PCL.Core` | 与 UI 无关的核心库：配置、日志、网络、下载器、Minecraft 版本解析、Java 扫描、整合包处理 |
| `PCL.Core.UI` | Avalonia 适配层：主题、通知、对话框、剪贴板、动画、媒体 |
| `PCL.Core.SourceGenerators` | 源码生成器 |
| `PCL.Launcher.Core` | 业务逻辑：实例管理、安装流水线、启动流程、崩溃分析、本地资源处理 |
| `PCL.Launcher` | Avalonia 界面层：`Views` / `ViewModels` / `Composition` |
| `PCL.Platform` | 平台原生实现，仅保留 `Windows/` 与 `Shared/` |
| `PCL.Localization` | 语言资源（`Languages/*.axaml`） |
| `PCL.Core.Test` | 基于 MSTest 的单元测试 |
| `PCL.Docs` | 本版本的档案：变更记录、AI 方针、技术规范、环境配置 |

## 构建与发布

需要 .NET SDK 11（`LangVersion` 15，目标框架 `net10.0`）。

```powershell
# 构建
dotnet build "PCL Community Edition.slnx" -c Debug

# 单文件发布并改名（推荐，一条命令搞定）
powershell -ExecutionPolicy Bypass -File .\发布.ps1
```

`发布.ps1` 会执行 Release 构建 + 单文件发布，然后把产物命名为 **`PCL-CE-SKY.exe`** 放进 `PCL-CE-SKY 编译成品（Windows 版）`，并在**同一目录**生成 **`发布填写表单.md`**（与 exe 同级，方便对照文件大小与哈希）。

**发布规则（每次构建都必须遵守）**

1. 对外产物一律用 `发布.ps1` 生成单文件 `PCL-CE-SKY.exe`，不允许一堆 `dll` 的目录。
2. 每次脚本运行后，必须把 `发布填写表单.md` 里的「更新日志」补完，再按表单填 `https://bomod.cn/admin/` 后台。
3. 表单里的 `versionCode` 是「代码内版本 + 1」，严禁回退。
4. 表单里的 `sha256` 必须与后台算出的值一致，否则客户端会拦下更新包。
5. 只填特供版面板（`pclsky`），不要填到个人版面板；两版数据独立。
6. 表单是自动生成物，不要手工改路径与哈希；改了代码就重新跑一次脚本再填后台。

程序集名仍是 `PCL.Launcher`（界面资源用 `avares://PCL.Launcher/` 定位，不能改），因此**只在发布阶段改文件名**。手工发布时用：

```powershell
dotnet publish PCL.Launcher/PCL.Launcher.csproj -c Release -r win-x64 -p:Platform=x64 `
  --no-self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o "PCL-CE-SKY 编译成品（Windows 版）"
```

输出目录里应当只有一个启动器 exe（外加 `LICENSE`、`LICENCE.PCL.Launcher.Core`），出现大量 `dll` 说明单文件参数没生效；手工发布后记得把 `PCL.Launcher.exe` 改名为 `PCL-CE-SKY.exe`。

## 许可证

- `PCL.Launcher/` 与 `PCL.Launcher.Core/` 使用仓库内附的自定义许可证（见 [LICENCE](PCL.Launcher.Core/LICENCE)）
- 其余目录使用 [Apache License 2.0](LICENSE)

## 版权声明

本版本基于 **PCL 社区版（PCL CE）** 整理，遵循其许可证与相关规定。本版只通过 `https://github.com/skyernovie/PCL-CE-SKY` 发布；**如果你在其他地方看到本版本，那一定是未经授权的泄露，与本项目无关。**

本项目基于 PCL 及 PCL CE 的开源代码整理，非 Minecraft 官方产品，与 Mojang、Microsoft 无关联。版权、许可与法律信息请查看原始项目：`https://github.com/Meloong-Git/PCL`、`https://github.com/PCL-Community/PCL-CE`。
