# 下载路线规划 · DownloadRoutePlanner

**把「下载的东西到底去了哪里」变成一张看得懂的路线图。**

面向 Windows 用户的轻量桌面工具：选一个应用，就能看到文件**先下载到哪里 → 最终安装或存放到哪里 → 为什么放这里 → 接下来要做什么**。支持按自己的电脑修改应用、下载位置和路线规则，复制解析好的真实路径；需要时还可以让可选的大语言模型帮你填写表单。

界面为原创的 Fluent 双栏工作台，核心规划**完全离线可用**；单个 EXE，不依赖浏览器或额外运行库。

[![License: MIT](https://img.shields.io/badge/License-MIT-2ea44f?style=flat-square)](LICENSE)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D4?style=flat-square&logo=windows11&logoColor=white)](#系统要求)
[![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=flat-square&logo=dotnet&logoColor=white)](#系统要求)
[![GitHub release](https://img.shields.io/github/v/release/YueXizheng/DownloadRoutePlanner?display_name=tag&style=flat-square)](https://github.com/YueXizheng/DownloadRoutePlanner/releases)

![下载路线规划主界面：微信的示例路线树](docs/preview/01-plan-weixin.png)

## 这是什么？

电脑里的下载目录往往很乱：浏览器默认把文件放在「下载」，装软件时又常常一路「下一步」，最后程序装在哪里、数据存在哪里、重装前该备份什么都说不清楚。

「下载路线规划」想解决的不是「帮你下载」，而是**决定下载和安装前后的去向**：

- 给每个应用画一张**路线树**：起点是下载暂存位置，落点是安装 / 解压 / 最终存放位置，右侧是若干「接下来要做」的分支步骤。
- 把每条路线背后的**规则、原因、后续步骤**讲清楚，例如为什么便携工具按 `工具名\版本` 存放、为什么聊天文件要和客户端分开保存。
- 把路径模板算成当前电脑的**真实路径**，一键复制到「另存为」、安装向导或资源管理器。
- 所有规则都可以在界面里改；这不是某个人的电脑体检报告，而是一份**开箱即用、可完全自定义的路线规划模板**。

> 它只负责**规划、解释和复制路径**，不会替你下载软件、执行安装、创建文件夹，也不会移动或删除任何真实文件。

## 功能亮点

### 树状路线图，一眼看懂去向

- 起点（下载暂存）→ 落点（安装 / 解压 / 实际存放）→ 多个后续行动叶片，强调色连线从左往右阅读。
- 节点卡片包含完整路径、原因说明；起点和落点各有独立「复制」按钮，只复制解析后的完整路径。
- 规则缺少参数时，落点会标为红色「待补全」并禁用目标复制，补全后立即重算。
- 窗口变窄时自动切换为自上而下的纵向路线树，内容可滚动；所有分支都能到达。

### 可编辑的三棵「设置树」

在「编辑路线图」里，三个页签都用树状图组织：

- **应用树**：按路线规则分组，可在组内新增、编辑、删除应用，例如给「需安装的应用软件」添加 WPS Office。
- **下载位置树**：按父文件夹分组管理下载入口、安装包、归档、文档、媒体等位置；路径支持 `YYYY-MM` 模板，按当前月份解析。
- **路线规则树**：按目标根目录分组管理规则模板、原因、类别清单和后续步骤；修改模板会即时重算所有相关应用。
- 「恢复初始路线图」可一键回到内置示例（会先确认）。

### 环境变量模板，适配每台电脑

内置示例不再写死某台机器的私人磁盘目录，而是使用 Windows 环境变量：

- `%USERPROFILE%\Downloads`、`%USERPROFILE%\Documents`、`%USERPROFILE%\Tools` 等按当前用户定位；
- `%LOCALAPPDATA%\Programs\<类别>\<应用目录>` 安装普通桌面应用，无需管理员权限；
- `%APPDATA%\<应用名>` 存放应用数据。

**存储的模板保持可移植**，显示和复制时才展开为当前用户的实际路径。如果你的「下载」「文档」等位置被 Windows 重定向到其他磁盘，在「编辑路线图」里改成真实目录即可。

### 跟随 Windows 的界面

- 浅色 / 深色模式与系统强调色实时跟随，切换后已打开的窗口、编辑页、表单和弹窗立即重绘。
- 浅色为不透明中性灰画布 + 白色卡片，深色为炭灰画布 + 浅一级卡片；1px 细边线、统一圆角、可读的对比度。
- 高 DPI 感知，按系统缩放以物理像素绘制文字、图标、连线和点击区域。
- 搜索框可按应用名、规则名、路径、参数即时过滤；支持键盘导航、Tab 顺序、方向键、Home/End、Esc 和危险操作的默认安全焦点。

### 可选的 AI 智能判断

- 在「添加应用 / 编辑应用」顶部，用一句话描述需求，点「AI 判断并填入」；模型返回的建议会填入名称、规则、下载位置、规则参数、补充原因和额外步骤。
- **AI 只填表单，不自动保存，也不会改路线图**；所有输入仍需你核对后点击保存。
- 返回结果在本机严格校验：只能选择已有规则和下载位置、占位参数必须补全、类别必须是已登记类别……无效建议不会覆盖草稿。
- 任何 **OpenAI 兼容的 `/chat/completions` 服务**都可使用；接口、模型与密钥在「AI 设置」里配置。
- API Key 使用当前 Windows 用户的 **DPAPI 加密**保存在本机；不写入路线图，不发送给模型。
- 不配置、不联网时，手动规划、编辑、复制路径完全不受影响。

> 隐私细节、请求格式和校验规则见 [docs/AI.md](docs/AI.md)。

## 下载与运行

### 直接下载

前往 [Releases](https://github.com/YueXizheng/DownloadRoutePlanner/releases) 下载最新版本（当前 `v1.4.0`）：

- 直链：[DownloadRoutePlanner.exe](https://github.com/YueXizheng/DownloadRoutePlanner/releases/latest/download/DownloadRoutePlanner.exe)
- 体积约 281 KB，免安装，双击运行即可。
- 本构建**未做商业代码签名**，Windows SmartScreen 可能提示未知发布者；请核对下方 SHA-256，或直接从本仓库源码自行构建。

```text
SHA256  960DF89763E893EBBF69BF49202EF6BCF3DD2F300046230FAC7AB1E6593F77C7
```

### 系统要求

- Windows 10 / Windows 11。
- 使用系统自带的 .NET Framework 4.8 运行库；不需要安装 .NET SDK、Visual Studio、Node.js 或其他运行时。
- 界面圆角与沉浸式标题栏在 Windows 11 上自动启用；在 Windows 10 上回退为系统标准窗口外观。

### 第一次打开

内置的是一份**通用示例路线图**：包含 23 个示例应用、11 个下载位置、12 条路线规则，示例应用覆盖全部 10 个类别。这些条目只是演示和起点，**不代表你的电脑已经安装了这些软件**。

1. 左侧选一个应用，查看右侧路线树。
2. 点击「编辑路线图」，按你的真实目录修改位置、规则和示例应用；或直接「添加」自己的应用。
3. 用节点卡片上的「复制」按钮取得展开后的真实路径。
4. 需要 AI 辅助时，点表单里的「AI 设置」填写自己的兼容接口；不需要就完全忽略它。

路线图在首次编辑后保存到当前用户的数据目录：

```text
%APPDATA%\DownloadRoutePlanner\roadmap.json
```

复制这个 JSON 就是备份。AI 配置单独存放在同目录的 `ai-settings.json`（密钥为 DPAPI 密文）。也可以用 `--data-dir <目录>` 使用隔离的数据目录。

## 界面预览

以下截图来自仓库自带的真实 WinForms 预览/冒烟流程，使用演示用户 `C:\Users\Demo` 与通用示例数据，不含任何真实用户的目录或已装软件清单。

| 浅色路线树 | 深色主题 |
| --- | --- |
| ![浅色路线树](docs/preview/01-plan-weixin.png) | ![深色路线树](docs/preview/15-dark-plan-weixin.png) |

| 窄窗口纵向布局 | 规则缺参提示 |
| --- | --- |
| ![窄窗口纵向路线树](docs/preview/12-plan-narrow-vertical.png) | ![待补全的落点](docs/preview/09-plan-missing-parameter.png) |

| 编辑路线图 · 应用树 | 编辑路线图 · 下载位置树 |
| --- | --- |
| ![编辑器应用树](docs/preview/04-editor-apps.png) | ![下载位置树](docs/preview/05-editor-locations.png) |

| 编辑路线图 · 路线规则树 | AI 智能判断填入表单 |
| --- | --- |
| ![路线规则树](docs/preview/06-editor-rules.png) | ![AI 判断后填入添加应用表单](docs/preview/21-ai-filled-app.png) |

| AI 设置（密钥已加密保存） | 键盘焦点样式 |
| --- | --- |
| ![AI 设置](docs/preview/19-ai-settings.png) | ![主界面键盘焦点环](docs/preview/22-plan-keyboard-focus.png) |

更多真实渲染截图（24 张，含深色编辑页、确认弹窗、表单草稿、缺参与补全流程等）在 [docs/preview](docs/preview/)。

## 默认示例路线速览

| 规则 | 目标模板（展示/复制时展开环境变量） | 说明 |
| --- | --- | --- |
| 需安装的应用软件 | `%LOCALAPPDATA%\Programs\{category}\{softwareName}` | 10 个示例类别：AI、Cloud、Dev、GamePlatform、IM、Media、Network、Security、Study、Utility |
| 免安装工具（分目录） | `%USERPROFILE%\Tools\{toolName}\{version}` | 便携工具按「工具名 → 版本/目录名」分层，升级可并存 |
| 免安装工具（单目录） | `%USERPROFILE%\Tools\{toolName}` | 单文件或单目录的绿色工具 |
| Steam 游戏 | `%ProgramFiles(x86)%\Steam\steamapps\common\{gameName}` | Steam 默认库位置；库在其他磁盘时改模板即可 |
| 非 Steam 游戏 | `%USERPROFILE%\Games\{installPath}` | `installPath` 记相对 Games 根目录的实际路径 |
| 游戏启动器 / 辅助工具 | `%USERPROFILE%\Games\{installPath}` | 与游戏本体分开登记，便于备份和区分 |
| 聊天接收文件 | `%USERPROFILE%\Documents\ChatFiles\{client}\Files` | 聊天文件与客户端分开保存，便于随文档备份 |
| 下载内容（文档 / 媒体 / 压缩包 / 网盘） | `%USERPROFILE%\Downloads` | 默认下载收件箱；再归入 Installers、Archives、Documents、Media、Cloud |
| 临时缓存 | `%USERPROFILE%\Downloads\Temp\{subfolder}` | 只放可重新生成的临时文件 |
| 保留默认位置 | `{path}` | 系统组件、驱动、需管理员权限或官方固定位置的软件 |
| 其他 / 暂时判断不了 | `%USERPROFILE%\Downloads` | 先落下载目录，之后再整理 |
| 应用数据 | `%APPDATA%\{dataFolder}` | 配置/用户数据位置，与安装目录分开 |

**下载位置（11 个）**：默认下载入口 `%USERPROFILE%\Downloads`、软件安装包 `Downloads\Installers`、压缩包/镜像 `Downloads\Archives`、网盘归档 `Downloads\Cloud`、文档 PDF/Office/Ebook/Study（`Documents` 下）、图片/视频/音频（`Downloads\Media` 下，示例中按 4 个父文件夹分组）。

**关于 `YYYY-MM`**：它仍是受支持的模板功能，写在位置或规则里会按规划时的当前月份解析。默认示例不伪造月份子目录，因为系统下载目录通常不会自动按月分层。

## 构建、测试与开发

仓库只包含纯 C# 源码，由 Windows 自带的 .NET Framework 4.x 编译器离线编译，没有 NuGet 包、npm 依赖或第三方运行时库。

### 构建

```powershell
git clone https://github.com/YueXizheng/DownloadRoutePlanner.git
cd DownloadRoutePlanner
pwsh -NoProfile -File .\build.ps1
# 或者使用 Windows PowerShell：
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物在 `dist\下载路线规划.exe`。构建脚本最后会自动运行逻辑自检，并生成 `build\self-test.txt`。

要求：Windows 10/11 + .NET Framework 4.x（存在 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。只有需要**重新生成图标**时才用到 Python 3 + Pillow + numpy 和 `tools\make_icon.py`；仓库已经自带生成好的图标。

### 运行测试

```powershell
# 逻辑自检：150 项，报告写入 build\self-test.txt
.\dist\下载路线规划.exe --self-test build\self-test.txt

# 真实 WinForms 渲染 + 交互冒烟：94 项，PNG 与报告写入指定目录
.\dist\下载路线规划.exe --ui-preview build\preview
```

- **逻辑自检（150 项）**：示例数据完整性、规则与路径编译、环境变量展开、`YYYY-MM` 解析与日期标记、缺参/补全、JSON 往返、持久化、损坏数据回退、重置；AI 提示词上下文、请求构造、JSON 提取、严格校验与拒绝路径；DPAPI 密钥加密往返、空白密钥保留、非法设置拒绝、环境变量回退等。
- **界面冒烟（94 项）**：从真实 WinForms 窗口按物理 DPI 渲染 PNG，覆盖双栏布局、横向/纵向路线树、滚动与窄窗口、编辑器三棵树的展开/收起、添加/修改/删除表单与校验、危险确认弹窗的默认安全焦点、键盘 Tab/方向键/Home/End/Enter 路径、深浅色与强调色实时切换、高对比度、受控 AI 响应的表单填充（不访问外网）及 DPAPI 设置保存。
- 预览流程会把受控主题、受控 AI 响应和隔离数据目录用于测试，不会修改真实的系统主题或用户路线图。测试报告归档在 [docs/checks](docs/checks/)。
- 当前无外网的测试通过注入受控传输替换真实模型调用。`--ai-probe <报告文件>` 是给维护者手动验证已配置真实网关的可选诊断命令，会联网发送一条固定样例并写回结构化结果（不写密钥），普通使用与自动测试不需要。

调试参数（普通用户不需要）：

| 参数 | 用途 |
| --- | --- |
| `--data-dir <目录>` | 使用隔离的数据目录，不改动 `%APPDATA%` 下的路线图 |
| `--self-test <报告文件>` | 运行逻辑自检并退出 |
| `--ui-preview <目录>` | 生成真实窗口 PNG 并驱动交互冒烟后退出 |
| `--ai-probe <报告文件>` | 使用当前 AI 配置向真实兼容网关发送固定样例做连通性核验 |

### 项目结构

```text
DownloadRoutePlanner/
├─ src/
│  ├─ Program.cs            程序入口、单实例、命令行参数
│  ├─ Models.cs             Roadmap / RuleDefinition / LocationDefinition / AppDefinition / CompiledRoute
│  ├─ RoadmapEngine.cs      规则编译、环境变量与月份展开、示例数据、JSON 存储与原子保存
│  ├─ Theme.cs              跟随系统的浅/深强调色、字体/DPI、绘制工具与主题绘制控件
│  ├─ MainForm.cs           主界面：搜索、应用导航、路线树、复制路径
│  ├─ EditorForm.cs         编辑路线图：应用树、下载位置树、路线规则树
│  ├─ RecordDialog.cs       添加/编辑应用、位置、规则的原生表单与 AI 填充流程
│  ├─ Dialogs.cs            信息/确认弹窗与安全焦点
│  ├─ AiRouting.cs          提示词、OpenAI 兼容请求、严格结果校验、DPAPI 设置
│  ├─ AiSettingsDialog.cs   AI 接口地址、模型与密钥设置窗口
│  ├─ app.manifest          高 DPI 感知、Win10/11 兼容声明、asInvoker
│  └─ AssemblyInfo.cs       程序集元数据（v1.4.0）
├─ tests/
│  ├─ SelfTest.cs           不依赖外网的逻辑自检
│  └─ UiPreview.cs          真实 WinForms 渲染与交互冒烟
├─ tools/make_icon.py       可选：重新生成原创图标
├─ assets/                  已生成的原创应用图标（app.ico / app.png）
├─ docs/                    架构、AI 说明、截图与测试报告
├─ build.ps1                离线编译并运行自检
├─ LICENSE                  MIT
└─ README.md
```

更详细的组件关系、数据流和设计取舍见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)。

## 数据与隐私

- **核心功能完全离线**：不打开、不清空、不移动、不删除任何真实文件；不扫描注册表、磁盘或已安装软件，只保存你在界面里编辑的规划数据。
- **仅主动点击「AI 判断并填入」时联网**：会把你的描述和当前路线图（规则、下载位置、已有应用及其落点路径）发送给你配置的模型服务；不上传任何本地文件内容，不上传 API Key 到提示词。模型服务会按其自身政策处理收到的请求，请不要在描述里填写敏感信息。
- **API Key 保护**：界面中保存的 Key 用当前 Windows 用户的 DPAPI 加密，存于 `%APPDATA%\DownloadRoutePlanner\ai-settings.json`，明文不落盘。也可不改设置文件，改用环境变量 `DRP_AI_ENDPOINT`、`DRP_AI_MODEL`、`DRP_AI_API_KEY`（或 `OPENAI_API_KEY`）。任何能登录当前 Windows 账户的程序仍可能解密 DPAPI 密文，请按本机账户安全边界理解。
- **默认 AI 地址/模型只是通用占位示例**（`https://api.openai.com/v1` / `gpt-4o-mini`），与本项目无任何官方关联；请换成你所使用服务实际提供的值。没有 Key 或离线时 AI 按钮会友好报错，手动路线不受影响。
- **公开仓库已脱敏**：默认示例不包含任何真实用户的目录、用户名、软件清单或内部凭据；演示截图使用中性演示路径。请不要在 Issue、PR 或截图中提交自己的真实密钥、路线图或个人目录信息。

发现安全问题请按 [SECURITY.md](SECURITY.md) 私下报告，不要公开披露可利用细节。

## 边界与已知限制

- 只规划路线、说明原因、复制路径；**不会**替你下载、安装、解压、创建目录或管理文件。
- 默认示例是**可编辑的起点**，不是对你电脑的自动检测结果；请按实际安装位置修改。
- 路线规则是静态模板 + 占位参数，不支持条件分支、脚本执行或自动发现所有已安装程序。
- AI 建议即使结构校验通过，也可能分类不合理或路径不适合你的机器；需要你核对并手动保存。应用不会执行模型输出的任何代码或文件操作。
- 仅支持 Windows 10/11；界面为原创 Fluent 风格，只借鉴中性的布局与交互，不包含 Windows 系统图标、系统图片或系统文件。
- 当前没有代码签名证书；SmartScreen 可能对未签名 EXE 发出提示。请核对 Release 的 SHA-256 或自行构建。

## 贡献与开源许可

欢迎 Issue、文档修正和 Pull Request！开始之前请看 [CONTRIBUTING.md](CONTRIBUTING.md)；提交前请运行构建、150 项逻辑自检和 94 项界面冒烟，并确认没有把个人路径、真实密钥或含用户名的截图带进仓库。

本项目采用 [MIT License](LICENSE) 发布，**代码、测试、构建脚本、文档和原创图标全部开源**，可自由使用、修改、再分发和商用，只需保留版权与许可声明。示例中出现的第三方应用名称和商标归各自权利人所有，仅用于说明规划场景，不代表其认可或与本项目有关联。

版本变更见 [CHANGELOG.md](CHANGELOG.md)。
