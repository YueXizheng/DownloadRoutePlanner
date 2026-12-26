# 架构与实现说明

「下载路线规划」是一个单进程的 .NET Framework 4.8 WinForms 桌面程序，全部业务逻辑由仓库内的 C# 源码直接编译而成。没有外部服务端、数据库、NuGet 包或第三方运行时依赖；唯一的网络能力是可选的 AI 建议请求。

## 总览

```text
┌────────────────────┐   编辑/保存   ┌──────────────────────────────┐
│ MainForm 主界面     │◄────────────►│ RoadmapStore                 │
│ EditorForm 编辑器   │              │  ├─ Roadmap State            │
│ RecordDialog 表单   │              │  ├─ Load / Validate / Save   │
└─────────┬──────────┘              │  └─ %APPDATA%\...\roadmap.json│
          │ 读取展示                   └──────────────┬───────────────┘
          ▼                                           │
┌────────────────────┐    App + Rule + Location       │
│ CompiledRoute       │◄──────────────────────────────┘
│ Target / Location   │
│ Why / NextSteps     │   RoadmapEngine.CompileRoute
│ MissingParams       │   1. FillTemplate(占位参数)
└────────────────────┘   2. 展开环境变量
                          3. 解析 YYYY-MM

可选：
RecordDialog ──► AiRouteAdvisor ──► OpenAI 兼容 /chat/completions
                     │                 （ChatCompletionsUrl + HttpWebRequest）
                     └─► ParseAndValidate（本机严格校验）──► 仅填表单草稿
```

## 核心数据模型（`src/Models.cs`）

- `RuleDefinition`：路线规则。`id`、`name`、`targetTemplate`（可含 `{占位参数}`）、`why`、`nextSteps`、可选 `categories`（已登记类别）。
- `LocationDefinition`：下载位置。`id`、`name`、`path`（模板）、`why`。
- `AppDefinition`：应用。`id`、`name`、`ruleId`、`downloadId`、`parameters`（占位参数键值）、`extraWhy`、`extraNext`。
- `Roadmap`：版本 1 的根对象，包含 `version`、`updatedAt`、`source`、`rules`、`locations`、`apps`。
- `CompiledRoute`：**从不持久化**的派生视图。每次由 `RoadmapEngine.CompileRoute(map, app, now)` 从当前应用 + 规则 + 位置计算，UI 不直接改编译结果。

## 路线编译（`src/RoadmapEngine.cs`）

1. 由 `app.ruleId`、`app.downloadId` 找到规则和位置；记录 `TargetRaw`（填入参数但尚未展开环境变量/月份）与 `LocationRaw`（原始路径模板）。
2. `FillTemplate` 只替换规则模板中 `{key}` 且值非空白的参数。缺失/空白参数被收集到 `MissingParams`；`CanCopyTarget` 只有在目标非空且没有缺参时才为真。
3. `ResolvePathTemplate` 先用 `Environment.ExpandEnvironmentVariables` 展开 `%USERPROFILE%`、`%LOCALAPPDATA%`、`%APPDATA%`、`%ProgramFiles%`、`%ProgramFiles(x86)%` 等 Windows 环境变量，再把 `YYYY-MM` 替换为规划时间的本地年月。存储的模板保持可移植形式；展开后的 `Target` / `LocationPath` 才用于显示和复制。
4. `TargetDateResolved` / `LocationDateResolved` 只在**除月份标记外**仍有变化时为真：即比较解析结果与仅展开环境变量的结果，环境变量展开本身不会误触发「已按当前月份解析」的提示。
5. `why`、`nextSteps`、应用的 `extraWhy` / `extraNext` 在编译结果中也展开环境变量，让说明里的 `%USERPROFILE%\...` 对当前用户可读。原始路线图数据不被改写。
6. 干净的识别逻辑：`ValidateRoadmap` 检查 schema 版本、非空规则/位置、唯一 ID、应用引用的规则/位置必须存在、参数均为非空键值字符串、步骤/类别字符串列表合法等。

