# 开发环境配置

本文说明从准备环境到把改动推送到 `origin` 的完整流程。本仓库是 BOMOD 个人维护的分支，工作流只有一条：克隆本仓库、在 `dev` 分支（或其衍生分支）上开发、自查、提交、推送到 `origin`。

按本文配置完成后，你应当能在本地构建、调试、运行并通过测试。

## 一、开始之前

先确认这次改动的类型：

- 只改文档或少量文本：了解基本 Git 流程即可；
- 改业务逻辑、界面行为、核心库或源生成器：必须完成本地构建，并在提交前运行相关测试。

开发过程中请遵守 [guidelines.md](./guidelines.md) 与 [ai-policy.md](./ai-policy.md)。

## 二、环境依赖

| 类型 | 要求 |
| --- | --- |
| 操作系统 | Windows 10 或 Windows 11（x64 / ARM64） |
| 版本控制工具 | Git；如需提交签名，另需 SSH 或 GPG |
| .NET SDK | **.NET SDK 11**（本机验证版本 11.0.100） |
| 运行时 | .NET 10 桌面运行时（目标框架 `net10.0`） |
| IDE | JetBrains Rider 2025.3.2 或更高，或 Visual Studio 2026 或更高（也可以只用命令行构建） |

版本说明：

- 目标框架是 `net10.0`，`LangVersion` 为 `15.0`，因此必须用 SDK 11 构建，SDK 10 或更早版本无法编译。
- 运行程序需要 .NET 10 桌面运行时；版本过低会启动失败。
- 网络需要能访问 GitHub 与 NuGet Gallery。拉取依赖失败时，优先排查网络，或改用国内 NuGet 镜像。

## 三、安装 SDK 与开发工具

最简单的方式是通过 Visual Studio Installer 安装桌面开发工具链：

1. 下载 Visual Studio 安装工具（Community 版）或 Visual Studio Build Tools（不装 IDE 时使用）；
2. 运行安装包，等待 Visual Studio Installer 完成初始化；
3. 在负载列表中选择 **.NET 桌面开发**，点击安装。

安装完成后，可在新的终端窗口确认版本：

```text
dotnet --version
```

输出应以 `11.` 开头。若仍显示旧版本，检查 `PATH` 中是否存在多个 SDK，或使用 `dotnet --list-sdks` 查看已安装列表。

推荐把 IDE 界面语言设为英文，便于对照本文与实际菜单项。

## 四、配置 Git

安装 Git 后先配置身份：

```text
git config --global user.email 你的邮箱
git config --global user.name 你的名字
```

- `user.name` 建议与 GitHub 用户名 `BOMODCN` 保持一致，方便对照提交来源；
- `user.email` 应使用 GitHub 账户中已验证的邮箱，否则签名校验或身份识别可能失败。

如果命令行推送被 GitHub 拒绝，检查 GitHub 邮箱设置中的“Block command line pushes that expose my email”是否已取消勾选。

### 可选：提交签名

签名不是本分支的强制要求。若希望提交显示为 `Verified`，可以配置 SSH 签名：

```text
ssh-keygen -t ed25519 -C "你的邮箱"
git config --global gpg.format ssh
git config --global user.signingkey "C:\Users\用户名\.ssh\id_ed25519.pub"
git config --global commit.gpgsign true
```

`user.signingkey` 填公钥文件（扩展名为 `.pub`，不是私钥）的绝对路径。随后把公钥内容添加到 GitHub 的 SSH and GPG keys 页面，类型选择 `Signing Key`。若跳过 `commit.gpgsign`，提交时需要手动加 `-S` 参数。

## 五、克隆仓库

建议先建一个专门存放代码的目录，例如 `C:\Projects`，然后克隆：

```text
git clone https://github.com/BOMODCN/PCL-CE.git
cd PCL-CE
```

默认开发分支是 `dev`。若当前不在该分支，切换并拉取最新代码：

```text
git checkout dev
git pull origin dev
```

需要跟踪上游时可以添加远端，但不要把上游分支直接混入 `dev`：

```text
git remote add upstream https://github.com/PCL-Community/PCL-CE.git
```

## 六、构建与测试

在仓库根目录执行：

```text
dotnet build "PCL Community Edition.slnx" -c Debug
```

首次构建会还原 NuGet 包并运行源生成器，耗时较长属于正常现象。构建无报错后，开发环境即可用。

运行核心库测试：

```text
dotnet test PCL.Core.Test\PCL.Core.Test.csproj
```

构建失败时按以下顺序排查：

1. .NET SDK 是否为 11.x；运行时是否为 .NET 10 桌面运行时；
2. Visual Studio / Build Tools 的 .NET 桌面开发组件是否安装完整；
3. NuGet 包是否还原成功（可先执行 `dotnet restore "PCL Community Edition.slnx"`）；
4. 网络是否能访问 GitHub 与 NuGet Gallery；
5. 本地工作区是否干净、分支是否正确（`git status`）。

