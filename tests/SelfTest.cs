using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DownloadRoutePlanner
{
    /// <summary>
    /// Dependency-free self checks, run with:
    ///   DownloadRoutePlanner.exe --self-test report.txt
    /// A report file is used because the release EXE is a Windows GUI binary.
    /// </summary>
    public static class SelfTest
    {
        private static int passed;
        private static int failed;
        private static readonly List<string> lines = new List<string>();
        private static readonly DateTime Dec2026 = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Local);
        private static readonly DateTime Jan2027 = new DateTime(2027, 1, 5, 9, 30, 0, DateTimeKind.Local);

        private static string Env(string template)
        {
            return Environment.ExpandEnvironmentVariables(template);
        }

        public static int Run(string reportPath)
        {
            passed = 0;
            failed = 0;
            lines.Clear();
            // Keep the test sandbox beside the report. Some locked-down Windows
            // sessions deny access to the shared %TEMP% directory even though
            // the application's own folder is writable.
            string reportDir = String.IsNullOrWhiteSpace(reportPath)
                ? AppDomain.CurrentDomain.BaseDirectory
                : Path.GetDirectoryName(Path.GetFullPath(reportPath));
            if (String.IsNullOrEmpty(reportDir)) reportDir = AppDomain.CurrentDomain.BaseDirectory;
            string tempRoot = Path.Combine(reportDir, "drp_selftest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempRoot);
                TestInitialData();
                TestRoutes();
                TestSampleRoutes();
                TestRulesAndDates();
                TestManualChangesAndMissingParams();
                TestCloneAndJson();
                TestValidation();
                TestPersistence(tempRoot);
                TestTextHelpers();
                TestAiRouting();
                TestAiSettings(tempRoot);
            }
            catch (Exception ex)
            {
                failed++;
                lines.Add("FAIL unexpected exception: " + ex);
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
            lines.Add(failed == 0 ? "ALL " + passed + " CHECKS PASSED" : "FAILED " + failed + " OF " + (passed + failed) + " CHECKS");
            string report = String.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine;
            if (!String.IsNullOrWhiteSpace(reportPath))
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(reportPath));
                if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(reportPath, report, new UTF8Encoding(false));
            }
            return failed == 0 ? 0 : 1;
        }

        private static void Check(string name, bool condition, string detail)
        {
            if (condition)
            {
                passed++;
                lines.Add("  ok  " + name);
            }
            else
            {
                failed++;
                lines.Add("  FAIL " + name + (String.IsNullOrEmpty(detail) ? "" : " :: " + detail));
            }
        }

        private static void Equal<T>(string name, T expected, T actual)
        {
            Check(name, EqualityComparer<T>.Default.Equals(expected, actual), "expected [" + expected + "] actual [" + actual + "]");
        }

        private static void TestInitialData()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            Equal("initial sample apps count", 23, map.apps.Count);
            Equal("initial locations count", 11, map.locations.Count);
            Equal("initial rules count", 12, map.rules.Count);
            string error;
            Check("initial roadmap is valid", RoadmapEngine.ValidateRoadmap(map, out error), error);
            RuleDefinition installed = RoadmapEngine.FindRule(map, "installed-app");
            Equal("installed-app registers ten example categories", 10, installed.categories.Count);
            Check("AI category registered", installed.categories.Contains("AI"), "");
            Check("Dev category registered", installed.categories.Contains("Dev"), "");
            Check("GamePlatform category registered", installed.categories.Contains("GamePlatform"), "");
            Check("Network category registered", installed.categories.Contains("Network"), "");
            Equal("installed-app template uses per-user Programs", @"%LOCALAPPDATA%\Programs\{category}\{softwareName}", installed.targetTemplate);
            Equal("portable template uses Tools under the user profile", @"%USERPROFILE%\Tools\{toolName}\{version}", RoadmapEngine.FindRule(map, "portable").targetTemplate);
            Equal("steam-game template points at the default Steam common folder", @"%ProgramFiles(x86)%\Steam\steamapps\common\{gameName}", RoadmapEngine.FindRule(map, "steam-game").targetTemplate);
            Equal("other-game template uses Games under the user profile", @"%USERPROFILE%\Games\{installPath}", RoadmapEngine.FindRule(map, "other-game").targetTemplate);
            Equal("game-tool template uses Games under the user profile", @"%USERPROFILE%\Games\{installPath}", RoadmapEngine.FindRule(map, "game-tool").targetTemplate);
            Equal("chat-data template separates chat files from apps", @"%USERPROFILE%\Documents\ChatFiles\{client}\Files", RoadmapEngine.FindRule(map, "chat-data").targetTemplate);
            Equal("temp-cache template lives under Downloads\\Temp", @"%USERPROFILE%\Downloads\Temp\{subfolder}", RoadmapEngine.FindRule(map, "temp-cache").targetTemplate);
            Equal("app-data template uses roaming app data", @"%APPDATA%\{dataFolder}", RoadmapEngine.FindRule(map, "app-data").targetTemplate);
            Equal("inbox location is stored as a portable environment template", @"%USERPROFILE%\Downloads", RoadmapEngine.FindLocation(map, "inbox").path);
            Equal("default rules contain no YYYY-MM folder", 0, map.locations.FindAll(delegate(LocationDefinition l) { return l.path != null && l.path.Contains("YYYY-MM"); }).Count);
            Equal("Weixin app name", "微信", RoadmapEngine.FindApp(map, "weixin").name);
            Equal("TBTool version parameter", "v1.0", RoadmapEngine.FindApp(map, "tbtool").parameters["version"]);
            Check("all default path templates are environment based", map.rules.TrueForAll(delegate(RuleDefinition r) { return r.targetTemplate.StartsWith("%") || r.targetTemplate == "{path}"; }) && map.locations.TrueForAll(delegate(LocationDefinition l) { return l.path.StartsWith("%"); }), "");
            Check("no DSH-specific rule remains in the generic sample", RoadmapEngine.FindRule(map, "dsh-config") == null, "");
            Check("no hardcoded user profile path is baked into default data", !JsonCodec.Serialize(map).Contains(@"C:\\Users\\") && !JsonCodec.Serialize(map).Contains(".credentials"), "");
            Check("example includes all eight rule groups", new HashSet<string>(map.apps.ConvertAll(delegate(AppDefinition a) { return a.ruleId; }).ToArray()).Count == 8, "");
            Check("all app rule and location references exist", map.apps.TrueForAll(delegate(AppDefinition a) { return RoadmapEngine.FindRule(map, a.ruleId) != null && RoadmapEngine.FindLocation(map, a.downloadId) != null; }), "");
        }

        private static void TestRoutes()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            CompiledRoute tbtool = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "tbtool"), Dec2026);
            Equal("TBTool download path expands to the current user's Downloads", Env(@"%USERPROFILE%\Downloads"), tbtool.LocationPath);
            Equal("TBTool target expands environment variables", Env(@"%USERPROFILE%\Tools\TBTool\v1.0"), tbtool.Target);
            Check("environment expansion alone does not mark a month note", !tbtool.LocationDateResolved && !tbtool.TargetDateResolved, "");
            Check("TBTool copy allowed", tbtool.CanCopyTarget && tbtool.CanCopyLocation, "");
            Equal("TBTool missing params empty", 0, tbtool.MissingParams.Count);
            Check("stored template keeps its portable form", RoadmapEngine.FindLocation(map, "inbox").path == @"%USERPROFILE%\Downloads", "");

            CompiledRoute weixin = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "weixin"), Dec2026);
            Equal("Weixin install target expands to per-user Programs", Env(@"%LOCALAPPDATA%\Programs\IM\Weixin"), weixin.Target);
            Check("Weixin chat destination in steps is clear", String.Join(" ", weixin.NextSteps.ToArray()).Contains(@"ChatFiles\WeChat\Files"), "");
            Check("Weixin has at least five next steps", weixin.NextSteps.Count >= 5, "count=" + weixin.NextSteps.Count);
            Equal("raw location stays a template", @"%USERPROFILE%\Downloads", weixin.LocationRaw);
            Equal("compiled location is expanded for display and copy", Env(@"%USERPROFILE%\Downloads"), weixin.LocationPath);
            Check("expanded default location needs no month substitution", !weixin.LocationDateResolved, "");

            CompiledRoute steam = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "steam"), Dec2026);
            Equal("Steam app target", Env(@"%LOCALAPPDATA%\Programs\GamePlatform\Steam"), steam.Target);
            Check("Steam note points to its steamapps library", steam.Why.Contains("steamapps") && String.Join(" ", steam.NextSteps.ToArray()).Contains("steamapps"), "");

            CompiledRoute chrome = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "chrome"), Dec2026);
            Equal("Chrome keeps its default Program Files location", Env(@"%ProgramFiles%\Google\Chrome\Application"), chrome.Target);

            CompiledRoute appData = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "example-app-data"), Dec2026);
            Equal("App data target expands roaming app data", Env(@"%APPDATA%\ExampleApp"), appData.Target);

            AppDefinition game = new AppDefinition();
            game.id = "example-game-route";
            game.name = "示例非平台游戏";
            game.ruleId = "other-game";
            game.downloadId = "inbox";
            game.parameters["installPath"] = @"ExampleStudio\DemoGame";
            CompiledRoute gameRoute = RoadmapEngine.CompileRoute(map, game, Dec2026);
            Equal("Other game target", Env(@"%USERPROFILE%\Games\ExampleStudio\DemoGame"), gameRoute.Target);

            AppDefinition steamLib = new AppDefinition();
            steamLib.id = "example-steam-game";
            steamLib.name = "Steam 游戏库示例";
            steamLib.ruleId = "steam-game";
            steamLib.downloadId = "inbox";
            steamLib.parameters["gameName"] = "Stellaris";
            CompiledRoute libraryRoute = RoadmapEngine.CompileRoute(map, steamLib, Dec2026);
            Equal("Steam library rule target", Env(@"%ProgramFiles(x86)%\Steam\steamapps\common\Stellaris"), libraryRoute.Target);
            Equal("Steam game resolves with gameName", 0, libraryRoute.MissingParams.Count);
            AppDefinition missingGameName = new AppDefinition { id = "example-missing", name = "缺游戏名", ruleId = "steam-game", downloadId = "inbox" };
            Check("Steam game without gameName is flagged", RoadmapEngine.CompileRoute(map, missingGameName, Dec2026).MissingParams.Contains("gameName"), "");
        }

        private static void TestSampleRoutes()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            string[,] expected = new string[,]
            {
                { "weixin", @"%LOCALAPPDATA%\Programs\IM\Weixin" },
                { "qq", @"%LOCALAPPDATA%\Programs\IM\QQ" },
                { "dingtalk", @"%LOCALAPPDATA%\Programs\IM\DingTalk" },
                { "steam", @"%LOCALAPPDATA%\Programs\GamePlatform\Steam" },
                { "vscode", @"%LOCALAPPDATA%\Programs\Dev\VSCode" },
                { "git", @"%LOCALAPPDATA%\Programs\Dev\Git" },
                { "nodejs", @"%LOCALAPPDATA%\Programs\Dev\nodejs" },
                { "ollama", @"%LOCALAPPDATA%\Programs\AI\Ollama" },
                { "nextcloud", @"%LOCALAPPDATA%\Programs\Cloud\Nextcloud" },
                { "obs-studio", @"%LOCALAPPDATA%\Programs\Media\OBSStudio" },
                { "filezilla", @"%LOCALAPPDATA%\Programs\Network\FileZilla" },
                { "bitwarden", @"%LOCALAPPDATA%\Programs\Security\Bitwarden" },
                { "anki", @"%LOCALAPPDATA%\Programs\Study\Anki" },
                { "7zip", @"%LOCALAPPDATA%\Programs\Utility\7Zip" },
                { "tbtool", @"%USERPROFILE%\Tools\TBTool\v1.0" },
                { "everything", @"%USERPROFILE%\Tools\Everything" },
                { "stellaris", @"%ProgramFiles(x86)%\Steam\steamapps\common\Stellaris" },
                { "hollow-knight", @"%ProgramFiles(x86)%\Steam\steamapps\common\Hollow Knight" },
                { "example-game", @"%USERPROFILE%\Games\ExampleStudio\ExampleGame" },
                { "example-game-launcher", @"%USERPROFILE%\Games\ExampleStudio\Launcher" },
                { "chrome", @"%ProgramFiles%\Google\Chrome\Application" },
                { "office", @"%ProgramFiles%\Microsoft Office" },
                { "example-app-data", @"%APPDATA%\ExampleApp" }
            };
            Check("every sample app is covered by the expected-target table", expected.GetLength(0) == map.apps.Count, "table=" + expected.GetLength(0) + " apps=" + map.apps.Count);
            int mismatches = 0;
            string mismatchDetail = "";
            for (int i = 0; i < expected.GetLength(0); i++)
            {
                string id = expected[i, 0];
                AppDefinition app = RoadmapEngine.FindApp(map, id);
                if (app == null) { mismatches++; mismatchDetail += id + " missing; "; continue; }
                CompiledRoute route = RoadmapEngine.CompileRoute(map, app, Dec2026);
                string wanted = Env(expected[i, 1]);
                if (route.Target != wanted) { mismatches++; mismatchDetail += id + ":[" + route.Target + "] wanted [" + wanted + "]; "; }
            }
            Check("all 23 sample apps compile to expanded expected paths", mismatches == 0, mismatchDetail);

            int unresolved = 0;
            string unresolvedDetail = "";
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < map.apps.Count; i++)
            {
                AppDefinition app = map.apps[i];
                if (!ids.Add(app.id)) { unresolved++; unresolvedDetail += "dup:" + app.id + "; "; }
                CompiledRoute route = RoadmapEngine.CompileRoute(map, app, Dec2026);
                if (!route.CanCopyTarget || !route.CanCopyLocation || route.MissingParams.Count > 0 || route.Target.Contains("{") || route.Target.Contains("}") || route.Target.Contains("%") || route.LocationPath.Contains("%"))
                {
                    unresolved++;
                    unresolvedDetail += app.id + ":" + route.Target + "; ";
                }
                if (route.LocationPath != Env(@"%USERPROFILE%\Downloads")) { unresolved++; unresolvedDetail += app.id + " location:" + route.LocationPath + "; "; }
            }
            Check("every app id is unique and every route is complete and copyable", unresolved == 0, unresolvedDetail);

            RuleDefinition installed = RoadmapEngine.FindRule(map, "installed-app");
            Check("installed-app sample covers all registered categories", map.apps.Exists(delegate(AppDefinition a) { return a.ruleId == "installed-app" && a.parameters["category"] == "Network"; }) && map.apps.Exists(delegate(AppDefinition a) { return a.ruleId == "installed-app" && a.parameters["category"] == "Study"; }), "");
            Check("nested vendor folder names are accepted", RoadmapEngine.FindRule(map, "installed-app").targetTemplate.Contains("{softwareName}") && RoadmapEngine.CompileRoute(map, new AppDefinition { id = "nested", name = "嵌套示例", ruleId = "installed-app", downloadId = "inbox", parameters = new Dictionary<string, string> { { "category", "Utility" }, { "softwareName", @"Vendor\App" } } }, Dec2026).Target == Env(@"%LOCALAPPDATA%\Programs\Utility\Vendor\App"), "");
            Check("system rule leaves the default location intact", RoadmapEngine.FindRule(map, "system").targetTemplate == "{path}" && RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "chrome"), Dec2026).Target == Env(@"%ProgramFiles%\Google\Chrome\Application"), "");
            Check("download-content and fallback start at expanded Downloads", RoadmapEngine.FindRule(map, "download-content").targetTemplate == @"%USERPROFILE%\Downloads" && RoadmapEngine.FindRule(map, "fallback").targetTemplate == @"%USERPROFILE%\Downloads" && RoadmapEngine.CompileRoute(map, new AppDefinition { id = "unknown", name = "未知", ruleId = "fallback", downloadId = "inbox" }, Dec2026).Target == Env(@"%USERPROFILE%\Downloads"), "");

            // Editor grouping for the sample data: 8 app rule groups and 4 location parent folders
            // (the user profile for Downloads itself, Downloads, Documents, and Downloads\Media).
            HashSet<string> appRuleGroups = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < map.apps.Count; i++) appRuleGroups.Add(map.apps[i].ruleId);
            Equal("sample apps occupy 8 rule groups", 8, appRuleGroups.Count);
            HashSet<string> locationParents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < map.locations.Count; i++)
            {
                string p = Env(map.locations[i].path);
                int slash = p.LastIndexOf('\\');
                if (slash > 2) locationParents.Add(p.Substring(0, slash));
            }
            Equal("sample locations occupy 4 parent folders", 4, locationParents.Count);
        }

        private static void TestRulesAndDates()
        {
            Equal("December month", "2026-12", RoadmapEngine.GetLocalYearMonth(Dec2026));
            Equal("January month", "2027-01", RoadmapEngine.GetLocalYearMonth(Jan2027));
            Equal("Month token resolved for January", @"F:\Downloads\Inbox\2027-01", RoadmapEngine.ResolvePathTemplate(@"F:\Downloads\Inbox\YYYY-MM", Jan2027));
            Equal("Environment variables resolve before month tokens", Env(@"%USERPROFILE%\Downloads\Inbox\2027-01"), RoadmapEngine.ResolvePathTemplate(@"%USERPROFILE%\Downloads\Inbox\YYYY-MM", Jan2027));
            Equal("Repeated month token resolved", "2027-01-2027-01", RoadmapEngine.ResolvePathTemplate("YYYY-MM-YYYY-MM", Jan2027));
            Equal("Unknown placeholders stay readable", @"E:\Apps\{category}", RoadmapEngine.ResolvePathTemplate(@"E:\Apps\{category}", Jan2027));
            Equal("Null template resolves to empty", "", RoadmapEngine.ResolvePathTemplate(null, Jan2027));

            Roadmap map = RoadmapEngine.CreateInitial();
            Equal("Default expanded route has no month substitution note", false, RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "weixin"), Dec2026).LocationDateResolved);
            RoadmapEngine.FindLocation(map, "inbox").path = @"%USERPROFILE%\Downloads\Inbox\YYYY-MM";
            CompiledRoute withMonth = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "weixin"), Dec2026);
            Equal("Month token after an environment variable resolves", Env(@"%USERPROFILE%\Downloads\Inbox\2026-12"), withMonth.LocationPath);
            Check("Month token after an environment variable is marked as a date note", withMonth.LocationDateResolved, "");
            Check("Stored month template remains unexpanded", RoadmapEngine.FindLocation(map, "inbox").path == @"%USERPROFILE%\Downloads\Inbox\YYYY-MM", "");

            List<string> keys = RoadmapEngine.ExtractPlaceholders(@"E:\Apps\{category}\{softwareName}\{category}");
            Check("Unique placeholders extracted in order", keys.Count == 2 && keys[0] == "category" && keys[1] == "softwareName", String.Join(",", keys.ToArray()));
            Equal("FillTemplate missing key stays untouched", @"X:ok:{missing}", RoadmapEngine.FillTemplate("X:{a}:{missing}", new Dictionary<string, string> { { "a", "ok" } }));
            Equal("FillTemplate blank value stays untouched", "X:{a}", RoadmapEngine.FillTemplate("X:{a}", new Dictionary<string, string> { { "a", "  " } }));
            Equal("FillTemplate null input", "", RoadmapEngine.FillTemplate(null, null));
        }

        private static void TestManualChangesAndMissingParams()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            RuleDefinition installed = RoadmapEngine.FindRule(map, "installed-app");
            installed.targetTemplate = @"E:\Apps\{category}\{softwareName}";
            Equal("Rule edit recompiles every installed app", @"E:\Apps\IM\Weixin", RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "weixin"), Dec2026).Target);
            installed.targetTemplate = @"F:\Drag\{category}\{softwareName}";

            LocationDefinition inbox = RoadmapEngine.FindLocation(map, "inbox");
            inbox.path = @"G:\Downloads\Inbox\YYYY-MM";
            CompiledRoute moved = RoadmapEngine.CompileRoute(map, RoadmapEngine.FindApp(map, "weixin"), Dec2026);
            Equal("Location edit resolves new template", @"G:\Downloads\Inbox\2026-12", moved.LocationPath);
            Equal("Location data keeps its template", @"G:\Downloads\Inbox\YYYY-MM", inbox.path);

            AppDefinition weixin = RoadmapEngine.FindApp(map, "weixin");
            weixin.parameters["softwareName"] = "WeixinTest";
            weixin.extraNext.Add("手动添加的步骤");
            CompiledRoute editedApp = RoadmapEngine.CompileRoute(map, weixin, Dec2026);
            Equal("Manual app parameter reflected", @"F:\Drag\IM\WeixinTest", editedApp.Target);
            Check("Manual app step reflected", editedApp.NextSteps.Contains("手动添加的步骤"), "");

            map = RoadmapEngine.CreateInitial();
            installed = RoadmapEngine.FindRule(map, "installed-app");
            installed.targetTemplate = @"%LOCALAPPDATA%\Programs\{category}\{softwareName}\{department}";
            weixin = RoadmapEngine.FindApp(map, "weixin");
            CompiledRoute incomplete = RoadmapEngine.CompileRoute(map, weixin, Dec2026);
            Check("Missing placeholder reported", incomplete.MissingParams.Count == 1 && incomplete.MissingParams[0] == "department", String.Join(",", incomplete.MissingParams.ToArray()));
            Check("Incomplete target cannot be copied", !incomplete.CanCopyTarget, "");
            Check("Incomplete raw target shows placeholder", incomplete.Target.Contains("{department}"), incomplete.Target);
            weixin.parameters["department"] = "Core";
            CompiledRoute complete = RoadmapEngine.CompileRoute(map, weixin, Dec2026);
            Equal("Filled placeholder completes target", Env(@"%LOCALAPPDATA%\Programs\IM\Weixin\Core"), complete.Target);
            Check("Completed target can be copied", complete.CanCopyTarget && complete.MissingParams.Count == 0, "");
            RuleDefinition fallback = RoadmapEngine.FindRule(map, "fallback");
            fallback.targetTemplate = @"H:\Downloads\Inbox\YYYY-MM";
            AppDefinition unknown = new AppDefinition { id = "x", name = "未知", ruleId = "fallback", downloadId = "inbox" };
            Equal("Month token inside target also resolves", @"H:\Downloads\Inbox\2026-12", RoadmapEngine.CompileRoute(map, unknown, Dec2026).Target);
        }

        private static void TestCloneAndJson()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            Roadmap copy = JsonCodec.Clone(map);
            copy.rules[0].name = "changed locally";
            copy.apps[0].parameters["softwareName"] = "Changed";
            Check("JSON clone is deeply isolated", map.rules[0].name != "changed locally" && map.apps[0].parameters["softwareName"] == "Weixin", "");
            Roadmap edited = RoadmapEngine.CreateInitial();
            RoadmapEngine.FindRule(edited, "installed-app").categories.Add("Design");
            RoadmapEngine.FindApp(edited, "weixin").parameters["category"] = "Design";
            edited.updatedAt = "2026-12-20T12:00:00.0000000+08:00";
            Roadmap roundTrip = JsonCodec.Deserialize<Roadmap>(JsonCodec.Serialize(edited));
            string error;
            Check("Edited roadmap survives JSON round-trip", RoadmapEngine.ValidateRoadmap(roundTrip, out error) &&
                RoadmapEngine.FindRule(roundTrip, "installed-app").categories.Contains("Design") &&
                RoadmapEngine.CompileRoute(roundTrip, roundTrip.apps[0], Dec2026).Target == Env(@"%LOCALAPPDATA%\Programs\Design\Weixin") &&
                roundTrip.updatedAt == edited.updatedAt, error ?? "");
        }

        private static void TestValidation()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            string error;
            map.version = 2;
            Check("Wrong schema version rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
            map = RoadmapEngine.CreateInitial();
            map.apps.Clear();
            Check("Empty apps list is a valid saved state", RoadmapEngine.ValidateRoadmap(map, out error), error);
            map = RoadmapEngine.CreateInitial();
            map.rules.Add(map.rules[0]);
            Check("Duplicate rule id rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
            map = RoadmapEngine.CreateInitial();
            map.apps[0].ruleId = "missing-rule";
            Check("Dangling rule reference rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
            map = RoadmapEngine.CreateInitial();
            map.apps[0].downloadId = "missing-location";
            Check("Dangling download reference rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
            map = RoadmapEngine.CreateInitial();
            map.locations = null;
            Check("Missing collection rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
            map = RoadmapEngine.CreateInitial();
            map.apps[0].parameters = null;
            Check("Missing app parameters rejected", !RoadmapEngine.ValidateRoadmap(map, out error), "");
        }

        private static void TestPersistence(string tempRoot)
        {
            string dir = Path.Combine(tempRoot, "store");
            RoadmapStore store = new RoadmapStore(dir);
            store.Load();
            Equal("Missing data file loads initial sample apps", 23, store.State.apps.Count);
            Check("No file is written before an edit", !File.Exists(store.FilePath), "");
            RoadmapEngine.FindLocation(store.State, "inbox").path = @"I:\Downloads\Friendly\YYYY-MM";
            RoadmapEngine.FindRule(store.State, "installed-app").categories.Add("Design");
            AppDefinition added = new AppDefinition
            {
                id = "app-wps",
                name = "WPS Office",
                ruleId = "installed-app",
                downloadId = "inbox",
                extraWhy = "手动添加"
            };
            added.parameters["category"] = "Design";
            added.parameters["softwareName"] = "WPS";
            store.State.apps.Add(added);
            Check("Store commit saves edited roadmap", store.Commit(), store.LastSaveError);
            Check("Saved roadmap file exists", File.Exists(store.FilePath), "");
            Check("Atomic save leaves no temp file", !File.Exists(store.FilePath + ".tmp"), "");
            RoadmapStore reloaded = new RoadmapStore(dir);
            reloaded.Load();
            Check("Reloaded store reports no warning", String.IsNullOrEmpty(reloaded.LoadWarning), reloaded.LoadWarning ?? "");
            Equal("Saved app count persists", 24, reloaded.State.apps.Count);
            Equal("Saved WPS route persists", Env(@"%LOCALAPPDATA%\Programs\Design\WPS"), RoadmapEngine.CompileRoute(reloaded.State, RoadmapEngine.FindApp(reloaded.State, "app-wps"), Dec2026).Target);
            Equal("Saved location template persists", @"I:\Downloads\Friendly\YYYY-MM", RoadmapEngine.FindLocation(reloaded.State, "inbox").path);
            Check("Saved updatedAt is populated", !String.IsNullOrWhiteSpace(reloaded.State.updatedAt), "");

            reloaded.State.apps.Clear();
            Check("Deleting every app persists empty list", reloaded.Commit(), reloaded.LastSaveError);
            RoadmapStore emptyReload = new RoadmapStore(dir);
            emptyReload.Load();
            Equal("Deleted apps stay deleted after reload", 0, emptyReload.State.apps.Count);

            emptyReload.ResetToInitial();
            RoadmapStore resetReload = new RoadmapStore(dir);
            resetReload.Load();
            Equal("Reset restores 23 sample apps", 23, resetReload.State.apps.Count);
            Check("Reset restores the portable inbox template", RoadmapEngine.FindLocation(resetReload.State, "inbox").path == @"%USERPROFILE%\Downloads", "");
            Check("Reset removes the added Design category", !RoadmapEngine.FindRule(resetReload.State, "installed-app").categories.Contains("Design"), "");

            string badDir = Path.Combine(tempRoot, "bad");
            Directory.CreateDirectory(badDir);
            File.WriteAllText(Path.Combine(badDir, "roadmap.json"), "{not valid json", new UTF8Encoding(false));
            RoadmapStore bad = new RoadmapStore(badDir);
            bad.Load();
            Equal("Corrupt data falls back to initial", 23, bad.State.apps.Count);
            Check("Corrupt data warns the user", !String.IsNullOrEmpty(bad.LoadWarning), "");
        }

        private static void TestTextHelpers()
        {
            List<string> textLines = RoadmapEngine.SplitLines("第一行\r\n\r\n第二行\n 第三行 ");
            Check("Step lines split and trim", textLines.Count == 3 && textLines[0] == "第一行" && textLines[2] == "第三行", String.Join("|", textLines.ToArray()));
            List<string> cats = RoadmapEngine.SplitCategories("Dev, AI，Design\nOffice,Dev");
            Check("Chinese and English category separators supported", cats.Count == 4 && cats.Contains("Dev") && cats.Contains("Design") && cats.Contains("Office"), String.Join("|", cats.ToArray()));
            string id = RoadmapEngine.MakeId("app", new string[] { "weixin" });
            Check("Generated id is unique and readable", id.StartsWith("app-") && id != "weixin" && id.Length > 8, id);
        }

        private static bool AiRejects(string raw, Roadmap map, string messagePart)
        {
            try
            {
                AiRouteAdvisor.ParseAndValidate(raw, map, "示例应用");
                return false;
            }
            catch (AiServiceException ex)
            {
                return ex.Message.Contains(messagePart);
            }
        }

        private static void TestAiRouting()
        {
            Roadmap map = RoadmapEngine.CreateInitial();
            string systemPrompt = AiRouteAdvisor.BuildSystemPrompt();
            string userPrompt = AiRouteAdvisor.BuildUserPrompt(map, "刚下载了一个新软件安装包，应该装到哪里？");
            Check("AI system prompt requires one JSON object only", systemPrompt.Contains("只输出一个合法 JSON") && systemPrompt.Contains("ruleId") && systemPrompt.Contains("downloadId"), "");
            Check("AI prompt forbids inventing rules or categories", systemPrompt.Contains("不得编造规则") && systemPrompt.Contains("必须原样来自该规则的已登记类别清单"), "");
            Check("AI system prompt explains route placeholders", systemPrompt.Contains("{installPath}") || systemPrompt.Contains("installPath"), "");
            Check("AI prompt defers to the live roadmap instead of hardcoded drives", !systemPrompt.Contains("D:\\") && systemPrompt.Contains("路线图 JSON 为准"), "");
            bool allRules = true, allLocations = true;
            for (int i = 0; i < map.rules.Count; i++) if (!userPrompt.Contains(map.rules[i].id)) allRules = false;
            for (int i = 0; i < map.locations.Count; i++) if (!userPrompt.Contains(map.locations[i].id)) allLocations = false;
            Check("AI user prompt carries every selectable rule id", allRules, "");
            Check("AI user prompt carries every selectable location id", allLocations, "");
            Check("AI context includes registered categories and sample routes", userPrompt.Contains("Network") && userPrompt.Contains("Weixin") && userPrompt.Contains("TBTool"), "");
            Check("AI context includes actual user request", userPrompt.Contains("刚下载了一个新软件安装包"), "");

            AiConnectionSettings sampleSettings = new AiConnectionSettings { Endpoint = "https://example.test/v1", Model = "fake-model", ApiKey = "unit-test-key" };
            string requestJson = AiRouteAdvisor.BuildRequestJson(sampleSettings, "SYS", "USER");
            Dictionary<string, object> request = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(requestJson) as Dictionary<string, object>;
            object[] messages = request["messages"] as object[];
            Check("AI request uses configured model and two chat messages", request["model"].ToString() == "fake-model" && messages != null && messages.Length == 2, "");
            Check("AI request is non-streaming low-temperature JSON mode", Convert.ToBoolean(request["stream"]) == false && Convert.ToDouble(request["temperature"]) < 0.3 && !requestJson.Contains("unit-test-key"), "");
            Check("AI chat URL accepts base URL with or without slash", AiRouteAdvisor.ChatCompletionsUrl("https://example.test/v1/") == "https://example.test/v1/chat/completions", "");
            Check("AI chat URL does not double-append completions", AiRouteAdvisor.ChatCompletionsUrl("https://example.test/v1/chat/completions") == "https://example.test/v1/chat/completions", "");
            Check("Default AI endpoint and model are generic configurable placeholders", AiSettingsStore.DefaultEndpoint == "https://api.openai.com/v1" && AiSettingsStore.DefaultModel == "gpt-4o-mini", AiSettingsStore.DefaultEndpoint + " / " + AiSettingsStore.DefaultModel);

            string validJson = @"{
  ""name"": ""腾讯会议"",
  ""ruleId"": ""installed-app"",
  ""downloadId"": ""inbox"",
  ""parameters"": { ""category"": ""IM"", ""softwareName"": ""TencentMeeting"" },
  ""extraWhy"": ""腾讯会议是音视频会议与协作软件，归入已登记的 IM 类别，推荐落点是当前用户 Programs\\IM\\TencentMeeting。"",
  ""extraNext"": [""新装时在安装向导里手动选择建议的落点。"", ""已经装好且路径正确时保持现状，不要为了换路径重装。""],
  ""confidence"": ""high"",
  ""reason"": ""它属于需要正常安装的普通桌面应用，用途与即时通讯及协作相符。""
}";
            AiSuggestion parsed = AiRouteAdvisor.ParseAndValidate(validJson, map, "腾讯会议");
            Check("AI valid verdict parses name, rule, location, confidence and reason", parsed.Name == "腾讯会议" && parsed.RuleId == "installed-app" && parsed.DownloadId == "inbox" && parsed.Confidence == "high" && parsed.Reason.Length > 0, "");
            Check("AI valid verdict parses placeholder parameters", parsed.Parameters["category"] == "IM" && parsed.Parameters["softwareName"] == "TencentMeeting" && parsed.Parameters.Count == 2, "");
            Check("AI valid verdict parses extra route guidance", parsed.ExtraWhy.Contains("音视频会议") && parsed.ExtraNext.Count == 2 && parsed.ExtraNext[0].Contains("新装时"), "");
            CompiledRoute compiled = RoadmapEngine.CompileRoute(map, new AppDefinition { id = "ai-preview", name = parsed.Name, ruleId = parsed.RuleId, downloadId = parsed.DownloadId, parameters = parsed.Parameters, extraWhy = parsed.ExtraWhy, extraNext = parsed.ExtraNext }, Dec2026);
            Check("AI valid verdict yields a complete configurable route", compiled.CanCopyTarget && compiled.Target == Env(@"%LOCALAPPDATA%\Programs\IM\TencentMeeting") && compiled.LocationPath == Env(@"%USERPROFILE%\Downloads"), compiled.Target);

            AiSuggestion fenced = AiRouteAdvisor.ParseAndValidate("好的，结果如下：\n```json\n" + validJson + "\n```\n以上供参考。", map, "腾讯会议");
            Check("AI parser tolerates markdown fences and surrounding prose", fenced.RuleId == "installed-app" && fenced.Parameters["softwareName"] == "TencentMeeting", "");
            AiSuggestion lowerCategory = AiRouteAdvisor.ParseAndValidate(validJson.Replace(@"""category"": ""IM""", @"""category"": ""im"""), map, "腾讯会议");
            Check("AI category is canonicalized case-insensitively", lowerCategory.Parameters["category"] == "IM", lowerCategory.Parameters["category"]);
            AiSuggestion bracesInText = AiRouteAdvisor.ParseAndValidate(validJson.Replace("推荐落点是", "含 {花括号} 的文本仍可解析，推荐落点是"), map, "腾讯会议");
            Check("AI JSON extraction ignores braces inside strings", bracesInText.RuleId == "installed-app", "");

            string fallbackJson = @"{""name"":""未知下载"",""ruleId"":""fallback"",""downloadId"":""inbox"",""parameters"":{},""extraWhy"":""暂时判断不了类型。"",""extraNext"":[],""confidence"":""low"",""reason"":""信息不足。""}";
            AiSuggestion fallback = AiRouteAdvisor.ParseAndValidate(fallbackJson, map, "未知下载");
            Check("AI may choose no-parameter fallback rule", fallback.RuleId == "fallback" && fallback.Parameters.Count == 0 && fallback.Confidence == "low", "");
            AiSuggestion omittedName = AiRouteAdvisor.ParseAndValidate(fallbackJson.Replace(@"""name"":""未知下载"",", ""), map, "输入即名称");
            Check("AI missing name falls back to user input", omittedName.Name == "输入即名称", omittedName.Name);

            Check("AI unknown rule is rejected", AiRejects(validJson.Replace(@"""installed-app""", @"""made-up-rule"""), map, "不存在的路线规则"), "");
            Check("AI unknown download location is rejected", AiRejects(validJson.Replace(@"""downloadId"": ""inbox""", @"""downloadId"": ""nowhere"""), map, "不存在的下载位置"), "");
            Check("AI unregistered category is rejected", AiRejects(validJson.Replace(@"""category"": ""IM""", @"""category"": ""Office"""), map, "未登记"), "");
            string missingParam = @"{""name"":""X"",""ruleId"":""installed-app"",""downloadId"":""inbox"",""parameters"":{""category"":""IM""},""confidence"":""medium""}";
            Check("AI missing placeholder is rejected", AiRejects(missingParam, map, "没有为规则"), "");
            Check("AI softwareName with whitespace is rejected", AiRejects(validJson.Replace("TencentMeeting", "Tencent Meeting"), map, "含空格"), "");
            Check("AI non-JSON answer is rejected", AiRejects("我觉得应该放到应用的安装目录下面", map, "没有 JSON"), "");
            Check("AI truncated JSON is rejected", AiRejects(@"{""name"":""X"",""ruleId"":""installed-app""", map, "不完整"), "");
            Check("AI non-text parameter is rejected", AiRejects(validJson.Replace(@"""softwareName"": ""TencentMeeting""", @"""softwareName"": [""TencentMeeting""]"), map, "不是文本"), "");
            Check("AI empty input is rejected before any request", AiRejectsEmptyInput(map), "");
        }

        private static bool AiRejectsEmptyInput(Roadmap map)
        {
            try { AiRouteAdvisor.Suggest(map, "   ", new AiConnectionSettings()); return false; }
            catch (AiServiceException ex) { return ex.Message.Contains("请先输入"); }
        }

        private static void TestAiSettings(string tempRoot)
        {
            string dir = Path.Combine(tempRoot, "ai-settings");
            AiSettingsStore.Save(dir, "https://example.test/v1/", "fake-model-1", "sk-private-test-key");
            string path = AiSettingsStore.SettingsPath(dir);
            Check("AI settings file is written in isolated data directory", File.Exists(path), path);
            string disk = File.ReadAllText(path, Encoding.UTF8);
            Check("AI API key is never stored as plaintext", !disk.Contains("sk-private-test-key") && disk.Contains("protectedApiKey"), "");
            Check("AI settings reports saved encrypted key", AiSettingsStore.HasSavedKey(dir), "");
            AiConnectionSettings first = AiSettingsStore.Resolve(dir);
            Check("AI settings round-trip endpoint and model", first.Endpoint == "https://example.test/v1" && first.Model == "fake-model-1", first.Endpoint + " / " + first.Model);
            Check("AI settings decrypts key for current Windows user", first.ApiKey == "sk-private-test-key" && first.HasKey && first.KeySource.Contains("加密保存"), first.KeySource);
            AiSettingsStore.Save(dir, "https://example.test/v2", "fake-model-2", "");
            AiConnectionSettings second = AiSettingsStore.Resolve(dir);
            Check("AI blank key keeps previously encrypted key", second.ApiKey == "sk-private-test-key" && second.Model == "fake-model-2" && second.Endpoint == "https://example.test/v2", "");
            bool rejectedEndpoint = false, rejectedModel = false;
            try { AiSettingsStore.Save(dir, "not-a-url", "fake-model-2", ""); } catch (ArgumentException ex) { rejectedEndpoint = ex.Message.Contains("http"); }
            try { AiSettingsStore.Save(dir, "https://example.test/v2", "   ", ""); } catch (ArgumentException ex) { rejectedModel = ex.Message.Contains("模型名称"); }
            Check("AI settings rejects invalid endpoint and blank model", rejectedEndpoint && rejectedModel, "");
            Check("Rejected AI settings do not corrupt saved values", File.Exists(path) && AiSettingsStore.Resolve(dir).Model == "fake-model-2", "");

            string envDir = Path.Combine(tempRoot, "ai-settings-env");
            string oldEndpoint = Environment.GetEnvironmentVariable("DRP_AI_ENDPOINT");
            string oldModel = Environment.GetEnvironmentVariable("DRP_AI_MODEL");
            string oldKey = Environment.GetEnvironmentVariable("DRP_AI_API_KEY");
            try
            {
                Environment.SetEnvironmentVariable("DRP_AI_ENDPOINT", "https://env.example.test/v1");
                Environment.SetEnvironmentVariable("DRP_AI_MODEL", "env-model");
                Environment.SetEnvironmentVariable("DRP_AI_API_KEY", "sk-env-test-key");
                AiConnectionSettings envSettings = AiSettingsStore.Resolve(envDir);
                Check("AI settings honor documented DRP_AI_* environment fallbacks", envSettings.Endpoint == "https://env.example.test/v1" && envSettings.Model == "env-model" && envSettings.ApiKey == "sk-env-test-key" && envSettings.KeySource.Contains("DRP_AI_API_KEY"), envSettings.KeySource);
            }
            finally
            {
                Environment.SetEnvironmentVariable("DRP_AI_ENDPOINT", oldEndpoint);
                Environment.SetEnvironmentVariable("DRP_AI_MODEL", oldModel);
                Environment.SetEnvironmentVariable("DRP_AI_API_KEY", oldKey);
            }
        }
    }
}
