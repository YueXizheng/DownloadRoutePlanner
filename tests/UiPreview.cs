using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DownloadRoutePlanner
{
    /// <summary>
    /// Renders the real WinForms screens to PNG and drives the real record
    /// dialogs without external UI automation. Run with --ui-preview=dir.
    /// </summary>
    public static class UiPreview
    {
        private static readonly List<string> report = new List<string>();
        private static int passed;
        private static int failed;
        private static string outputDir;

        public static int Run(string dir)
        {
            outputDir = Path.GetFullPath(dir);
            Directory.CreateDirectory(outputDir);
            passed = 0;
            failed = 0;
            report.Clear();
            string flowDir = Path.Combine(outputDir, "ui-data-flow");
            string aiFlowDir = Path.Combine(outputDir, "ui-data-ai");
            try
            {
                if (Directory.Exists(flowDir)) Directory.Delete(flowDir, true);
                if (Directory.Exists(aiFlowDir)) Directory.Delete(aiFlowDir, true);
                ThemeManager.ApplyPreviewTheme(false, Palette.DefaultAccent);
                RoadmapStore initialStore = new RoadmapStore(Path.Combine(outputDir, "ui-data-initial"));
                initialStore.Load();
                RenderStaticScreens(initialStore);
                RenderThemeScreens(Path.Combine(outputDir, "ui-data-theme"));
                ThemeManager.ApplyPreviewTheme(false, Palette.DefaultAccent);
                DriveRealDialogs(flowDir);
                DriveAiForm(aiFlowDir);
            }
            catch (Exception ex)
            {
                failed++;
                report.Add("FAIL unexpected exception: " + ex);
            }
            report.Add(failed == 0 ? "UI PREVIEW: ALL " + passed + " CHECKS PASSED" : "UI PREVIEW: FAILED " + failed + " OF " + (passed + failed));
            File.WriteAllLines(Path.Combine(outputDir, "ui-report.txt"), report.ToArray(), new UTF8Encoding(false));
            return failed == 0 ? 0 : 1;
        }

        private static void Check(string name, bool condition, string detail)
        {
            if (condition) { passed++; report.Add("  ok  " + name); }
            else { failed++; report.Add("  FAIL " + name + (String.IsNullOrEmpty(detail) ? "" : " :: " + detail)); }
        }

        private static string Env(string template)
        {
            return Environment.ExpandEnvironmentVariables(template);
        }

        private static void Pump(int ms)
        {
            Application.DoEvents();
            Thread.Sleep(ms);
            Application.DoEvents();
        }

        private static void Capture(Form form, string name)
        {
            form.Refresh();
            Pump(140);
            Size size = form.ClientSize;
            Size full = form.Size;
            // DrawToBitmap includes the native title bar for a top-level form.
            // Capture the full window, then keep only the real client area so
            // design previews use exactly the coordinates the app paints in.
            using (Bitmap fullBmp = new Bitmap(Math.Max(1, full.Width), Math.Max(1, full.Height), PixelFormat.Format32bppArgb))
            {
                form.DrawToBitmap(fullBmp, new Rectangle(0, 0, full.Width, full.Height));
                Point clientOnScreen = form.PointToScreen(Point.Empty);
                int offX = clientOnScreen.X - form.Bounds.X;
                int offY = clientOnScreen.Y - form.Bounds.Y;
                Rectangle src = new Rectangle(offX, offY, size.Width, size.Height);
                using (Bitmap bmp = fullBmp.Clone(src, fullBmp.PixelFormat))
                {
                    bmp.Save(Path.Combine(outputDir, name), ImageFormat.Png);
                }
            }
            report.Add("  png " + name + " (" + size.Width + "x" + size.Height + ")");
        }

        private static void SetField(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new InvalidOperationException("field not found: " + field);
            info.SetValue(target, value);
        }

        private static object GetField(object target, string field)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new InvalidOperationException("field not found: " + field);
            return info.GetValue(target);
        }

        private static object GetProperty(object target, string property)
        {
            PropertyInfo info = target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new InvalidOperationException("property not found: " + property);
            return info.GetValue(target, null);
        }

        private static bool HasHit(object form, string key)
        {
            object map = GetField(form, "hits");
            FieldInfo listField = map.GetType().GetField("targets", BindingFlags.Instance | BindingFlags.NonPublic);
            System.Collections.IEnumerable items = (System.Collections.IEnumerable)listField.GetValue(map);
            foreach (object item in items)
            {
                HitTarget target = item as HitTarget;
                if (target != null && target.Key == key) return true;
            }
            return false;
        }

        private static bool InvokeHit(object form, string key)
        {
            object map = GetField(form, "hits");
            FieldInfo listField = map.GetType().GetField("targets", BindingFlags.Instance | BindingFlags.NonPublic);
            System.Collections.IEnumerable items = (System.Collections.IEnumerable)listField.GetValue(map);
            foreach (object item in items)
            {
                HitTarget target = item as HitTarget;
                if (target != null && target.Key == key)
                {
                    target.Action();
                    return true;
                }
            }
            return false;
        }

        private static bool SendKey(Form form, Keys key)
        {
            MethodInfo method = form.GetType().GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) throw new InvalidOperationException("ProcessCmdKey not found on " + form.GetType().Name);
            object[] arguments = new object[] { new Message(), key };
            bool handled = (bool)method.Invoke(form, arguments);
            Pump(45);
            return handled;
        }

        private static T FindByAccessible<T>(Control root, string name) where T : Control
        {
            if (root is T && root.AccessibleName == name) return (T)root;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                T found = FindByAccessible<T>(root.Controls[i], name);
                if (found != null) return found;
            }
            return null;
        }

        private static Button FindButton(Control root, string text)
        {
            if (root is Button && root.Text == text) return (Button)root;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Button found = FindButton(root.Controls[i], text);
                if (found != null) return found;
            }
            return null;
        }

        private static void ClosePreview(Form form)
        {
            if (form == null || form.IsDisposed) return;
            Type t = form.GetType();
            FieldInfo allow = t.GetField("allowClose", BindingFlags.Instance | BindingFlags.NonPublic);
            if (allow != null) allow.SetValue(form, true);
            form.Close();
            form.Dispose();
            Pump(60);
        }

        private static void RenderStaticScreens(RoadmapStore store)
        {
            using (MainForm main = new MainForm(store))
            {
                main.Show();
                Pump(260);
                Size defaultSize = main.ClientSize;
                using (Graphics windowGraphics = Graphics.FromHwnd(main.Handle))
                {
                    Check("HiDPI layout and font rendering use the physical display DPI",
                        Ui.DpiScale > 1f && Math.Abs(windowGraphics.DpiX - Ui.Dpi) <= 1f &&
                        main.ClientSize.Width == Ui.S(1280) && main.ClientSize.Height == Ui.S(840),
                        "dpi=" + Ui.Dpi + " scale=" + Ui.DpiScale + " client=" + main.ClientSize);
                }
                Capture(main, "01-plan-weixin.png");
                RectangleF navPane = (RectangleF)GetField(main, "sidebarRect");
                RectangleF pagePane = (RectangleF)GetField(main, "routeRect");
                RectangleF searchFrame = (RectangleF)GetField(main, "searchRect");
                TextBox nativeSearch = (TextBox)GetField(main, "searchBox");
                Check("settings-style layout uses a full-height navigation pane beside a separate content page",
                    navPane.Left == 0f && Math.Abs(navPane.Height - Ui.Logical(main.ClientSize.Height)) < 1f &&
                    pagePane.Left > navPane.Right && pagePane.Right <= Ui.Logical(main.ClientSize.Width) &&
                    pagePane.Top >= 100f && Math.Abs(navPane.Width - 300f) < 0.1f,
                    "nav=" + navPane + " page=" + pagePane);
                Check("search is a real focusable TextBox framed inside the left navigation",
                    nativeSearch.TabStop && nativeSearch.AccessibleName == "搜索应用" &&
                    nativeSearch.Left >= Ui.S(searchFrame.Left) && nativeSearch.Right <= Ui.S(searchFrame.Right) &&
                    nativeSearch.Top >= Ui.S(searchFrame.Top) && nativeSearch.Bottom <= Ui.S(searchFrame.Bottom),
                    "search=" + nativeSearch.Bounds + " frame=" + searchFrame);
                string orientation = (string)GetProperty(main, "TreeOrientation");
                RectangleF root = (RectangleF)GetField(main, "rootCardRect");
                RectangleF target = (RectangleF)GetField(main, "targetCardRect");
                List<RectangleF> leaves = (List<RectangleF>)GetField(main, "leafCardRects");
                AppDefinition weixin = RoadmapEngine.FindApp(store.State, "weixin");
                CompiledRoute weixinRoute = RoadmapEngine.CompileRoute(store.State, weixin, DateTime.Now);
                Check("Weixin route is presented as a horizontal tree", orientation == "horizontal", orientation);
                Check("tree flows download -> landing -> follow-ups from left to right",
                    root.Width > 80f && target.Width > 80f && root.Right < target.Left && leaves.Count > 0 && leaves[0].X > target.Right,
                    "root=" + root + " target=" + target);
                Check("every follow-up step is one branch leaf", leaves.Count == weixinRoute.NextSteps.Count && leaves.Count == 5,
                    "leaves=" + leaves.Count + " steps=" + weixinRoute.NextSteps.Count);
                Check("all tree nodes have readable card sizes", root.Height > 120f && target.Height > 140f && leaves[0].Height > 36f,
                    "rootH=" + root.Height + " targetH=" + target.Height + " leafH=" + leaves[0].Height);
                Check("download and landing paths each expose a copy action", HasHit(main, "copy:location") && HasHit(main, "copy:target"), "");
                Check("the whole tree fits at the default window size", (int)GetField(main, "routeMaxScroll") == 0,
                    "max=" + GetField(main, "routeMaxScroll"));

                // Keyboard acceptance for the custom-painted navigation and
                // actions. Search stays native; Tab enters each painted stop
                // once, list arrows change selection, and Shift+Tab from the
                // search box reaches the clear affordance when text exists.
                Check("search owns the initial keyboard focus scope", (string)GetField(main, "focusKey") == "search", "");
                bool tabAdd = SendKey(main, Keys.Tab);
                string focusAfterAdd = (string)GetField(main, "focusKey");
                bool tabList = SendKey(main, Keys.Tab);
                string focusAfterList = (string)GetField(main, "focusKey");
                Check("Tab enters the painted Add action and then the application list",
                    tabAdd && tabList && focusAfterAdd == "sidebar-add" && focusAfterList == "app-list",
                    "afterAdd=" + focusAfterAdd + " afterList=" + focusAfterList);
                bool downHandled = SendKey(main, Keys.Down);
                string afterDown = (string)GetField(main, "selectedAppId");
                bool endHandled = SendKey(main, Keys.End);
                string afterEnd = (string)GetField(main, "selectedAppId");
                string lastId = store.State.apps[store.State.apps.Count - 1].id;
                bool homeHandled = SendKey(main, Keys.Home);
                string afterHome = (string)GetField(main, "selectedAppId");
                Check("arrows and Home/End move the selected application while focus stays in the list",
                    downHandled && endHandled && homeHandled && afterDown == "qq" && afterEnd == lastId && afterHome == "weixin" && (string)GetField(main, "focusKey") == "app-list",
                    "down=" + afterDown + " end=" + afterEnd + " home=" + afterHome + " last=" + lastId);
                Capture(main, "22-plan-keyboard-focus.png");

                bool tabEdit = SendKey(main, Keys.Tab);
                string focusAtEdit = (string)GetField(main, "focusKey");
                bool tabCopyLoc = SendKey(main, Keys.Tab);
                string focusAtLoc = (string)GetField(main, "focusKey");
                bool tabCopyTarget = SendKey(main, Keys.Tab);
                string focusAtTarget = (string)GetField(main, "focusKey");
                bool tabWrap = SendKey(main, Keys.Tab);
                string focusWrapped = (string)GetField(main, "focusKey");
                Check("Tab reaches the edit action and both copy controls, then wraps to Add",
                    tabEdit && tabCopyLoc && tabCopyTarget && tabWrap &&
                    focusAtEdit == "open-editor" && focusAtLoc == "copy:location" &&
                    focusAtTarget == "copy:target" && focusWrapped == "sidebar-add",
                    "edit=" + focusAtEdit + " loc=" + focusAtLoc + " target=" + focusAtTarget + " wrap=" + focusWrapped);
                SendKey(main, Keys.Escape);
                Check("Escape from a painted action returns keyboard scope to search",
                    (string)GetField(main, "focusKey") == "search", (string)GetField(main, "focusKey"));

                nativeSearch.Text = "图吧";
                Pump(90);
                Check("search filters the application navigation and selects the first match",
                    (string)GetField(main, "selectedAppId") == "tbtool" && nativeSearch.Text == "图吧", (string)GetField(main, "selectedAppId"));
                bool shiftTab = SendKey(main, (Keys)((int)Keys.Tab | (int)Keys.Shift));
                string focusAtClear = (string)GetField(main, "focusKey");
                bool enterClear = SendKey(main, Keys.Enter);
                Check("Shift+Tab reaches the clear button and Enter clears the query and restores search focus",
                    shiftTab && enterClear && focusAtClear == "search-clear" && nativeSearch.Text.Length == 0 && (string)GetField(main, "focusKey") == "search",
                    "focusAtClear=" + focusAtClear + " text=" + nativeSearch.Text + " focus=" + GetField(main, "focusKey"));
                // Return to the first app for the mouse-row regression below.
                InvokeHit(main, "app:weixin");
                Pump(120);

                Check("sidebar row hit region selects TBTool", InvokeHit(main, "app:tbtool"), "hit app:tbtool not found");
                Pump(140);
                Check("row click updates selected app and resets scroll", (string)GetField(main, "selectedAppId") == "tbtool" && (int)GetField(main, "routeScroll") == 0, "");
                Capture(main, "02-plan-tbtool.png");

                // A shorter window scrolls the whole tree instead of clipping branches.
                InvokeHit(main, "app:weixin");
                Pump(100);
                main.ClientSize = new Size(defaultSize.Width, Ui.S(660));
                main.Refresh();
                Pump(180);
                int maxScroll = (int)GetField(main, "routeMaxScroll");
                Check("shorter window scrolls the tree without losing branches", maxScroll > 20, "max=" + maxScroll);
                SetField(main, "routeScroll", maxScroll);
                main.Invalidate();
                Pump(140);
                Capture(main, "03-plan-weixin-scrolled.png");

                // Narrow windows switch to the vertical tree layout.
                main.ClientSize = new Size(Ui.S(1000), defaultSize.Height);
                main.Refresh();
                Pump(200);
                SetField(main, "routeScroll", 0);
                main.Invalidate();
                Pump(140);
                string vertical = (string)GetProperty(main, "TreeOrientation");
                RectangleF vRoot = (RectangleF)GetField(main, "rootCardRect");
                RectangleF vTarget = (RectangleF)GetField(main, "targetCardRect");
                List<RectangleF> vLeaves = (List<RectangleF>)GetField(main, "leafCardRects");
                Check("narrow window falls back to a vertical tree",
                    vertical == "vertical" && vTarget.Top >= vRoot.Bottom && vLeaves.Count == 5 && vLeaves[0].Top > vTarget.Bottom,
                    "orientation=" + vertical + " client=" + main.ClientSize);
                Capture(main, "12-plan-narrow-vertical.png");
                int verticalMax = (int)GetField(main, "routeMaxScroll");
                SetField(main, "routeScroll", verticalMax);
                main.Invalidate();
                Pump(160);
                RectangleF lastVerticalLeaf = ((List<RectangleF>)GetField(main, "leafCardRects"))[4];
                RectangleF narrowRoute = (RectangleF)GetField(main, "routeRect");
                Check("vertical route scrolls to its last branch and footer without clipping",
                    verticalMax > 0 && lastVerticalLeaf.Top >= narrowRoute.Top && lastVerticalLeaf.Bottom <= narrowRoute.Bottom + 0.5f &&
                    (string)GetProperty(main, "TreeOrientation") == "vertical",
                    "max=" + verticalMax + " last=" + lastVerticalLeaf + " viewport=" + narrowRoute);
                SetField(main, "routeScroll", 0);
                main.Invalidate();
                Pump(80);

                // Widening back restores the horizontal tree; a route with fewer
                // branches (the system rule has two follow-ups) uses the same layout.
                main.ClientSize = defaultSize;
                main.Refresh();
                Pump(180);
                // Search reaches the Chrome row even when it is below the first
                // viewport of the 40-app list; filtering auto-selects it and its
                // system rule has exactly two follow-up leaves. This avoids a
                // vacuous hit lookup on an off-screen painted row.
                nativeSearch.Text = "Chrome";
                Pump(200);
                Check("widening restores the horizontal tree; search reaches Chrome and renders its two-branch system route",
                    (string)GetField(main, "selectedAppId") == "chrome" && HasHit(main, "copy:target") &&
                    (string)GetProperty(main, "TreeOrientation") == "horizontal" &&
                    ((List<RectangleF>)GetField(main, "leafCardRects")).Count == 2,
                    "selected=" + GetField(main, "selectedAppId") + " orientation=" + GetProperty(main, "TreeOrientation") +
                    " leaves=" + ((List<RectangleF>)GetField(main, "leafCardRects")).Count);
                Capture(main, "13-plan-system-rule.png");
                main.Close();
            }

            using (EditorForm editor = new EditorForm(store, false))
            {
                editor.Show();
                Pump(220);
                Capture(editor, "04-editor-apps.png");
                Check("editor apps tab renders a rule-grouped tree", (string)GetProperty(editor, "AppsViewMode") == "tree" && (int)GetProperty(editor, "RenderedGroupCount") == 8,
                    "mode=" + GetProperty(editor, "AppsViewMode") + " groups=" + GetProperty(editor, "RenderedGroupCount"));
                Check("editor tree exposes an expandable rule group and its app leaves",
                    HasHit(editor, "group:installed-app") && HasHit(editor, "edit:app:weixin") && HasHit(editor, "del:app:weixin"), "");
                bool clickedCollapse = InvokeHit(editor, "group:installed-app");
                Pump(160);
                Check("clicking an editor tree group collapses its app leaves",
                    clickedCollapse && !HasHit(editor, "edit:app:weixin") && HasHit(editor, "group:portable") &&
                    (int)GetProperty(editor, "RenderedGroupCount") == 8, "leaf still visible or group missing");
                Capture(editor, "04b-editor-apps-collapsed.png");
                bool clickedExpand = InvokeHit(editor, "group:installed-app");
                Pump(160);
                Check("clicking the collapsed group again expands its app leaves",
                    clickedExpand && HasHit(editor, "edit:app:weixin"), "");
                Check("editor tab hit region switches to download locations", InvokeHit(editor, "tab:1") && (int)GetField(editor, "tabIndex") == 1, "");
                Pump(160);
                Capture(editor, "05-editor-locations.png");
                string downloadsParent = Env(@"%USERPROFILE%");
                Check("download locations tab renders as a folder-grouped tree",
                    (string)GetProperty(editor, "LocationsViewMode") == "tree" && (int)GetProperty(editor, "RenderedGroupCount") == 4,
                    "mode=" + GetProperty(editor, "LocationsViewMode") + " groups=" + GetProperty(editor, "RenderedGroupCount"));
                Check("location tree exposes a folder branch and its location leaf",
                    HasHit(editor, "group:loc:" + downloadsParent) && HasHit(editor, "edit:loc:inbox"), downloadsParent);
                bool collapseLocation = InvokeHit(editor, "group:loc:" + downloadsParent);
                Pump(160);
                Check("collapsing a location folder hides its leaves while the tree stays valid",
                    collapseLocation && !HasHit(editor, "edit:loc:inbox") && HasHit(editor, "group:loc:" + downloadsParent),
                    "leaf still visible or tree lost its groups");
                Capture(editor, "05b-editor-locations-collapsed.png");
                bool expandLocation = InvokeHit(editor, "group:loc:" + downloadsParent);
                Pump(160);
                Check("expanding the location folder restores its leaves", expandLocation && HasHit(editor, "edit:loc:inbox"), "");
                Check("editor tab hit region switches to rules", InvokeHit(editor, "tab:2") && (int)GetField(editor, "tabIndex") == 2, "");
                Pump(160);
                Capture(editor, "06-editor-rules.png");
                string programsParent = Env(@"%LOCALAPPDATA%\Programs");
                Check("route rules tab renders as a target-root tree",
                    (string)GetProperty(editor, "RulesViewMode") == "tree" && (int)GetProperty(editor, "RenderedGroupCount") == 9,
                    "mode=" + GetProperty(editor, "RulesViewMode") + " groups=" + GetProperty(editor, "RenderedGroupCount"));
                Check("rule tree exposes target branches and rule leaves",
                    HasHit(editor, "group:rule:" + programsParent) && HasHit(editor, "edit:rule:installed-app"), programsParent);
                bool collapseRule = InvokeHit(editor, "group:rule:" + programsParent);
                Pump(160);
                Check("collapsing a target branch hides its rules while the tree stays valid",
                    collapseRule && !HasHit(editor, "edit:rule:installed-app") && HasHit(editor, "group:rule:" + programsParent),
                    "rule still visible or tree lost its groups");
                Capture(editor, "06b-editor-rules-collapsed.png");
                bool expandRule = InvokeHit(editor, "group:rule:" + programsParent);
                Pump(160);
                Check("expanding the target branch restores its rule leaves", expandRule && HasHit(editor, "edit:rule:installed-app"), "");
                Check("editor exposes app/location/rule edit and delete actions for visible rows", InvokeHit(editor, "tab:0"), "");
                editor.Refresh();
                Pump(80);
                // The actions exist in the hit map; opening them is covered by
                // the record dialog checks below, so only their presence is read.
                object editHits = GetField(editor, "hits");
                System.Collections.IEnumerable hitItems = (System.Collections.IEnumerable)editHits.GetType().GetField("targets", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editHits);
                int appActions = 0;
                foreach (object hit in hitItems)
                {
                    string k = ((HitTarget)hit).Key;
                    if (k.StartsWith("edit:app:") || k.StartsWith("del:app:")) appActions++;
                }
                Check("visible app rows provide edit and delete hit regions", appActions >= 8, "actions=" + appActions);

                // Editor custom-painted tabs, branches and row actions share a
                // keyboard contract: Tab walks visible targets, Enter/Space
                // invokes them, arrows on a tab move to the adjacent tab.
                int guard = 0;
                while (guard++ < 120 && (string)GetField(editor, "focusKey") != "group:installed-app")
                {
                    SendKey(editor, Keys.Tab);
                }
                bool groupFocused = (string)GetField(editor, "focusKey") == "group:installed-app";
                bool keyboardCollapse = groupFocused && SendKey(editor, Keys.Enter);
                Pump(120);
                Check("Tab reaches editor branches and Enter collapses the focused branch",
                    groupFocused && keyboardCollapse && !HasHit(editor, "edit:app:weixin") && HasHit(editor, "group:installed-app"),
                    "focus=" + GetField(editor, "focusKey"));
                bool keyboardExpand = SendKey(editor, Keys.Enter);
                Pump(120);
                Check("Enter on the focused branch again expands its app leaves",
                    keyboardExpand && HasHit(editor, "edit:app:weixin"), "");
                guard = 0;
                while (guard++ < 160 && (string)GetField(editor, "focusKey") != "tab:1")
                {
                    SendKey(editor, Keys.Tab);
                }
                bool tabFocused = (string)GetField(editor, "focusKey") == "tab:1";
                bool keyboardTab = tabFocused && SendKey(editor, Keys.Enter);
                Pump(120);
                Check("Tab reaches editor tabs and Enter activates the focused tab",
                    tabFocused && keyboardTab && (int)GetField(editor, "tabIndex") == 1, "focus=" + GetField(editor, "focusKey") + " tab=" + GetField(editor, "tabIndex"));
                bool arrowTab = SendKey(editor, Keys.Left);
                Pump(120);
                Check("Left arrow on a focused tab moves to the adjacent editor tab",
                    arrowTab && (int)GetField(editor, "tabIndex") == 0 && (string)GetField(editor, "focusKey") == "tab:0",
                    "focus=" + GetField(editor, "focusKey") + " tab=" + GetField(editor, "tabIndex"));
                editor.Close();
            }

            using (RecordDialog dialog = new RecordDialog(store, RecordKind.App, null))
            {
                dialog.Show();
                Pump(220);
                Capture(dialog, "07-record-new-app.png");
                dialog.ClientSize = new Size(dialog.ClientSize.Width, Ui.S(680));
                dialog.Refresh();
                Pump(180);
                Panel compactScroll = (Panel)GetField(dialog, "scrollPanel");
                Check("compact record form scrolls vertically without a horizontal scrollbar",
                    compactScroll.VerticalScroll.Visible && !compactScroll.HorizontalScroll.Visible,
                    "vertical=" + compactScroll.VerticalScroll.Visible + " horizontal=" + compactScroll.HorizontalScroll.Visible + " client=" + compactScroll.ClientSize);
                TextBox previewName = FindByAccessible<TextBox>(dialog, "应用名称");
                previewName.Text = "一份还没有保存的草稿";
                MethodInfo dirtyMethod = typeof(RecordDialog).GetMethod("IsDirty", BindingFlags.Instance | BindingFlags.NonPublic);
                Check("record dialog detects unsaved draft changes", dirtyMethod != null && (bool)dirtyMethod.Invoke(dialog, null), "");
                ClosePreview(dialog);
            }

            using (ConfirmDialog confirm = new ConfirmDialog("删除应用", "要从路线图里删除“微信”吗？\n\n这只会移除这条规划路线，不会删除电脑里的文件。", "确认删除", "取消", true, true))
            {
                confirm.Show();
                Pump(180);
                Capture(confirm, "08-confirm-delete.png");
                confirm.Close();
            }
            using (ConfirmDialog keyConfirm = new ConfirmDialog("删除应用", "要从路线图里删除“微信”吗？\n\n这只会移除这条规划路线，不会删除电脑里的文件。", "确认删除", "取消", true, true))
            {
                keyConfirm.Show();
                Pump(120);
                string initial = (string)GetField(keyConfirm, "focusKey");
                bool tabOnce = SendKey(keyConfirm, Keys.Tab);
                string afterTab = (string)GetField(keyConfirm, "focusKey");
                bool tabTwice = SendKey(keyConfirm, Keys.Tab);
                string afterSecond = (string)GetField(keyConfirm, "focusKey");
                bool rightKey = SendKey(keyConfirm, Keys.Right);
                string afterRight = (string)GetField(keyConfirm, "focusKey");
                bool leftKey = SendKey(keyConfirm, Keys.Left);
                string afterLeft = (string)GetField(keyConfirm, "focusKey");
                Check("destructive confirmation starts on Cancel and Tab/arrows cycle visible focus",
                    initial == "cancel" && tabOnce && tabTwice && rightKey && leftKey &&
                    afterTab == "confirm" && afterSecond == "cancel" && afterRight == "confirm" && afterLeft == "cancel",
                    "initial=" + initial + " tab=" + afterTab + " twice=" + afterSecond + " right=" + afterRight + " left=" + afterLeft);
                SendKey(keyConfirm, Keys.Enter);
                Pump(100);
                Check("Enter on the focused safe Cancel dismisses a destructive confirmation",
                    keyConfirm.DialogResult == DialogResult.Cancel, "result=" + keyConfirm.DialogResult);
            }
            using (ConfirmDialog keyInfo = new ConfirmDialog("路线图提示", "这是一条只用于键盘回归的提示。", "知道了", "", false, false))
            {
                keyInfo.Show();
                Pump(120);
                string initial = (string)GetField(keyInfo, "focusKey");
                SendKey(keyInfo, Keys.Space);
                Pump(100);
                Check("neutral information prompt focuses its primary action and Space accepts it",
                    initial == "confirm" && keyInfo.DialogResult == DialogResult.OK, "initial=" + initial + " result=" + keyInfo.DialogResult);
            }
            using (AiSettingsDialog aiSettings = new AiSettingsDialog(Path.Combine(store.DataDirectory, "preview-ai-settings")))
            {
                aiSettings.Show();
                Pump(200);
                TextBox endpoint = FindByAccessible<TextBox>(aiSettings, "AI 接口地址");
                TextBox model = FindByAccessible<TextBox>(aiSettings, "AI 模型");
                TextBox key = FindByAccessible<TextBox>(aiSettings, "AI API Key");
                Check("AI settings dialog exposes endpoint, model and masked key fields",
                    endpoint != null && endpoint.Text.StartsWith("http") && model != null && model.Text.Length > 0 && key != null && key.UseSystemPasswordChar && key.Text.Length == 0, "");
                Capture(aiSettings, "19-ai-settings.png");
                aiSettings.Close();
            }
        }

        private static bool ExpectedSystemDark()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", null);
                if (value is int) return ((int)value) == 0;
            }
            catch { }
            return false;
        }

        private static Color ExpectedSystemAccent()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null);
                if (value is int)
                {
                    uint raw = unchecked((uint)(int)value);
                    int r = (int)(raw & 0xFF), g = (int)((raw >> 8) & 0xFF), b = (int)((raw >> 16) & 0xFF);
                    if (r != 0 || g != 0 || b != 0) return Color.FromArgb(r, g, b);
                }
            }
            catch { }
            return Palette.DefaultAccent;
        }

        private static string Hex(Color color)
        {
            return "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
        }

        private static void RenderThemeScreens(string themeDataDir)
        {
            RoadmapStore store = new RoadmapStore(themeDataDir);
            store.Load();
            Color systemAccent = Color.FromArgb(104, 0, 129);
            ThemeManager.ApplyPreviewTheme(false, Palette.DefaultAccent);
            Check("light theme uses opaque neutral layers and accessible text contrast",
                Palette.Bg.A == 255 && Palette.Surface.A == 255 &&
                Palette.Bg.R == Palette.Bg.G && Palette.Bg.G == Palette.Bg.B &&
                Palette.Surface.R == Palette.Surface.G && Palette.Surface.G == Palette.Surface.B &&
                Palette.Bg.R < Palette.Surface.R && Palette.CardBorder != Palette.Surface &&
                ColorMath.Contrast(Palette.Ink, Palette.Surface) >= 7.0 &&
                ColorMath.Contrast(Palette.Muted, Palette.Surface) >= 4.5 &&
                ColorMath.Contrast(Palette.BrandDark, Palette.Surface) >= 4.5,
                "bg=" + Hex(Palette.Bg) + " surface=" + Hex(Palette.Surface) + " ink=" + ColorMath.Contrast(Palette.Ink, Palette.Surface).ToString("0.00") + " muted=" + ColorMath.Contrast(Palette.Muted, Palette.Surface).ToString("0.00"));

            using (MainForm main = new MainForm(store))
            {
                main.Show();
                Pump(240);
                Color lightSurface = Palette.Surface;
                Color lightInk = Palette.Ink;
                Color lightBrand = Palette.Brand;
                ThemeManager.ApplyPreviewTheme(true, systemAccent);
                Pump(220);
                Check("live theme switch follows dark mode and accent without recreating the window",
                    Palette.IsDark && main.BackColor == Palette.Bg && Palette.Surface != lightSurface && Palette.Ink != lightInk &&
                    Palette.Surface.GetBrightness() < 0.3f && Palette.Brand != lightBrand && ThemeManager.IsDark,
                    "surface=" + Hex(Palette.Surface) + " brand=" + Hex(Palette.Brand));
                Check("dark theme uses charcoal layer cards and readable secondary text",
                    Palette.Bg.A == 255 && Palette.Surface.A == 255 &&
                    Palette.Bg.R == Palette.Bg.G && Palette.Bg.G == Palette.Bg.B &&
                    Palette.Bg.R < Palette.Surface.R && Palette.CardBorder != Palette.Surface &&
                    ColorMath.Contrast(Palette.Ink, Palette.Surface) >= 7.0 &&
                    ColorMath.Contrast(Palette.Muted, Palette.Surface) >= 4.5 &&
                    ColorMath.Contrast(Palette.BrandDark, Palette.Surface) >= 4.5,
                    "bg=" + Hex(Palette.Bg) + " surface=" + Hex(Palette.Surface) + " muted=" + ColorMath.Contrast(Palette.Muted, Palette.Surface).ToString("0.00"));
                Capture(main, "15-dark-plan-weixin.png");
                ThemeManager.ApplyPreviewTheme(false, Palette.DefaultAccent);
                Pump(180);
                Check("switching back restores the light palette in place",
                    !Palette.IsDark && main.BackColor == Palette.Bg && Palette.Surface == lightSurface && Palette.Ink == lightInk && main.Visible, "");
            }

            ThemeManager.ApplyPreviewTheme(true, systemAccent);
            using (EditorForm darkEditor = new EditorForm(store, false))
            {
                darkEditor.Show();
                Pump(240);
                Check("dark editor keeps its app tree and follows the themed window background",
                    darkEditor.BackColor == Palette.Bg && Palette.IsDark && (string)GetProperty(darkEditor, "AppsViewMode") == "tree" &&
                    HasHit(darkEditor, "group:installed-app"), "");
                Capture(darkEditor, "16-dark-editor-apps.png");
                darkEditor.Close();
            }
            using (RecordDialog darkDialog = new RecordDialog(store, RecordKind.App, null))
            {
                darkDialog.Show();
                Pump(240);
                TextBox nameBox = FindByAccessible<TextBox>(darkDialog, "应用名称");
                Check("dark form controls adopt the dark input surface",
                    darkDialog.BackColor == Palette.Surface && nameBox != null && nameBox.BackColor == Palette.InputBg, "");
                Capture(darkDialog, "17-dark-record-app.png");
                ClosePreview(darkDialog);
            }
            using (AiSettingsDialog darkAiSettings = new AiSettingsDialog(Path.Combine(themeDataDir, "preview-dark-ai-settings")))
            {
                darkAiSettings.Show();
                Pump(220);
                TextBox darkEndpoint = FindByAccessible<TextBox>(darkAiSettings, "AI 接口地址");
                Check("dark AI settings dialog follows theme surfaces", darkAiSettings.BackColor == Palette.Surface && Palette.IsDark && darkEndpoint != null && darkEndpoint.BackColor == Palette.InputBg, "");
                Capture(darkAiSettings, "20-dark-ai-settings.png");
                darkAiSettings.Close();
            }
            using (ConfirmDialog darkConfirm = new ConfirmDialog("删除应用", "要从路线图里删除“微信”吗？\n\n这只会移除这条规划路线，不会删除电脑里的文件。", "确认删除", "取消", true, true))
            {
                darkConfirm.Show();
                Pump(200);
                Check("dark confirmation dialog uses the dark surface", darkConfirm.BackColor == Palette.Surface && Palette.IsDark, "");
                Capture(darkConfirm, "18-dark-confirm-delete.png");
                darkConfirm.Close();
            }

            ThemeManager.UseSystemTheme();
            Pump(80);
            bool expectedDark = ExpectedSystemDark();
            Color expectedAccent = ExpectedSystemAccent();
            Check("system theme detection follows Windows app mode and DWM accent color",
                ThemeManager.IsDark == expectedDark && Palette.IsDark == expectedDark && !ThemeManager.HasOverride &&
                ThemeManager.SystemAccent.ToArgb() == expectedAccent.ToArgb(),
                "detected dark=" + ThemeManager.IsDark + " accent=" + Hex(ThemeManager.SystemAccent) +
                " expected dark=" + expectedDark + " accent=" + Hex(expectedAccent));
            ThemeManager.ApplyPreviewTheme(false, Palette.DefaultAccent);
        }

        private static void DriveRealDialogs(string flowDir)
        {
            RoadmapStore store = new RoadmapStore(flowDir);
            store.Load();
            int initialAppCount = store.State.apps.Count;

            // 1) Add WPS Office through the actual app editor: first hit the
            // unregistered-category error, then fix it and save.
            RecordDialog appDialog = new RecordDialog(store, RecordKind.App, null);
            appDialog.Show();
            Pump(180);
            TextBox nameBox = FindByAccessible<TextBox>(appDialog, "应用名称");
            ComboBox categoryBox = FindByAccessible<ComboBox>(appDialog, "类别目录");
            TextBox softwareBox = FindByAccessible<TextBox>(appDialog, "软件名（官方英文名）");
            Button appSave = FindButton(appDialog, "添加应用");
            Check("new-app dialog exposes all expected inputs", nameBox != null && categoryBox != null && softwareBox != null && appSave != null, "");
            if (nameBox == null || categoryBox == null || softwareBox == null || appSave == null) { ClosePreview(appDialog); return; }
            nameBox.Text = "WPS Office";
            categoryBox.Text = "Design";
            softwareBox.Text = "WPS";
            appSave.PerformClick();
            Pump(180);
            Label appError = (Label)GetField(appDialog, "errorLabel");
            Check("unregistered category is blocked inline", !appDialog.IsDisposed && appError.Text.Contains("还没登记"), appError.Text);
            Check("failed validation keeps the draft alive", store.State.apps.Count == initialAppCount && nameBox.Text == "WPS Office", "");
            categoryBox.Text = "Utility";
            Pump(80);
            appSave.PerformClick();
            Pump(260);
            Check("WPS Office saved through real dialog", store.State.apps.Count == initialAppCount + 1, "count=" + store.State.apps.Count);
            AppDefinition wps = null;
            for (int i = 0; i < store.State.apps.Count; i++) if (store.State.apps[i].name == "WPS Office") wps = store.State.apps[i];
            Check("new app route is generated automatically", wps != null && RoadmapEngine.CompileRoute(store.State, wps, new DateTime(2026, 12, 20)).Target == Env(@"%LOCALAPPDATA%\Programs\Utility\WPS"), "");
            Check("saved app id is reported back to the editor for reveal", wps != null && appDialog.SavedRecordId == wps.id, appDialog.SavedRecordId ?? "");
            Check("new app edit was written to disk", new RoadmapStore(flowDir).FilePath != null && File.Exists(Path.Combine(flowDir, "roadmap.json")), "");
            if (!appDialog.IsDisposed) ClosePreview(appDialog);

            // 2) Edit the default download path through its real dialog.
            RecordDialog locDialog = new RecordDialog(store, RecordKind.Location, "inbox");
            locDialog.Show();
            Pump(150);
            TextBox pathBox = FindByAccessible<TextBox>(locDialog, "保存路径");
            Button locSave = FindButton(locDialog, "保存修改");
            Check("location dialog exposes path field", pathBox != null && locSave != null, "");
            if (pathBox != null && locSave != null)
            {
                pathBox.Text = @"F:\Downloads\Inbox\YYYY-MM";
                locSave.PerformClick();
                Pump(220);
            }
            if (!locDialog.IsDisposed) ClosePreview(locDialog);
            CompiledRoute moved = RoadmapEngine.CompileRoute(store.State, RoadmapEngine.FindApp(store.State, "weixin"), new DateTime(2026, 12, 20));
            Check("edited download path resolves for the current month", moved.LocationPath == @"F:\Downloads\Inbox\2026-12", moved.LocationPath);
            Check("location editor keeps the YYYY-MM template on disk", moved.LocationRaw == @"F:\Downloads\Inbox\YYYY-MM", moved.LocationRaw);

            // 3) Add a new placeholder to a shared rule through the real dialog.
            RecordDialog ruleDialog = new RecordDialog(store, RecordKind.Rule, "installed-app");
            ruleDialog.Show();
            Pump(150);
            TextBox targetBox = FindByAccessible<TextBox>(ruleDialog, "目标路径模板");
            Button ruleSave = FindButton(ruleDialog, "保存修改");
            Check("rule dialog exposes template field", targetBox != null && ruleSave != null, "");
            if (targetBox != null && ruleSave != null)
            {
                targetBox.Text = @"%LOCALAPPDATA%\Programs\{category}\{softwareName}\{department}";
                ruleSave.PerformClick();
                Pump(220);
            }
            if (!ruleDialog.IsDisposed) ClosePreview(ruleDialog);
            CompiledRoute missing = RoadmapEngine.CompileRoute(store.State, RoadmapEngine.FindApp(store.State, "weixin"), new DateTime(2026, 12, 20));
            Check("new rule placeholder marks app as missing a parameter", missing.MissingParams.Count == 1 && missing.MissingParams[0] == "department", "");
            Check("incomplete target is blocked from copy", !missing.CanCopyTarget, "");

            using (MainForm afterRule = new MainForm(store))
            {
                afterRule.Show();
                Pump(220);
                SetField(afterRule, "selectedAppId", "weixin");
                afterRule.Invalidate();
                Pump(120);
                Check("missing parameter hides target copy while download copy remains",
                    !HasHit(afterRule, "copy:target") && HasHit(afterRule, "copy:location"), "");
                Capture(afterRule, "09-plan-missing-parameter.png");
                afterRule.Close();
            }
            using (EditorForm editorAfterRule = new EditorForm(store, false))
            {
                editorAfterRule.Show();
                Pump(220);
                Capture(editorAfterRule, "10-editor-missing-badges.png");
                editorAfterRule.Close();
            }

            // 4) Open the existing Weixin app, fill the new required field,
            // and verify the route becomes complete again.
            RecordDialog fixDialog = new RecordDialog(store, RecordKind.App, "weixin");
            fixDialog.Show();
            Pump(180);
            TextBox deptBox = FindByAccessible<TextBox>(fixDialog, "department");
            Button fixSave = FindButton(fixDialog, "保存修改");
            Check("existing app editor exposes the new required parameter", deptBox != null && fixSave != null, "");
            if (deptBox != null && fixSave != null)
            {
                deptBox.Text = "Core";
                fixSave.PerformClick();
                Pump(220);
            }
            if (!fixDialog.IsDisposed) ClosePreview(fixDialog);
            CompiledRoute completed = RoadmapEngine.CompileRoute(store.State, RoadmapEngine.FindApp(store.State, "weixin"), new DateTime(2026, 12, 20));
            Check("completed parameter restores the generated target", completed.Target == Env(@"%LOCALAPPDATA%\Programs\IM\Weixin\Core") && completed.MissingParams.Count == 0, completed.Target);

            using (MainForm afterFix = new MainForm(store))
            {
                afterFix.Show();
                Pump(220);
                SetField(afterFix, "selectedAppId", "weixin");
                afterFix.Invalidate();
                Pump(120);
                Capture(afterFix, "11-plan-completed-route.png");
                afterFix.Close();
            }

            // 5) Reload from disk in a fresh store to prove persistence.
            RoadmapStore reload = new RoadmapStore(flowDir);
            reload.Load();
            Check("fresh process-style load restores the edits", reload.State.apps.Count == initialAppCount + 1 &&
                RoadmapEngine.FindLocation(reload.State, "inbox").path == @"F:\Downloads\Inbox\YYYY-MM" &&
                RoadmapEngine.FindApp(reload.State, "weixin").parameters.ContainsKey("department") &&
                reload.State.apps.Count > 0, "");
        }

        private static void DriveAiForm(string flowDir)
        {
            RoadmapStore store = new RoadmapStore(flowDir);
            store.Load();
            int initialAppCount = store.State.apps.Count;
            string seenSystem = "", seenUser = "";
            string goodSuggestion = @"{
  ""name"": ""腾讯会议"",
  ""ruleId"": ""installed-app"",
  ""downloadId"": ""inbox"",
  ""parameters"": { ""category"": ""IM"", ""softwareName"": ""TencentMeeting"" },
  ""extraWhy"": ""腾讯会议是音视频会议与协作软件，归入已登记的 IM 类别，建议以 TencentMeeting 作为安装目录名。"",
  ""extraNext"": [""新装时在安装向导里手动选择建议的目录，不要一路点下一步。"", ""已经装好且路径正确时保持现状，不要为了改路径重装。""],
  ""confidence"": ""high"",
  ""reason"": ""它是需要正常安装的普通桌面应用，用途与即时通讯及协作相符。""
}";
            string badSuggestion = @"{""name"":""错误建议"",""ruleId"":""installed-app"",""downloadId"":""inbox"",""parameters"":{""category"":""Office"",""softwareName"":""BogusApp""},""extraWhy"":""不应覆盖草稿"",""extraNext"":[],""confidence"":""high"",""reason"":""故意返回未登记类别测试校验。""}";
            AiRouteAdvisor.TransportOverride = delegate(AiConnectionSettings settings, string system, string user)
            {
                seenSystem = system;
                seenUser = user;
                return goodSuggestion;
            };
            try
            {
                using (RecordDialog dialog = new RecordDialog(store, RecordKind.App, null))
                {
                    dialog.Show();
                    Pump(240);
                    TextBox aiInput = FindByAccessible<TextBox>(dialog, "AI 描述");
                    Button aiButton = FindButton(dialog, "AI 判断并填入");
                    TextBox nameBox = FindByAccessible<TextBox>(dialog, "应用名称");
                    TextBox extraWhy = FindByAccessible<TextBox>(dialog, "补充说明");
                    TextBox extraNext = FindByAccessible<TextBox>(dialog, "额外步骤");
                    Button saveButton = FindButton(dialog, "添加应用");
                    Label aiStatus = (Label)GetField(dialog, "aiStatusLabel");
                    Check("new-app form exposes AI prompt, action, settings and status controls",
                        aiInput != null && aiButton != null && aiStatus != null && FindButton(dialog, "AI 设置") != null && nameBox != null && saveButton != null, "");
                    if (aiInput == null || aiButton == null || nameBox == null || saveButton == null || extraWhy == null || extraNext == null) { ClosePreview(dialog); return; }

                    // Clicking without a description or name keeps a friendly inline hint.
                    aiButton.PerformClick();
                    Pump(100);
                    Label errorLabel = (Label)GetField(dialog, "errorLabel");
                    Check("AI empty input is blocked without calling a model", errorLabel.Text.Contains("AI 描述框") && seenUser == "", errorLabel.Text);

                    aiInput.Text = "刚下载了腾讯会议安装包，应该装到哪里？";
                    Pump(60);
                    aiButton.PerformClick();
                    DateTime deadline = DateTime.UtcNow.AddSeconds(8);
                    while (DateTime.UtcNow < deadline && !(nameBox.Text == "腾讯会议" && aiButton.Enabled)) Pump(40);
                    Check("AI click runs in background then fills application name", nameBox.Text == "腾讯会议", nameBox.Text);
                    Check("AI request carries current rules, actual categories and user description",
                        seenSystem.Contains("只输出一个合法 JSON") && seenUser.Contains("刚下载了腾讯会议安装包") && seenUser.Contains("installed-app") && seenUser.Contains("Network") && seenUser.Contains("Weixin"), "");
                    Check("AI fills rule and download location draft", (string)GetField(dialog, "draftRuleId") == "installed-app" && (string)GetField(dialog, "draftDownloadId") == "inbox", "");
                    Dictionary<string, Control> paramControls = (Dictionary<string, Control>)GetField(dialog, "paramControls");
                    Label diagnosticError = (Label)GetField(dialog, "errorLabel");
                    Check("AI fills category and softwareName into real form controls", paramControls.ContainsKey("category") && paramControls.ContainsKey("softwareName") && paramControls["category"].Text == "IM" && paramControls["softwareName"].Text == "TencentMeeting", "keys=" + String.Join(",", new List<string>(paramControls.Keys).ToArray()) + " error=" + diagnosticError.Text);
                    Check("AI fills extra reason and additional steps", extraWhy.Text.Contains("音视频会议") && extraNext.Text.Contains("新装时") && extraNext.Text.Contains("已经装好且路径正确时"), extraWhy.Text);
                    Check("AI fill reports confidence and keeps reason for review", aiStatus.Text.Contains("已填入") && aiStatus.Text.Contains("高") && (aiStatus.AccessibleDescription ?? "").Contains("普通桌面应用"), aiStatus.Text + " error=" + diagnosticError.Text);
                    Check("AI only fills the form and never auto-saves", store.State.apps.Count == initialAppCount && File.Exists(Path.Combine(flowDir, "roadmap.json")) == false, "apps=" + store.State.apps.Count);
                    MethodInfo dirty = typeof(RecordDialog).GetMethod("IsDirty", BindingFlags.Instance | BindingFlags.NonPublic);
                    Check("AI-filled form is marked as unsaved changes", dirty != null && (bool)dirty.Invoke(dialog, null), "");
                    Check("AI and save controls re-enable after background work", aiButton.Enabled && saveButton.Enabled, "");
                    Capture(dialog, "21-ai-filled-app.png");

                    // Invalid model output must be rejected and must not overwrite the draft.
                    AiRouteAdvisor.TransportOverride = delegate(AiConnectionSettings settings, string system, string user) { return badSuggestion; };
                    aiInput.Text = "把某某软件当作 Office 类别应用来归档";
                    Pump(60);
                    aiButton.PerformClick();
                    deadline = DateTime.UtcNow.AddSeconds(8);
                    while (DateTime.UtcNow < deadline && !(aiStatus.Text.Contains("失败") && aiButton.Enabled)) Pump(40);
                    Check("unregistered AI category reports inline error", errorLabel.Text.Contains("AI 判断失败") && errorLabel.Text.Contains("未登记"), errorLabel.Text);
                    Check("failed AI verdict keeps the previously filled draft untouched", nameBox.Text == "腾讯会议" && paramControls.ContainsKey("category") && paramControls["category"].Text == "IM" && paramControls.ContainsKey("softwareName") && paramControls["softwareName"].Text == "TencentMeeting", "");
                    Check("controls recover after a failed AI verdict", aiButton.Enabled && saveButton.Enabled && aiStatus.Text.Contains("失败"), aiStatus.Text);

                    // User reviews and saves through the normal button.
                    saveButton.PerformClick();
                    Pump(260);
                    AppDefinition saved = null;
                    for (int i = 0; i < store.State.apps.Count; i++) if (store.State.apps[i].name == "腾讯会议") saved = store.State.apps[i];
                    Check("reviewed AI suggestion saves as a normal app", store.State.apps.Count == initialAppCount + 1 && saved != null && saved.ruleId == "installed-app" && saved.downloadId == "inbox", "");
                    CompiledRoute savedRoute = saved == null ? new CompiledRoute() : RoadmapEngine.CompileRoute(store.State, saved, DateTime.Now);
                    Check("saved AI-assisted app compiles to the configured target", saved != null && savedRoute.Target == Env(@"%LOCALAPPDATA%\Programs\IM\TencentMeeting") && savedRoute.CanCopyTarget && savedRoute.NextSteps.Count >= 4, savedRoute.Target);
                    RoadmapStore reload = new RoadmapStore(flowDir);
                    reload.Load();
                    Check("AI-assisted app persists across reload", reload.State.apps.Count == initialAppCount + 1 && (RoadmapEngine.FindApp(reload.State, "app-tencent-meeting") != null || reload.State.apps[reload.State.apps.Count - 1].name == "腾讯会议"), "");
                }
            }
            finally
            {
                AiRouteAdvisor.TransportOverride = null;
            }

            // Real settings dialog: validate fields, save an isolated DPAPI-protected key.
            string settingsDir = Path.Combine(flowDir, "ui-ai-settings");
            using (AiSettingsDialog settingsDialog = new AiSettingsDialog(settingsDir))
            {
                settingsDialog.Show();
                Pump(220);
                TextBox endpointBox = FindByAccessible<TextBox>(settingsDialog, "AI 接口地址");
                TextBox modelBox = FindByAccessible<TextBox>(settingsDialog, "AI 模型");
                TextBox keyBox = FindByAccessible<TextBox>(settingsDialog, "AI API Key");
                Button saveSettings = FindButton(settingsDialog, "保存设置");
                Check("AI settings dialog exposes editable fields and save action", endpointBox != null && modelBox != null && keyBox != null && saveSettings != null, "");
                if (endpointBox != null && modelBox != null && keyBox != null && saveSettings != null)
                {
                    endpointBox.Text = "https://example.test/v1";
                    modelBox.Text = "ui-test-model";
                    keyBox.Text = "sk-ui-private-test-key";
                    saveSettings.PerformClick();
                    Pump(240);
                }
                string settingsPath = AiSettingsStore.SettingsPath(settingsDir);
                Check("AI settings dialog saves encrypted configuration to isolated folder", File.Exists(settingsPath) && !File.ReadAllText(settingsPath, Encoding.UTF8).Contains("sk-ui-private-test-key"), settingsPath);
                AiConnectionSettings resolved = AiSettingsStore.Resolve(settingsDir);
                Check("AI settings dialog values are reloaded correctly", resolved.Endpoint == "https://example.test/v1" && resolved.Model == "ui-test-model" && resolved.ApiKey == "sk-ui-private-test-key" && resolved.KeySource.Contains("加密保存"), "");
                if (!settingsDialog.IsDisposed) settingsDialog.Close();
            }
        }
    }
}