## 七、项目结构

解决方案文件为 `PCL Community Edition.slnx`，共 8 个项目，按「核心库 → 业务层 → 界面层」分层：

| 项目 | 作用 |
| --- | --- |
| `PCL.Core` | 与 UI 无关的核心库：配置、日志、网络、下载器、Minecraft 版本解析、Java 扫描、整合包处理等基础设施 |
| `PCL.Core.UI` | Avalonia 适配层：主题、通知、对话框、剪贴板、动画、媒体等 UI 服务实现 |
| `PCL.Launcher.Core` | 启动器业务逻辑：实例管理、安装流水线、启动流程、崩溃分析、更新、本地资源处理 |
| `PCL.Launcher` | Avalonia 界面层：`Views`、`ViewModels`、`Composition`（依赖注入组合根） |
| `PCL.Platform` | 平台原生实现，只保留 `Windows/` 与 `Shared/` 目录 |
| `PCL.Localization` | 语言资源 `Languages/*.axaml`，通过 `Lang.Text("Key")` 读取 |
| `PCL.Core.SourceGenerators` | 编译期源生成器，负责配置项与工具代码生成 |
| `PCL.Core.Test` | 基于 MSTest 的单元测试与架构约束测试 |

引用方向是单向的：上层可以引用下层，`PCL.Core` 不能反向引用 `PCL.Launcher` 或 `PCL.Launcher.Core`。新增代码应优先放进已有目录与命名空间；只有确实不属于任何已有分类时，才新增目录结构。

## 八、开发约定

- 从最新的 `dev` 创建分支，一个分支只处理一个问题或一类修改，例如 `git checkout -b fix/download-retry`；
- 修改已有文件时，尽量减少与本次修改无关的 diff；
- 界面文本改在 `PCL.Localization/Languages/*.axaml`，代码中用 `Lang.Text("Key")` 读取，不要硬编码字符串；
- 涉及核心库工具、算法或较独立逻辑的改动，应在 `PCL.Core.Test` 中补充测试，参照已有测试的写法；
- 命名、注释、提交信息参考 [guidelines.md](./guidelines.md)，AI 相关要求参考 [ai-policy.md](./ai-policy.md)。

## 九、提交前检查

提交前逐项确认：

1. 解决方案能正常构建（`dotnet build "PCL Community Edition.slnx" -c Debug`）；
2. 修改过的功能能基本运行，必要时已跑过 `dotnet test PCL.Core.Test\PCL.Core.Test.csproj`；
3. 没有与本次修改无关的文件变更；
4. 没有误提交临时文件、`bin/`、`obj/` 或本地配置；
5. 提交信息符合提交信息规范（`type(scope): 中文描述`）。

查看当前变更：

```text
git status
git diff
```

使用 IDE 或图形化 Git 工具时，同样要逐个文件检查 diff。提交前确保工作区干净，未完成的试验代码不要留在提交里。

## 十、提交与推送

提交信息遵循 Conventional Commits，描述使用中文：

```text
git commit -m "fix(download): 修复下载失败后的重试逻辑"
```

已配置自动签名时可直接提交；未配置时可加 `-S` 手动签名。使用生成式 AI 辅助时，在提交信息末尾追加模型标识：

```text
git commit -m "fix(download): 修复下载失败后的重试逻辑 [DeepSeek-V4.1-flash]"
```

推送到本仓库远端：

```text
git push origin fix/download-retry
```

若改动直接落在 `dev` 分支，则推送到 `dev`：

```text
git push origin dev
```

推送后到 https://github.com/BOMODCN/PCL-CE 确认提交已经出现、签名状态与提交信息符合预期。

## 十一、本地打包（可选）

> **重要：编译好的启动器必须是单文件产物。**
> 对外提供或自行试用的成品一律用单文件方式发布，也就是最终只有一个 `PCL.Launcher.exe`，而不是包含大量 `dll` 的目录。发布命令必须带 `-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`；推荐同时使用 `--no-self-contained`（依赖本机 .NET 10 桌面运行时，体积更小），需要绿色版时改用 `--self-contained`。

需要生成可分发的产物时，仓库提供了两个脚本，**只支持 `win-x64` 与 `win-arm64`**：

```text
scripts/publish.sh <rid> [configuration] [output-root]
scripts/verify-artifact.sh <rid> <输出目录>
```

- `scripts/publish.sh win-x64` 会以 `Beta` 配置（可通过第二个参数覆盖）发布 `PCL.Launcher` 到 `dist/win-x64`，已内置单文件参数，删除 `.pdb` 后调用 `verify-artifact.sh`；
- `scripts/verify-artifact.sh` 校验发布产物的原生库隔离与 PDB 清理情况，可单独执行；
- 两个脚本是 bash 脚本，在 Windows 上通过 Git Bash 运行，可用 `DOTNET` 环境变量指定 dotnet 可执行文件路径。

脚本会自动拒绝其他 RID，不要传入未支持的平台标识。
