# 开发档案库

本仓库是主播「天真SkyerNovie」的群友特供版 **PCL-CE-SKY**（GitHub [skyernovie/PCL-CE-SKY](https://github.com/skyernovie/PCL-CE-SKY)），由 BOMOD 基于 PCL CE 开源代码整理，只保留 Windows 平台（x64 / ARM64）实现；本目录收录这个分支自己在开发中使用的约定文档。

这里没有团队协作流程：所有变更由 BOMOD 本人编写、自查、提交并推送到 `origin`。文档中的「必须」「不得」等要求同样是对这一单人流程的约束，目的是让改动可读、可回溯、可维护。

> **编译产物必须是单文件（single-file）的启动器。**
> 本分支对外提供、分发或自行试用的构建，一律要用 `PublishSingleFile` 发布成单个可执行文件，不要把一堆 `dll` 的框架依赖目录直接当成品。发布命令见 [setup.md](./setup.md) 与仓库根目录 `README.md` 的「构建」一节，参数为 `-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`。

## 文档一览

| 文档 | 涵盖内容 |
| --- | --- |
| [ai-policy.md](./ai-policy.md) | 生成式人工智能使用方针：适用范围、责任划分、披露方式（提交信息中的模型标识）、各类变更（代码 / 注释 / 测试 / 文档 / 资源）的具体要求、变更规模与自查流程 |
| [guidelines.md](./guidelines.md) | 技术规范：命名规范（变量、字段、方法、类型）、项目开发规范（变更范围、可维护性、`goto`、生命周期与配置）、编译期代码生成（`GeneratedRegex`、`LibraryImport`）、提交信息规范、杂项文件格式要求 |
| [setup.md](./setup.md) | 开发环境配置：环境依赖、SDK 与工具安装、Git 配置、克隆仓库、构建与测试、项目结构、开发约定、提交前检查、提交推送、本地打包 |
| [../变更记录.md](../变更记录.md) | 变更记录：当前启动器概况、修改与删除的代码清单、删除功能的原因、单文件发布要求，以及与官方仓库提交对比时的取舍规则 |

## 先读哪份

1. 第一次在本机构建这个仓库：先读 [setup.md](./setup.md)，按顺序完成环境依赖、SDK、Git 配置、克隆、构建四步，构建通过后再看其他内容。
2. 准备写代码或提交改动：[guidelines.md](./guidelines.md) 是日常必读，命名、提交信息格式都在这里。
3. 使用 Copilot、ChatGPT、Claude 等工具辅助开发：在动手前读 [ai-policy.md](./ai-policy.md)，重点是披露方式（提交信息末尾的模型标识）和「不得直接提交」的清单。

其余情况下，三份文档的阅读顺序就是上表顺序：环境 → 规范 → AI 方针。

## 与上游文档的关系

本目录内容整理自 PCL CE 上游开发者文档，但已按本分支的实际情况改写：只保留 Windows 平台的做法，剔除与单人维护无关的协作流程，并按当前 `net10.0` 目标框架与 `PCL Community Edition.slnx` 解决方案更新命令。与上游文档冲突时，以本目录为准。