### 通用示例数据

`CreateInitial()` 返回内置示例：12 条规则、11 个位置、23 个示例应用（14 个普通安装应用覆盖 10 个类别，另有便携工具、Steam 游戏、非 Steam 游戏、游戏启动器、系统默认位置组件和应用数据各若干）。这是一个静态、可编辑的起点，不做注册表/磁盘扫描，也不包含任何真实用户数据。位置与规则路径均使用环境变量模板；安装类应用的落点在 `%LOCALAPPDATA%\Programs\<类别>\<应用目录>`，聊天文件、下载收件箱、工具/游戏等也都以当前用户目录为根。

`EditorForm` 里：

- 下载位置树按**展开环境变量后的父文件夹**分组；
- 路线规则树按**展开环境变量后、首个占位参数之前的固定目标根目录**分组；模板仅以占位参数开头（如 `{path}`）的规则归为「系统固定路径」。

## 持久化与容错（`RoadmapStore`）

- 默认目录 `%APPDATA%\DownloadRoutePlanner`，或 `--data-dir <目录>` 指定的隔离目录；路线图文件名 `roadmap.json`。
- `Load()`：不存在文件时使用 `CreateInitial()`（不主动写盘）；存在时用 `JavaScriptSerializer` 反序列化并 `ValidateRoadmap`。无效/损坏数据回退到初始示例，并把提示记录在 `LoadWarning`（界面显示警告），不会崩溃。
- `Save()`：写 `roadmap.json.tmp`，随后 `File.Replace`（目标存在）或 `File.Move`（不存在）实现原子替换；失败时记录 `LastSaveError`。
- `Commit()` 更新 `updatedAt` 为 ISO 时间再保存。`ResetToInitial()` 用示例重建并提交。
- 数据文件不包含 AI 密钥；AI 配置见 [AI.md](AI.md)。
- 测试用 `--data-dir`/隔离目录验证未编辑时不写盘、往返持久化、删除全部应用后保持为空、重置与损坏回退。

## 界面与主题（`src/Theme.cs`、`src/MainForm.cs`、`src/EditorForm.cs`、`src/Dialogs.cs`、`src/RecordDialog.cs`）

- 纯 WinForms 自绘 + 原生输入控件混合：搜索框、编辑表单等使用原生 `TextBox`/`ComboBox`/`Button`（保证输入法、可访问名称与系统焦点），路线树、导航行、标签和卡片由 `Theme.cs` 的绘制工具在物理像素坐标系中画出。
- `ThemeManager` 读取 Windows 应用深浅色与 DWM 强调色，派生 Palette 语义颜色并保持正文/次要文字对比度（自检断言正文 ≥ 7:1、次要 ≥ 4.5:1）。系统主题/强调色变化实时更新已打开窗口。预览模式可注入受控主题，不会修改真实系统设置。
- 主界面：左侧应用导航（可搜索、过滤、方向键/Home/End 选择），右侧应用概览和路线树；宽窗口横向树，窄窗口纵向树；高度不足只滚右侧内容。
- 编辑器：三页签分别显示应用树、位置树、规则树，可展开/收起、增删改；键盘 Tab/Enter/Space 与方向键可操作自绘控件。
- 记录表单：原生控件 + 扁平主题的外层宿主；未保存关闭会询问；保存前就地校验类别、必填参数、名称等。
- 确认弹窗：危险操作默认聚焦「取消」，提供键盘循环与双色焦点环；信息弹窗聚焦主按钮。
- `UiPreview.cs` 是 UI 的「测试即文档」：在真实窗口上布局、渲染 PNG、模拟 `ProcessCmdKey` 键盘和按钮事件，不依赖外部自动化框架。24 个预览 PNG 由中性演示环境变量（演示用户 `C:\Users\Demo`）生成，不暴露开发机用户目录。

## 可选 AI（`src/AiRouting.cs`、`src/AiSettingsDialog.cs`、`RecordDialog.cs`）

