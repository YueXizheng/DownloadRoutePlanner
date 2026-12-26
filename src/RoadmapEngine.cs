using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DownloadRoutePlanner
{
    /// <summary>
    /// Pure roadmap rules. The UI never edits compiled routes directly: a route
    /// is always rebuilt from the current app, rule and download location.
    /// </summary>
    public static class RoadmapEngine
    {
        public const int SchemaVersion = 1;
        private static readonly Regex PlaceholderRegex = new Regex(@"\{([^{}]+)\}", RegexOptions.Compiled);

        public static Roadmap CreateInitial()
        {
            Roadmap map = new Roadmap();
            map.version = SchemaVersion;
            map.updatedAt = "";
            map.source = "通用示例路线图：使用 %USERPROFILE%、%LOCALAPPDATA% 等 Windows 环境变量模板，首次使用请按自己的电脑实际目录修改。";

            // ------------------------------------------------------------------
            // 通用示例路线规则。路径模板支持 Windows 环境变量（如 %USERPROFILE%），
            // 在显示和复制时展开为当前用户的真实路径。
            // ------------------------------------------------------------------
            map.rules.Add(new RuleDefinition
            {
                id = "portable",
                name = "免安装工具（分目录）",
                targetTemplate = @"%USERPROFILE%\Tools\{toolName}\{version}",
                why = @"自带版本目录或子目录的便携工具统一放在用户目录的 Tools\<工具名>\<版本或目录名> 下，升级时新旧版本可以并存，确认新版可用后再清理旧版。",
                nextSteps = new List<string>
                {
                    "直接运行目标目录里的主程序，不要把便携工具拆散或搬到桌面。",
                    "升级时保留旧版本目录，确认新版可用后再删除旧版。",
                    "便携工具通常不需要安装；确认程序来源可信后再运行，不必为了规划路线去写注册表。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "portable-flat",
                name = "免安装工具（单目录）",
                targetTemplate = @"%USERPROFILE%\Tools\{toolName}",
                why = @"单文件或单目录的绿色工具直接放在用户目录的 Tools\<工具名>，下面没有再套一层版本目录。适合没有版本子目录的便携工具。",
                nextSteps = new List<string>
                {
                    "更新前先备份旧版可执行文件；如果新版要求独立版本目录，再改用“免安装工具（分目录）”规则。",
                    "保持绿色便携，把程序和数据放在同一个工具目录里；确认来源可信后再运行。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "steam-game",
                name = "Steam 游戏",
                targetTemplate = @"%ProgramFiles(x86)%\Steam\steamapps\common\{gameName}",
                why = @"Steam 默认游戏库位于 Steam 安装目录的 steamapps\common\<游戏目录名>。如果实际库在其他磁盘，请在“编辑路线图”里把模板改成自己的库路径。",
                nextSteps = new List<string>
                {
                    "通过 Steam 安装、更新或校验游戏，游戏会进入上面模板指向的 common 目录。",
                    "重装系统前保留 steamapps 目录，重新装好 Steam 后识别该库即可免去重新下载。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "other-game",
                name = "非 Steam 游戏（安装目录）",
                targetTemplate = @"%USERPROFILE%\Games\{installPath}",
                why = @"不少游戏厂商会使用自己的多级目录结构。模板用 {installPath} 记录相对于 Games 根目录的实际路径；示例值只是占位，请按启动器中登记的安装位置修改。",
                nextSteps = new List<string>
                {
                    "更新、修复或重装时沿用启动器当前登记的安装位置，不要为了套模板强行移动已经装好的游戏。",
                    "重装系统或清理前保留存档和配置；不要直接删除整个厂商目录，那里可能装着多款游戏。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "game-tool",
                name = "游戏启动器 / 辅助工具",
                targetTemplate = @"%USERPROFILE%\Games\{installPath}",
                why = @"游戏启动器、模组管理器和辅助工具不是游戏本体。按实际安装目录单独登记，避免误当成游戏或误移目录。",
                nextSteps = new List<string>
                {
                    "启动器和辅助工具依赖游戏文件或启动器，更新前先读工具说明，不要随意改目录名或搬到应用目录。",
                    "重装游戏前先备份辅助工具的配置与脚本；确定不再使用后，再通过自带卸载程序或删除对应目录处理。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "installed-app",
                name = "需安装的应用软件",
                targetTemplate = @"%LOCALAPPDATA%\Programs\{category}\{softwareName}",
                categories = new List<string> { "AI", "Cloud", "Dev", "GamePlatform", "IM", "Media", "Network", "Security", "Study", "Utility" },
                why = @"普通桌面应用建议按类别安装到当前用户的 Programs\<类别>\<应用目录>，无需管理员权限，也不需要额外磁盘。示例清单只是规划模板，请改成你电脑上的实际安装目录。",
                nextSteps = new List<string>
                {
                    "新装或重装时在安装向导里把目录改到上面的落点；已经装好且路径正确的软件保持现状，不要为了改路径而重装。",
                    "目录名沿用实际顶层目录名；类别尽量使用已登记的类别，新类别先在“路线规则”里登记。",
                    "有些安装器会在应用目录里再套一层可执行目录，或使用不同的官方英文名，请按实际顶层目录填写。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "chat-data",
                name = "聊天接收文件",
                targetTemplate = @"%USERPROFILE%\Documents\ChatFiles\{client}\Files",
                why = @"聊天接收文件属于重要应用数据，建议集中保存到文档目录的 ChatFiles\<客户端>\Files，便于随文档一起备份，也与软件安装目录分开。示例模板可按需修改。",
                nextSteps = new List<string>
                {
                    "先在聊天客户端设置里确认文件保存位置，再把接收文件迁移到对应目录，避免客户端找不到历史文件。",
                    "重装客户端后先确认文件保存路径仍指向各自 Files 目录，再恢复历史文件。",
                    "清理前确认不是唯一副本；聊天记录和接收文件应定期备份。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "download-content",
                name = "下载内容（文档 / 媒体 / 压缩包 / 网盘）",
                targetTemplate = @"%USERPROFILE%\Downloads",
                why = @"浏览器和下载工具默认把文件保存到当前用户的“下载”文件夹。先落到这里作为收件箱，再按类型归档到安装包、压缩包、文档、媒体或网盘目录。如果你的“下载”位置被重定向，请把此路径改成实际位置。",
                nextSteps = new List<string>
                {
                    "下载后先判断类型：安装包归 Installers，压缩包和镜像归 Archives，文档归 Documents 下对应目录，图片/视频/音频归各自的媒体目录，网盘文件归 Cloud。",
                    "重要文档和个人资料不要长期留在下载收件箱，也不要把整个下载目录当成临时目录清空。",
                    @"默认路径是 %USERPROFILE%\Downloads；如果你在 Windows 设置中改过“下载”位置，请在“编辑路线图”里改成真实目录。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "temp-cache",
                name = "临时缓存",
                targetTemplate = @"%USERPROFILE%\Downloads\Temp\{subfolder}",
                why = @"临时缓存只放可以随时重新生成的临时文件，例如解压、转换或下载过程中的中间文件。示例位置是下载目录下的 Temp\<子目录>，可按需改成专用缓存盘。",
                nextSteps = new List<string>
                {
                    @"下载器的临时目录可以指向 %USERPROFILE%\Downloads\Temp 下单独的 subfolder；修改后重启对应程序生效。",
                    "只清空确认可再生成的缓存或临时文件，不要在临时目录存放唯一副本。",
                    "清理前关闭占用这些文件的程序，避免文件被锁导致清理失败。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "system",
                name = "保留默认位置（系统 / 厂商 / 用户级）",
                targetTemplate = "{path}",
                why = @"系统组件、驱动、需要管理员权限的软件，或只支持官方默认位置的程序，应保留官方默认安装位置，不要为了统一目录而强行搬动。",
                nextSteps = new List<string>
                {
                    "保持现状，不要为了统一目录而重装或硬移这些组件；以后重装仍使用官方默认位置。",
                    "不属于以上情形的普通软件请改走“需安装的应用软件”路线，不要新增默认位置例外。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "fallback",
                name = "其他 / 暂时判断不了",
                targetTemplate = @"%USERPROFILE%\Downloads",
                why = @"以上类型都不属于或暂时判断不了时，先落到默认下载目录，等下次整理时再判断归档或删除。",
                nextSteps = new List<string>
                {
                    "不要在桌面或系统盘临时目录长期存放工作文件；先放下载目录，再按内容类型归档。",
                    "整理时判断文件应归到哪个目录，或删除已经没有价值的下载文件。"
                }
            });
            map.rules.Add(new RuleDefinition
            {
                id = "app-data",
                name = "应用数据（用户数据目录）",
                targetTemplate = @"%APPDATA%\{dataFolder}",
                why = @"应用数据目录通常位于当前用户的 %APPDATA%\<应用名>，用来保存配置、缓存或用户数据。它和应用安装目录是两回事，这里只登记数据位置，不代表程序已经安装。",
                nextSteps = new List<string>
                {
                    "重装应用前先备份需要的配置和用户数据；清理时不要误删仍在使用的文件。",
                    "不要为了省空间直接删除应用数据目录，先确认应用已不需要并已备份可恢复的数据。"
                }
            });

            // ------------------------------------------------------------------
            // 下载位置：Windows 标准用户目录 + 下载归档子目录。
            // ------------------------------------------------------------------
            map.locations.Add(new LocationDefinition
            {
                id = "inbox",
                name = "默认下载入口",
                path = @"%USERPROFILE%\Downloads",
                why = "当前用户的默认下载文件夹，浏览器下载通常直接落在这里。它是收件箱，下载后再按类型归档；如系统改过“下载”位置请修改为真实目录。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "installers",
                name = "软件安装包",
                path = @"%USERPROFILE%\Downloads\Installers",
                why = "集中存放下载的安装程序。软件安装并确认运行稳定后可按需清理；需要时也可自行按月建子目录。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "archives-zip",
                name = "压缩包 / 镜像归档",
                path = @"%USERPROFILE%\Downloads\Archives",
                why = "存放下载的压缩包和镜像文件。解压并确认内容可用后再决定是否保留原始压缩包。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "cloud-archive",
                name = "网盘归档",
                path = @"%USERPROFILE%\Downloads\Cloud",
                why = "存放从网盘客户端下载的资料。下载时仍先进入默认下载目录，再按来源或项目归档到这里。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "documents-pdf",
                name = "文档资料 · PDF",
                path = @"%USERPROFILE%\Documents\PDF",
                why = "PDF 文档归档目录，位于当前用户的文档文件夹下。适合存放说明书、论文和电子资料。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "documents-office",
                name = "文档资料 · Office",
                path = @"%USERPROFILE%\Documents\Office",
                why = "Office 文档归档目录，位于当前用户的文档文件夹下。适合存放表格、演示文稿和文字文档。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "documents-ebook",
                name = "文档资料 · 电子书",
                path = @"%USERPROFILE%\Documents\Ebook",
                why = "电子书归档目录，位于当前用户的文档文件夹下。可按作者或主题再建子目录。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "documents-study",
                name = "学习与个人资料",
                path = @"%USERPROFILE%\Documents\Study",
                why = "存放课程、笔记、参考资料等个人文件。这是示例路径，可按自己的资料目录修改；不要把它当作临时下载清空。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "media-images",
                name = "图片",
                path = @"%USERPROFILE%\Downloads\Media\Images",
                why = @"下载的图片归档目录，位于 Downloads\Media\Images。自己的照片和相册仍建议放在系统“图片”文件夹，这里是下载内容的分类落点。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "media-videos",
                name = "视频",
                path = @"%USERPROFILE%\Downloads\Media\Videos",
                why = @"下载的视频归档目录，位于 Downloads\Media\Videos，适合存放课程视频和下载的视频文件。"
            });
            map.locations.Add(new LocationDefinition
            {
                id = "media-audio",
                name = "音频",
                path = @"%USERPROFILE%\Downloads\Media\Audio",
                why = @"下载的音频归档目录，位于 Downloads\Media\Audio，适合存放下载的音频和录音文件。"
            });

            // ------------------------------------------------------------------
            // 示例应用：一份可编辑的路线图样例，不代表任何电脑的真实安装清单。
            // 普通安装的应用软件（14 项，覆盖全部 10 个示例类别）。
            // ------------------------------------------------------------------
            map.apps.Add(App("weixin", "微信", "installed-app", "inbox",
                new[] { "category", "IM", "softwareName", "Weixin" },
                @"即时通讯应用按类别放在 IM 目录下；聊天接收文件建议单独保存到文档目录下的 ChatFiles\WeChat\Files，便于备份。",
                new[]
                {
                    @"首次登录微信后，在设置里把文件保存位置指向文档目录下的 ChatFiles\WeChat\Files。",
                    "重装前备份聊天记录和收藏内容；本工具只规划路径，不会修改或删除文件。"
                }));
            map.apps.Add(App("qq", "QQ", "installed-app", "inbox",
                new[] { "category", "IM", "softwareName", "QQ" },
                @"QQ 属于即时通讯应用，示例目录名 QQ 与其官方英文名一致；客户端和聊天文件分开保存更便于升级与备份。",
                new string[0]));
            map.apps.Add(App("dingtalk", "钉钉", "installed-app", "inbox",
                new[] { "category", "IM", "softwareName", "DingTalk" },
                @"钉钉归入 IM 类别，示例目录名 DingTalk；如实际安装路径不同，请在“编辑路线图”里修改。",
                new string[0]));
            map.apps.Add(App("steam", "Steam", "installed-app", "inbox",
                new[] { "category", "GamePlatform", "softwareName", "Steam" },
                @"Steam 客户端本体属于游戏平台，安装在 GamePlatform 类别下；游戏库默认位于 Steam 安装目录的 steamapps 下。",
                new[]
                {
                    "保留 Steam 安装目录内的 steamapps；重装 Steam 后可直接识别已有游戏库。"
                }));
            map.apps.Add(App("vscode", "Visual Studio Code", "installed-app", "inbox",
                new[] { "category", "Dev", "softwareName", "VSCode" },
                @"Visual Studio Code 是开发工具，归入 Dev 类别；官方英文名 VSCode 直接作为目录名。",
                new string[0]));
            map.apps.Add(App("git", "Git", "installed-app", "inbox",
                new[] { "category", "Dev", "softwareName", "Git" },
                @"Git 是开发工具，通常安装为 Git 目录；如果安装器在下面再套一层可执行目录，按实际顶层目录修改即可。",
                new string[0]));
            map.apps.Add(App("nodejs", "Node.js", "installed-app", "inbox",
                new[] { "category", "Dev", "softwareName", "nodejs" },
                @"Node.js 是运行时与开发工具，顶层目录名通常为小写 nodejs。",
                new string[0]));
            map.apps.Add(App("ollama", "Ollama", "installed-app", "inbox",
                new[] { "category", "AI", "softwareName", "Ollama" },
                @"Ollama 用于在本机运行大语言模型，归入 AI 类别；模型文件通常很大，建议单独规划空间充足的数据位置。",
                new string[0]));
            map.apps.Add(App("nextcloud", "Nextcloud Desktop", "installed-app", "inbox",
                new[] { "category", "Cloud", "softwareName", "Nextcloud" },
                @"Nextcloud 桌面客户端归入 Cloud 类别；同步目录建议另外选择空间充足的位置，不要与程序目录混在一起。",
                new string[0]));
            map.apps.Add(App("obs-studio", "OBS Studio", "installed-app", "inbox",
                new[] { "category", "Media", "softwareName", "OBSStudio" },
                @"OBS Studio 是音视频录制与直播工具，归入 Media 类别；录制的视频文件通常较大，建议保存到独立目录。",
                new string[0]));
            map.apps.Add(App("filezilla", "FileZilla Client", "installed-app", "inbox",
                new[] { "category", "Network", "softwareName", "FileZilla" },
                @"FileZilla Client 是文件传输工具，归入 Network 类别；安装包若默认使用 Program Files，请按实际位置修改。",
                new string[0]));
            map.apps.Add(App("bitwarden", "Bitwarden", "installed-app", "inbox",
                new[] { "category", "Security", "softwareName", "Bitwarden" },
                @"Bitwarden 是密码管理工具，归入 Security 类别；使用前请通过官方渠道下载并核对签名。",
                new string[0]));
            map.apps.Add(App("anki", "Anki", "installed-app", "inbox",
                new[] { "category", "Study", "softwareName", "Anki" },
                @"Anki 是学习记忆卡片工具，归入 Study 类别；牌组数据会单独保存在用户数据目录，重装前注意备份。",
                new string[0]));
            map.apps.Add(App("7zip", "7-Zip", "installed-app", "inbox",
                new[] { "category", "Utility", "softwareName", "7Zip" },
                @"7-Zip 是压缩工具，归入 Utility 类别；若使用便携版，也可以改走便携工具规则。",
                new string[0]));

            // 便携工具（2 项）。
            map.apps.Add(App("tbtool", "图吧工具箱（便携版）", "portable", "inbox",
                new[] { "toolName", "TBTool", "version", "v1.0" },
                @"硬件检测与系统维护类便携工具，按 <工具名>\<版本目录> 分层存放；升级时可保留旧版本，确认新版稳定后再清理。",
                new string[0]));
            map.apps.Add(App("everything", "Everything（便携版）", "portable-flat", "inbox",
                new[] { "toolName", "Everything" },
                @"单目录的便携文件搜索工具，直接放在 Tools\Everything，无需版本子目录。",
                new string[0]));

            // Steam 游戏（2 项）。
            map.apps.Add(App("stellaris", "Stellaris", "steam-game", "inbox",
                new[] { "gameName", "Stellaris" },
                @"通过 Steam 安装的游戏，实际目录名是 Stellaris，位于 Steam 库的 common 目录下。",
                new string[0]));
            map.apps.Add(App("hollow-knight", "Hollow Knight", "steam-game", "inbox",
                new[] { "gameName", "Hollow Knight" },
                @"Steam 游戏目录名可以包含空格，模板会原样保留；请确认 Steam 库的实际位置与规则模板一致。",
                new string[0]));

            // 非 Steam 游戏与游戏工具（各 1 项示例）。
            map.apps.Add(App("example-game", "示例游戏（非 Steam）", "other-game", "inbox",
                new[] { "installPath", @"ExampleStudio\ExampleGame" },
                @"部分厂商游戏会使用自己的多级目录结构，installPath 记录相对于 Games 根目录的实际路径；请按启动器登记的位置修改。",
                new string[0]));
            map.apps.Add(App("example-game-launcher", "示例游戏启动器", "game-tool", "inbox",
                new[] { "installPath", @"ExampleStudio\Launcher" },
                @"游戏启动器与辅助工具不是游戏本体，单独登记便于区分和备份；示例路径请按实际位置修改。",
                new string[0]));

            // 保留在官方默认位置的系统组件（2 项示例）。
            map.apps.Add(App("chrome", "Google Chrome", "system", "inbox",
                new[] { "path", @"%ProgramFiles%\Google\Chrome\Application" },
                @"Chrome 通常安装在 Program Files 下的官方位置并自动更新，保留默认位置即可。",
                new string[0]));
            map.apps.Add(App("office", "Microsoft Office", "system", "inbox",
                new[] { "path", @"%ProgramFiles%\Microsoft Office" },
                @"Microsoft Office 通常保留在官方默认安装位置；具体版本目录由安装器管理，不需要手动搬移。",
                new string[0]));

            // 应用数据（1 项示例）。
            map.apps.Add(App("example-app-data", "示例应用数据", "app-data", "inbox",
                new[] { "dataFolder", "ExampleApp" },
                @"示例应用数据目录，位于 %APPDATA%\ExampleApp。这里只登记数据位置，不表示应用已经安装。",
                new string[0]));

            return map;
        }

        private static AppDefinition App(string id, string name, string ruleId, string downloadId,
            string[] paramPairs, string extraWhy, string[] extraNext)
        {
            AppDefinition app = new AppDefinition();
            app.id = id;
            app.name = name;
            app.ruleId = ruleId;
            app.downloadId = downloadId;
            for (int i = 0; i + 1 < paramPairs.Length; i += 2)
            {
                app.parameters[paramPairs[i]] = paramPairs[i + 1];
            }
            app.extraWhy = extraWhy ?? "";
            app.extraNext = extraNext == null ? new List<string>() : new List<string>(extraNext);
            return app;
        }

        public static RuleDefinition FindRule(Roadmap map, string id)
        {
            if (map == null || map.rules == null) return null;
            for (int i = 0; i < map.rules.Count; i++)
                if (map.rules[i] != null && map.rules[i].id == id) return map.rules[i];
            return null;
        }

        public static LocationDefinition FindLocation(Roadmap map, string id)
        {
            if (map == null || map.locations == null) return null;
            for (int i = 0; i < map.locations.Count; i++)
                if (map.locations[i] != null && map.locations[i].id == id) return map.locations[i];
            return null;
        }

        public static AppDefinition FindApp(Roadmap map, string id)
        {
            if (map == null || map.apps == null) return null;
            for (int i = 0; i < map.apps.Count; i++)
                if (map.apps[i] != null && map.apps[i].id == id) return map.apps[i];
            return null;
        }

        public static List<string> ExtractPlaceholders(string template)
        {
            List<string> keys = new List<string>();
            if (template == null) return keys;
            MatchCollection matches = PlaceholderRegex.Matches(template);
            for (int i = 0; i < matches.Count; i++)
            {
                string key = matches[i].Groups[1].Value.Trim();
                if (key.Length > 0 && !keys.Contains(key)) keys.Add(key);
            }
            return keys;
        }

        public static string FillTemplate(string template, Dictionary<string, string> values)
        {
            if (template == null) return "";
            return PlaceholderRegex.Replace(template, delegate(Match match)
            {
                string key = match.Groups[1].Value.Trim();
                string value = null;
                if (values != null && values.ContainsKey(key)) value = values[key];
                if (value == null || value.Trim().Length == 0) return match.Value;
                return value;
            });
        }

        public static string GetLocalYearMonth(DateTime now)
        {
            return now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Expands Windows environment variables such as %USERPROFILE% and resolves
        /// the YYYY-MM token. Stored templates keep their portable form; only the
        /// displayed and copied paths are expanded.
        /// </summary>
        public static string ResolvePathTemplate(string value, DateTime now)
        {
            if (value == null) return "";
            string expanded = Environment.ExpandEnvironmentVariables(value);
            return expanded.Replace("YYYY-MM", GetLocalYearMonth(now));
        }

        public static CompiledRoute CompileRoute(Roadmap map, AppDefinition app, DateTime now)
        {
            CompiledRoute route = new CompiledRoute();
            if (map == null || app == null) return route;
            RuleDefinition rule = FindRule(map, app.ruleId);
            LocationDefinition location = FindLocation(map, app.downloadId);
            Dictionary<string, string> values = app.parameters == null
                ? new Dictionary<string, string>()
                : app.parameters;
            route.Rule = rule;
            route.Location = location;
            route.ResolvedMonth = GetLocalYearMonth(now);
            route.LocationRaw = location == null ? "" : (location.path ?? "");
            route.LocationPath = ResolvePathTemplate(route.LocationRaw, now);
            route.LocationDateResolved = route.LocationPath != Environment.ExpandEnvironmentVariables(route.LocationRaw);
            route.CanCopyLocation = route.LocationPath.Trim().Length > 0;

            route.TargetRaw = rule == null ? "" : FillTemplate(rule.targetTemplate, values);
            route.Target = ResolvePathTemplate(route.TargetRaw, now);
            route.TargetDateResolved = route.Target != Environment.ExpandEnvironmentVariables(route.TargetRaw);
            if (rule != null)
            {
                List<string> keys = ExtractPlaceholders(rule.targetTemplate);
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    string value = values.ContainsKey(key) ? values[key] : null;
                    if (value == null || value.Trim().Length == 0) route.MissingParams.Add(key);
                }
            }
            route.CanCopyTarget = route.Target.Trim().Length > 0 && route.MissingParams.Count == 0;

            StringBuilder why = new StringBuilder();
            if (rule != null && !String.IsNullOrWhiteSpace(rule.why)) why.Append(Environment.ExpandEnvironmentVariables(rule.why.Trim()));
            if (!String.IsNullOrWhiteSpace(app.extraWhy))
            {
                if (why.Length > 0) why.Append(" ");
                why.Append(Environment.ExpandEnvironmentVariables(app.extraWhy.Trim()));
            }
            route.Why = why.ToString();
            if (rule != null && rule.nextSteps != null)
            {
                for (int i = 0; i < rule.nextSteps.Count; i++)
                    if (!String.IsNullOrWhiteSpace(rule.nextSteps[i])) route.NextSteps.Add(Environment.ExpandEnvironmentVariables(rule.nextSteps[i].Trim()));
            }
            if (app.extraNext != null)
            {
                for (int i = 0; i < app.extraNext.Count; i++)
                    if (!String.IsNullOrWhiteSpace(app.extraNext[i])) route.NextSteps.Add(Environment.ExpandEnvironmentVariables(app.extraNext[i].Trim()));
            }
            return route;
        }

        public static bool ValidateRoadmap(Roadmap map, out string error)
        {
            error = "";
            if (map == null) { error = "路线图为空。"; return false; }
            if (map.version != SchemaVersion) { error = "路线图版本不兼容。"; return false; }
            if (map.rules == null || map.locations == null || map.apps == null)
            {
                error = "路线图缺少必需的数据集合。";
                return false;
            }
            if (map.rules.Count == 0) { error = "至少需要保留一条路线规则。"; return false; }
            if (map.locations.Count == 0) { error = "至少需要保留一个下载位置。"; return false; }

            HashSet<string> ruleIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < map.rules.Count; i++)
            {
                RuleDefinition rule = map.rules[i];
                if (rule == null || String.IsNullOrWhiteSpace(rule.id) || !ruleIds.Add(rule.id))
                {
                    error = "路线规则缺少唯一编号。";
                    return false;
                }
                if (rule.name == null || rule.targetTemplate == null || rule.why == null)
                {
                    error = "路线规则内容不完整。";
                    return false;
                }
                if (!IsStringList(rule.nextSteps))
                {
                    error = "路线规则的后续步骤格式不正确。";
                    return false;
                }
                if (rule.categories != null && !IsStringList(rule.categories))
                {
                    error = "路线规则的类别清单格式不正确。";
                    return false;
                }
            }

            HashSet<string> locationIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < map.locations.Count; i++)
            {
                LocationDefinition location = map.locations[i];
                if (location == null || String.IsNullOrWhiteSpace(location.id) || !locationIds.Add(location.id))
                {
                    error = "下载位置缺少唯一编号。";
                    return false;
                }
                if (location.name == null || location.path == null || location.why == null || String.IsNullOrWhiteSpace(location.path))
                {
                    error = "下载位置内容不完整。";
                    return false;
                }
            }

            HashSet<string> appIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < map.apps.Count; i++)
            {
                AppDefinition app = map.apps[i];
                if (app == null || String.IsNullOrWhiteSpace(app.id) || !appIds.Add(app.id))
                {
                    error = "应用缺少唯一编号。";
                    return false;
                }
                if (String.IsNullOrWhiteSpace(app.name)) { error = "应用名称不能为空。"; return false; }
                if (app.ruleId == null || !ruleIds.Contains(app.ruleId)) { error = "应用引用了不存在的路线规则。"; return false; }
                if (app.downloadId == null || !locationIds.Contains(app.downloadId)) { error = "应用引用了不存在的下载位置。"; return false; }
                if (app.parameters == null) { error = "应用缺少参数。"; return false; }
                foreach (KeyValuePair<string, string> pair in app.parameters)
                {
                    if (pair.Key == null || pair.Value == null) { error = "应用参数格式不正确。"; return false; }
                }
                if (app.extraWhy != null && !(app.extraWhy is string)) { error = "应用补充说明格式不正确。"; return false; }
                if (app.extraNext != null && !IsStringList(app.extraNext)) { error = "应用额外步骤格式不正确。"; return false; }
            }
            return true;
        }

        private static bool IsStringList(List<string> values)
        {
            if (values == null) return false;
            for (int i = 0; i < values.Count; i++) if (values[i] == null) return false;
            return true;
        }

        public static AppDefinition CloneApp(AppDefinition app) { return app == null ? null : app.Clone(); }

        public static List<string> SplitLines(string text)
        {
            List<string> lines = new List<string>();
            if (text == null) return lines;
            string[] pieces = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < pieces.Length; i++)
            {
                string value = pieces[i].Trim();
                if (value.Length > 0) lines.Add(value);
            }
            return lines;
        }

        public static List<string> SplitCategories(string text)
        {
            List<string> categories = new List<string>();
            if (text == null) return categories;
            string[] pieces = Regex.Split(text, @"[,，\r\n]+");
            for (int i = 0; i < pieces.Length; i++)
            {
                string value = pieces[i].Trim();
                if (value.Length > 0 && !categories.Contains(value)) categories.Add(value);
            }
            return categories;
        }

        public static string MakeId(string prefix, IEnumerable<string> existingIds)
        {
            HashSet<string> taken = new HashSet<string>(existingIds ?? new string[0], StringComparer.Ordinal);
            string id;
            do
            {
                id = prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            } while (taken.Contains(id));
            return id;
        }
    }

    public static class JsonCodec
    {
        public static string Serialize(object value)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = Int32.MaxValue;
            return serializer.Serialize(value);
        }

        public static T Deserialize<T>(string json) where T : class
        {
            if (String.IsNullOrWhiteSpace(json)) return null;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = Int32.MaxValue;
            return serializer.Deserialize<T>(json);
        }

        public static T Clone<T>(T value) where T : class
        {
            if (value == null) return null;
            return Deserialize<T>(Serialize(value));
        }
    }

    /// <summary>
    /// Owns the local editable roadmap. A portable EXE keeps its data in
    /// %APPDATA%\DownloadRoutePlanner (or --data-dir for portable/test use).
    /// </summary>
    public class RoadmapStore
    {
        public string DataDirectory { get; private set; }
        public string FilePath { get; private set; }
        public Roadmap State { get; private set; }
        public string LoadWarning { get; private set; }
        public string LastSaveError { get; private set; }

        public RoadmapStore(string dataDirectory)
        {
            if (String.IsNullOrWhiteSpace(dataDirectory))
            {
                dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DownloadRoutePlanner");
            }
            DataDirectory = Path.GetFullPath(dataDirectory);
            FilePath = Path.Combine(DataDirectory, "roadmap.json");
            LoadWarning = "";
            LastSaveError = "";
            State = RoadmapEngine.CreateInitial();
        }

        public static string DefaultDataDirectory()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DownloadRoutePlanner");
        }

        public void Load()
        {
            LoadWarning = "";
            if (!File.Exists(FilePath))
            {
                State = RoadmapEngine.CreateInitial();
                return;
            }
            try
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                Roadmap loaded = JsonCodec.Deserialize<Roadmap>(json);
                string error;
                if (!RoadmapEngine.ValidateRoadmap(loaded, out error))
                {
                    State = RoadmapEngine.CreateInitial();
                    LoadWarning = "本地路线图无法使用，已载入初始路线图。" + (String.IsNullOrEmpty(error) ? "" : "（" + error + "）");
                    return;
                }
                Normalize(loaded);
                State = loaded;
            }
            catch (Exception ex)
            {
                State = RoadmapEngine.CreateInitial();
                LoadWarning = "读取本地路线图失败，已载入初始路线图。" + ex.Message;
            }
        }

        private static void Normalize(Roadmap loaded)
        {
            loaded.updatedAt = loaded.updatedAt ?? "";
            loaded.source = loaded.source ?? RoadmapEngine.CreateInitial().source;
            for (int i = 0; i < loaded.rules.Count; i++)
            {
                if (loaded.rules[i].nextSteps == null) loaded.rules[i].nextSteps = new List<string>();
            }
            for (int i = 0; i < loaded.apps.Count; i++)
            {
                if (loaded.apps[i].extraWhy == null) loaded.apps[i].extraWhy = "";
                if (loaded.apps[i].extraNext == null) loaded.apps[i].extraNext = new List<string>();
            }
        }

        public bool Save()
        {
            LastSaveError = "";
            try
            {
                Directory.CreateDirectory(DataDirectory);
                string json = JsonCodec.Serialize(State);
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    File.Replace(temp, FilePath, null);
                }
                else
                {
                    File.Move(temp, FilePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                LastSaveError = ex.Message;
                return false;
            }
        }

        public bool Commit()
        {
            State.updatedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            return Save();
        }

        public bool ResetToInitial()
        {
            State = RoadmapEngine.CreateInitial();
            return Commit();
        }
    }
}