- `AiSettingsStore`：解析已保存/环境变量/默认占位，DPAPI 加密与解密 Key，合法性校验，原子写 `ai-settings.json`。
- `AiRouteAdvisor.BuildSystemPrompt/BuildUserPrompt`：生成约束式提示词，把实时路线图完整序列化给模型。提示词不写死磁盘。
- `BuildRequestJson / ChatCompletionsUrl / CompleteChat`：兼容 `/chat/completions` 的请求发送与响应提取；`TransportOverride` 仅测试用。
- `ParseAndValidate`：本机 JSON 提取与严格校验（规则、位置、占位参数、类别、软件名、文本类型、长度），只产生 `AiSuggestion` 对象；`RecordDialog` 在后台线程完成后切回 UI 线程填草稿。
- 无自动执行能力：没有 shell、文件写入 AI 输出的代码路径，AI 输出唯一去向是表单字段，保存仍走正常人工触发的表单校验与 `RoadmapStore.Commit`。

协议、隐私与设置优先级详见 [AI.md](AI.md)。

## 构建与测试（`build.ps1`、`tests/`、`tools/`）

- `build.ps1`：查找 Windows 自带的 `csc.exe`，按固定顺序把 `src/` 与 `tests/` 编译为 `dist\下载路线规划.exe`（AnyCPU winexe，选项 `/optimize+ /codepage:65001` 等），随后启动带 `--self-test` 的 EXE（重定向输出，30 秒超时）并检查退出码与报告。
- 依赖：仅 .NET Framework 4.x 系统程序集（System、System.Core、System.Drawing、System.Windows.Forms、System.Web.Extensions、System.Security）。源码风格保持兼容 C# 5，因为系统自带旧版 csc。
- 图标 `assets/app.ico` 已提交；只有缺失时脚本才尝试用系统 Python 运行 `tools/make_icon.py`（需要 Pillow、numpy）。该脚本生成原创的蓝色圆角渐变分支图标，不复制 Windows 系统资源。
- `SelfTest.cs`：150 个纯逻辑检查；`UiPreview.cs`：94 个真实 UI 检查。最新通过报告在 [checks/self-test-report.txt](checks/self-test-report.txt) 与 [checks/ui-preview-report.txt](checks/ui-preview-report.txt)。
- 测试进程把临时沙箱放在报告旁的隔离目录，避免受限 Windows 会话下共享 `%TEMP%` 权限问题。

## 扩展指南

- **新增一条路线规则**：在 `CreateInitial()` 添加 `RuleDefinition`（稳定的 id、模板、原因、步骤、可选类别），或直接在界面「编辑路线图 → 路线规则」添加；`BuildSystemPrompt` 对规则 id 的说明仅覆盖内置常见规则，新规则会通过实时 JSON 上下文传给模型，但可能需要补充提示词约束。
- **新增示例应用**：优先在界面添加验证；若希望进入内置示例，则在 `CreateInitial()` 用 `App(...)` 添加并更新 `tests/SelfTest.cs` 的预期表与 `tests/UiPreview.cs` 中的数量断言（UI 测试已尽量动态读取初始数量）。
- **新增占位参数**：在模板里写 `{key}` 并在应用的 `parameters` 中提供值；表单会根据模板占位自动生成输入框，提示语位于 `RecordDialog.ParamHint` / `ParamLabel`，可补上更友好的说明。
- **改动路径语义**：务必同步测试环境变量展开、月份标记、缺参、原始模板保持不变，以及自检/UI 预览的预期。

## 已知取舍

- 以 Windows 注册表和系统 API 实时定位“下载/文档”重定向文件夹超出当前范围，默认以环境变量给出的标准目录为准，允许用户编辑。
- 无数据库/多用户同步，单人本地 JSON 设计简单可备份；原子替换已避免写入一半损坏。
- AI 默认占位服务不保证可访问或免费，使用前请配置自己的服务与 Key；在受限网络/无 Key 下 AI 按钮失败但不影响核心功能。
