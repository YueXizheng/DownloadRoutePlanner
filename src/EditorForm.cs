using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    /// <summary>
    /// Route-map editor. All three tabs are drawn as branching trees:
    /// applications by rule, download locations by parent folder, and rules by
    /// their target root. Each branch can be collapsed and every leaf keeps its
    /// edit/delete actions.
    /// </summary>
    public class EditorForm : ThemedForm
    {
        private class AppTreeGroup
        {
            public string RuleId = "";
            public string RuleName = "";
            public RuleDefinition Rule;
            public List<AppDefinition> Apps = new List<AppDefinition>();
            public bool Expanded;
            public RectangleF HeaderRect;
            public List<RectangleF> ChildRects = new List<RectangleF>();
        }

        private class LocationTreeGroup
        {
            public string ParentPath = "";
            public List<LocationDefinition> Items = new List<LocationDefinition>();
            public bool Expanded;
            public RectangleF HeaderRect;
            public List<RectangleF> LeafRects = new List<RectangleF>();
        }

        private class RuleTreeGroup
        {
            public string TargetRoot = "";
            public List<RuleDefinition> Rules = new List<RuleDefinition>();
            public bool Expanded;
            public RectangleF HeaderRect;
            public List<RectangleF> LeafRects = new List<RectangleF>();
        }

        private readonly RoadmapStore store;
        private readonly bool openNewOnShow;
        private readonly HitMap hits = new HitMap();
        private readonly int[] scrolls = new int[3];
        private readonly HashSet<string> collapsedGroups = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> collapsedLocationGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> collapsedRuleGroups = new HashSet<string>(StringComparer.Ordinal);
        private string hoverKey = "";
        private string focusKey = "";
        private int tabIndex;
        private int listMaxScroll;
        private RectangleF cardRect;
        private RectangleF listRect;
        private int RenderedGroupCount { get; set; }
        private string AppsViewMode { get; set; }
        private string LocationsViewMode { get; set; }
        private string RulesViewMode { get; set; }
        public string AppToReveal { get; private set; }

        public EditorForm(RoadmapStore store, bool openNewApp)
        {
            this.store = store;
            openNewOnShow = openNewApp;
            Text = "编辑路线图";
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int workW = Ui.Logical(work.Width);
            int workH = Ui.Logical(work.Height);
            ClientSize = Ui.Size(Math.Min(1120, Math.Max(940, workW - 72)), Math.Min(790, Math.Max(580, workH - 72)));
            MinimumSize = Ui.Size(Math.Min(960, Math.Max(780, workW - 24)), Math.Min(700, Math.Max(560, workH - 24)));
            BackColor = Palette.Bg;
            ForeColor = Palette.Ink;
            Font = UiFonts.Body;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Shown += delegate
            {
                if (openNewOnShow)
                {
                    BeginInvoke((Action)delegate { OpenRecord(RecordKind.App, null); });
                }
            };
        }

        private int LogicalW { get { return Ui.Logical(ClientSize.Width); } }
        private int LogicalH { get { return Ui.Logical(ClientSize.Height); } }

        protected override void OnThemeChanged()
        {
            BackColor = Palette.Bg;
            ForeColor = Palette.Ink;
        }

        private int CurrentScroll
        {
            get { return scrolls[tabIndex]; }
            set { scrolls[tabIndex] = value; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            hits.Clear();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Palette.Bg);
            g.ScaleTransform(Ui.DpiScale, Ui.DpiScale);
            Draw.AcrylicBackdrop(g, new RectangleF(0f, 0f, ClientSize.Width / Ui.DpiScale, ClientSize.Height / Ui.DpiScale));
            DrawHeader(g);
            DrawTabs(g);
            DrawContent(g);
            if (focusKey.Length > 0) hits.DrawFocus(g, focusKey);
        }

        private void DrawHeader(Graphics g)
        {
            // Page heading on the neutral canvas: original route mark, strong
            // title, quiet description, then a secondary reset and primary done.
            Draw.DrawBrandMark(g, new RectangleF(24f, 18f, 32f, 32f));
            Draw.Label(g, "编辑路线图", UiFonts.Display, new RectangleF(68f, 10f, 500f, 40f), Palette.Ink, Draw.Single);
            Draw.Label(g, "改应用、下载位置和路线规则；保存后相关路线会自动重算，并保存在这台电脑。", UiFonts.Small, new RectangleF(69f, 45f, LogicalW - 370f, 20f), Palette.Muted, Draw.Single);

            RectangleF done = new RectangleF(LogicalW - 24f - 108f, 16f, 108f, 36f);
            bool doneHover = hoverKey == "done";
            Color doneFill = doneHover ? Palette.BrandHover : Palette.Brand;
            Draw.FillRound(g, done, 4f, doneFill);
            Draw.Label(g, "完成", UiFonts.BodyBold, done, Palette.OnBrand, Draw.SingleCenter);
            hits.Add("done", done, delegate { Close(); });

            RectangleF reset = new RectangleF(done.X - 10f - 156f, 16f, 156f, 36f);
            bool resetHover = hoverKey == "reset" || focusKey == "reset";
            if (resetHover)
            {
                Draw.Card(g, reset, 4f, Palette.ErrorSoft, Palette.ErrorLine);
            }
            else
            {
                Draw.Card(g, reset, 4f, Palette.Surface, Palette.BorderStrong);
            }
            Draw.Label(g, "恢复初始路线图", UiFonts.SmallBold, reset, resetHover ? Palette.Error : Palette.Ink, Draw.SingleCenter);
            hits.Add("reset", reset, ResetRoadmap);
        }

        private string TabLabel(int index)
        {
            if (index == 0) return "应用树  " + store.State.apps.Count;
            if (index == 1) return "下载位置  " + store.State.locations.Count;
            return "路线规则  " + store.State.rules.Count;
        }

        private void DrawTabs(Graphics g)
        {
            // Settings-style tab row on the neutral canvas: an active white
            // tab with hairline border and the accent underline; inactive tabs
            // are quiet text targets that gain a neutral hover fill.
            float x = 24f;
            float y = 78f;
            float[] widths = new float[3];
            for (int i = 0; i < 3; i++)
            {
                int measured = Draw.TextWidth(TabLabel(i), UiFonts.BodyBold);
                widths[i] = Math.Max(120f, measured + 52f);
            }
            using (Pen rule = new Pen(Palette.Border, 1f))
                g.DrawLine(rule, 24f, y + 39f, LogicalW - 24f, y + 39f);
            for (int i = 0; i < 3; i++)
            {
                string text = TabLabel(i);
                float w = widths[i];
                RectangleF tab = new RectangleF(x, y + 1f, w, 37f);
                string key = "tab:" + i;
                bool selected = tabIndex == i;
                bool hover = hoverKey == key || focusKey == key;
                if (selected)
                {
                    Draw.Card(g, tab, 4f, Palette.Surface, Palette.CardBorder);
                    Draw.FillRound(g, new RectangleF(tab.X + (tab.Width - 28f) / 2f, tab.Bottom - 3.5f, 28f, 3f), 1.5f, Palette.Brand);
                }
                else if (hover) Draw.FillRound(g, tab, 4f, Palette.Hover);
                Draw.Label(g, text, UiFonts.BodyBold, new RectangleF(tab.X, tab.Y - 1f, tab.Width, tab.Height - 1f),
                    selected || hover ? Palette.Ink : Palette.Muted, Draw.SingleCenter);
                int idx = i;
                hits.Add(key, tab, delegate { SwitchTab(idx); });
                x += w + 4f;
            }
        }

        private void SwitchTab(int index)
        {
            if (tabIndex == index) return;
            tabIndex = index;
            hoverKey = "";
            Invalidate();
        }

        private void DrawContent(Graphics g)
        {
            cardRect = new RectangleF(24f, 130f, LogicalW - 48f, LogicalH - 130f - 20f);
            Draw.GlassPanel(g, cardRect, 8f);
            float x = cardRect.X + 24f;
            float y = cardRect.Y + 18f;
            string title, desc, addLabel;
            if (tabIndex == 0)
            {
                title = "应用树";
                desc = "按路线规则分组；点分组可收起或展开，点应用右侧「编辑 / 删除」维护。";
                addLabel = "添加应用";
            }
            else if (tabIndex == 1)
            {
                title = "下载位置树";
                desc = "按所在文件夹分组；点分组可收起或展开，路径里的 YYYY-MM 会在规划页按当月解析。";
                addLabel = "添加位置";
            }
            else
            {
                title = "路线规则树";
                desc = "按目标根目录分组；点分组可收起或展开，改一条规则会重算所有使用它的应用。";
                addLabel = "添加规则";
            }
            Draw.Label(g, title, UiFonts.H2, new RectangleF(x, y, 480f, 30f), Palette.Ink, Draw.Single);
            Draw.Label(g, desc, UiFonts.Small, new RectangleF(x, y + 32f, cardRect.Width - 220f, 22f), Palette.Muted, Draw.Single);

            int labelWidth = Draw.TextWidth(addLabel, UiFonts.SmallBold);
            float addW = labelWidth + 50f;
            RectangleF add = new RectangleF(cardRect.Right - 24f - addW, y + 1f, addW, 34f);
            bool addHover = hoverKey == "add" || focusKey == "add";
            Color addFill = addHover ? Palette.BrandHover : Palette.Brand;
            Draw.FillRound(g, add, 4f, addFill);
            Draw.IconPlus(g, new RectangleF(add.X + 14f, add.Y + 9.5f, 15f, 15f), Palette.OnBrand, 1.7f);
            Draw.Label(g, addLabel, UiFonts.SmallBold, new RectangleF(add.X + 35f, add.Y, add.Width - 40f, add.Height), Palette.OnBrand, Draw.Single);
            hits.Add("add", add, delegate { OpenRecord((RecordKind)tabIndex, null); });

            listRect = new RectangleF(cardRect.X + 20f, cardRect.Y + 88f, cardRect.Width - 40f, cardRect.Height - 88f - 18f);
            RectangleF? previousLabelClip = Draw.PushLabelClip(listRect);
            if (tabIndex == 0) DrawAppsTree(g);
            else if (tabIndex == 1) DrawLocationsTree(g);
            else DrawRulesTree(g);
            Draw.PopLabelClip(previousLabelClip);
        }

        private void DrawVerticalScroll(Graphics g, int contentHeight)
        {
            if (listMaxScroll <= 0) return;
            float trackX = listRect.Right - 4.5f;
            float trackY = listRect.Y + 2f;
            float trackH = listRect.Height - 4f;
            float visible = listRect.Height / Math.Max(listRect.Height + 1f, contentHeight);
            float thumbH = Math.Max(34f, trackH * visible);
            float thumbY = trackY + (trackH - thumbH) * (CurrentScroll / (float)listMaxScroll);
            Draw.FillRound(g, new RectangleF(trackX, trackY, 3.5f, trackH), 1.75f, Palette.ScrollTrack);
            Draw.FillRound(g, new RectangleF(trackX, thumbY, 3.5f, thumbH), 1.75f, Palette.ScrollThumb);
        }

        private void ClampScroll(int contentHeight)
        {
            listMaxScroll = Math.Max(0, contentHeight - (int)listRect.Height);
            if (CurrentScroll > listMaxScroll) CurrentScroll = listMaxScroll;
            if (CurrentScroll < 0) CurrentScroll = 0;
        }

        // ------------------------------------------------------------------
        // Applications tab: rule groups as branches, apps as leaves.
        // ------------------------------------------------------------------

        private List<AppTreeGroup> BuildAppGroups()
        {
            List<AppTreeGroup> groups = new List<AppTreeGroup>();
            Dictionary<string, AppTreeGroup> byRule = new Dictionary<string, AppTreeGroup>(StringComparer.Ordinal);
            Roadmap map = store.State;
            for (int i = 0; i < map.apps.Count; i++)
            {
                AppDefinition app = map.apps[i];
                RuleDefinition rule = RoadmapEngine.FindRule(map, app.ruleId);
                string groupId = rule != null ? rule.id : "__unassigned__";
                AppTreeGroup group;
                if (!byRule.TryGetValue(groupId, out group))
                {
                    group = new AppTreeGroup();
                    group.RuleId = groupId;
                    group.Rule = rule;
                    group.RuleName = rule != null ? rule.name : "未匹配路线规则";
                    byRule[groupId] = group;
                    groups.Add(group);
                }
                group.Apps.Add(app);
            }
            return groups;
        }

        private void DrawAppsTree(Graphics g)
        {
            AppsViewMode = "tree";
            RenderedGroupCount = 0;
            if (store.State.apps.Count == 0)
            {
                Draw.Label(g, "路线图里还没有应用。点击右上角“添加应用”，生成第一条路线。", UiFonts.Body,
                    new RectangleF(listRect.X + 16f, listRect.Y + 24f, listRect.Width - 32f, 26f), Palette.Muted, Draw.Single);
                DrawVerticalScroll(g, 0);
                return;
            }

            List<AppTreeGroup> groups = BuildAppGroups();
            RenderedGroupCount = groups.Count;
            const float rootH = 42f, groupH = 42f, childH = 60f, childGap = 6f, groupGap = 16f;
            const float rootW = 264f, groupIndent = 36f, childIndent = 30f;

            // First pass: total content height (independent of current scroll).
            float total = 6f + rootH + 14f;
            for (int i = 0; i < groups.Count; i++)
            {
                AppTreeGroup group = groups[i];
                group.Expanded = !collapsedGroups.Contains(group.RuleId);
                total += groupH;
                if (group.Expanded && group.Apps.Count > 0)
                {
                    total += 6f + group.Apps.Count * childH + (group.Apps.Count - 1) * childGap + 8f;
                }
                total += groupGap;
            }
            int contentH = (int)Math.Ceiling(total - groupGap + 8f);
            ClampScroll(contentH);

            // Second pass: lay out logical rectangles with the clamped scroll.
            float originY = listRect.Y - CurrentScroll;
            float y = originY + 6f;
            float rootX = listRect.X + 4f;
            RectangleF rootRect = new RectangleF(rootX, y, rootW, rootH);
            y += rootH + 14f;
            float groupX = rootX + groupIndent;
            float groupW = listRect.Right - 12f - groupX;
            float childX = groupX + childIndent;
            float childW = groupW - childIndent;
            for (int i = 0; i < groups.Count; i++)
            {
                AppTreeGroup group = groups[i];
                group.ChildRects = new List<RectangleF>();
                group.HeaderRect = new RectangleF(groupX, y, groupW, groupH);
                y += groupH;
                if (group.Expanded && group.Apps.Count > 0)
                {
                    y += 6f;
                    for (int a = 0; a < group.Apps.Count; a++)
                    {
                        group.ChildRects.Add(new RectangleF(childX, y, childW, childH));
                        y += childH;
                        if (a + 1 < group.Apps.Count) y += childGap;
                    }
                    y += 8f;
                }
                y += groupGap;
            }

            GraphicsState saved = g.Save();
            g.SetClip(listRect);

            // Root node.
            Draw.Card(g, rootRect, 8f, Palette.BrandSoft, Palette.BrandLine);
            Draw.IconBranch(g, new RectangleF(rootRect.X + 12f, rootRect.Y + 13f, 16f, 16f), Palette.BrandDark, 1.25f);
            Draw.Label(g, "全部应用", UiFonts.H3, new RectangleF(rootRect.X + 36f, rootRect.Y + 8f, 76f, 26f), Palette.Ink, Draw.Single);
            string countText = store.State.apps.Count.ToString();
            float countW = Math.Max(30f, Draw.TextWidth(countText, UiFonts.TinyBold) + 16f);
            RectangleF rootPill = new RectangleF(rootRect.X + 114f, rootRect.Y + 11f, countW, 20f);
            Draw.FillRound(g, rootPill, 10f, Palette.Surface);
            Draw.StrokeRound(g, rootPill, 10f, Palette.BrandLine, 1f);
            Draw.Label(g, countText, UiFonts.TinyBold, rootPill, Palette.BrandDark, Draw.SingleCenter);
            Draw.Label(g, "按 " + groups.Count + " 条规则分组", UiFonts.Tiny, new RectangleF(rootPill.Right + 9f, rootRect.Y + 10f, rootRect.Right - rootPill.Right - 18f, 22f), Palette.Muted, Draw.Single);

            // Root-to-group trunk.
            if (groups.Count > 0)
            {
                float trunkX = rootRect.X + 20f;
                float lastCenter = groups[groups.Count - 1].HeaderRect.Y + groupH / 2f;
                using (Pen rail = new Pen(Palette.TreeLineStrong, 2f))
                {
                    rail.StartCap = LineCap.Round;
                    rail.EndCap = LineCap.Round;
                    rail.LineJoin = LineJoin.Round;
                    g.DrawLine(rail, trunkX, rootRect.Bottom, trunkX, lastCenter);
                    for (int i = 0; i < groups.Count; i++)
                    {
                        float cy = groups[i].HeaderRect.Y + groupH / 2f;
                        g.DrawLine(rail, trunkX, cy, groups[i].HeaderRect.X, cy);
                    }
                }
            }

            for (int i = 0; i < groups.Count; i++)
            {
                AppTreeGroup group = groups[i];
                RectangleF gr = group.HeaderRect;
                string groupKey = "group:" + group.RuleId;
                bool groupHover = hoverKey == groupKey;
                bool headerFullyVisible = gr.Y >= listRect.Y - 0.5f && gr.Bottom <= listRect.Bottom + 0.5f;

                Draw.Glass(g, gr, 10f, Palette.GlassSoftTop, Palette.GlassSoftBottom, groupHover ? Palette.BrandBright : Palette.GlassSoftBorder, false);
                if (groupHover) { Draw.FillRound(g, gr, 10f, Palette.GlassHover); Draw.StrokeRound(g, gr, 10f, Palette.BrandBright, 1f); }
                Draw.IconBranch(g, new RectangleF(gr.X + 12f, gr.Y + 14f, 15f, 15f), Palette.BrandDark, 1.15f);

                string groupCount = group.Apps.Count.ToString();
                float pillW = Math.Max(30f, Draw.TextWidth(groupCount, UiFonts.TinyBold) + 16f);
                RectangleF countPill = new RectangleF(gr.Right - 26f - pillW, gr.Y + 11f, pillW, 20f);
                Draw.FillRound(g, countPill, 10f, Palette.Surface);
                Draw.StrokeRound(g, countPill, 10f, Palette.GlassInsetBorder, 1f);
                Draw.Label(g, groupCount, UiFonts.TinyBold, countPill, Palette.BrandDark, Draw.SingleCenter);
                float rightLimit = countPill.X - 8f;

                int missing = 0;
                for (int a = 0; a < group.Apps.Count; a++)
                {
                    CompiledRoute probe = RoadmapEngine.CompileRoute(store.State, group.Apps[a], DateTime.Now);
                    if (probe.MissingParams.Count > 0) missing++;
                }
                if (missing > 0)
                {
                    string missText = missing + " 项待补全";
                    float missW = Draw.TextWidth(missText, UiFonts.TinyBold) + 14f;
                    RectangleF missPill = new RectangleF(rightLimit - missW, gr.Y + 11f, missW, 20f);
                    Draw.FillRound(g, missPill, 10f, Palette.WarnSoft);
                    Draw.StrokeRound(g, missPill, 10f, Palette.WarnLine, 1f);
                    Draw.Label(g, missText, UiFonts.TinyBold, missPill, Palette.Warn, Draw.SingleCenter);
                    rightLimit = missPill.X - 8f;
                }
                float nameX = gr.X + 36f;
                float nameW = Math.Max(60f, rightLimit - nameX - 4f);
                Draw.Label(g, group.RuleName, UiFonts.H3, new RectangleF(nameX, gr.Y + 8f, nameW, 26f), Palette.Ink, Draw.Single);
                if (group.Expanded) Draw.IconChevronDown(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted);
                else Draw.IconChevron(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted, true);
                if (headerFullyVisible)
                {
                    string groupId = group.RuleId;
                    hits.Add(groupKey, gr, delegate { ToggleGroup(groupId); });
                }

                if (group.Expanded && group.Apps.Count > 0)
                {
                    // Group-to-app branches.
                    float childTrunkX = gr.X + 15f;
                    float lastChildCenter = group.ChildRects[group.ChildRects.Count - 1].Y + childH / 2f;
                    using (Pen branch = new Pen(Palette.TreeLine, 1.7f))
                    {
                        branch.StartCap = LineCap.Round;
                        branch.EndCap = LineCap.Round;
                        branch.LineJoin = LineJoin.Round;
                        g.DrawLine(branch, childTrunkX, gr.Bottom, childTrunkX, lastChildCenter);
                        for (int a = 0; a < group.ChildRects.Count; a++)
                        {
                            RectangleF cr = group.ChildRects[a];
                            g.DrawLine(branch, childTrunkX, cr.Y + childH / 2f, cr.X, cr.Y + childH / 2f);
                        }
                    }
                }

                for (int a = 0; a < group.ChildRects.Count; a++)
                {
                    RectangleF cr = group.ChildRects[a];
                    if (cr.Bottom < listRect.Y - 1f || cr.Y > listRect.Bottom + 1f) continue;
                    bool leafFullyVisible = cr.Y >= listRect.Y - 0.5f && cr.Bottom <= listRect.Bottom + 0.5f;
                    DrawAppLeaf(g, cr, group.Apps[a], leafFullyVisible);
                }
            }
            g.Restore(saved);
            DrawVerticalScroll(g, contentH);
        }

        private void ToggleGroup(string ruleId)
        {
            if (!collapsedGroups.Remove(ruleId)) collapsedGroups.Add(ruleId);
            hoverKey = "";
            Invalidate();
        }

        private void DrawAppLeaf(Graphics g, RectangleF rect, AppDefinition app, bool interactive)
        {
            Draw.GlassInset(g, rect, 10f);
            RectangleF avatar = new RectangleF(rect.X + 12f, rect.Y + 15f, 30f, 30f);
            Draw.AppGlyph(g, avatar, app.name, UiFonts.BodyBold);

            RectangleF delete = new RectangleF(rect.Right - 10f - 50f, rect.Y + 17f, 50f, 26f);
            RectangleF edit = new RectangleF(delete.X - 4f - 50f, rect.Y + 17f, 50f, 26f);
            DrawAction(g, "edit:app:" + app.id, "编辑", edit, false);
            DrawAction(g, "del:app:" + app.id, "删除", delete, true);
            if (interactive)
            {
                string appId = app.id;
                hits.Add("edit:app:" + appId, edit, delegate { OpenRecord(RecordKind.App, appId); });
                hits.Add("del:app:" + appId, delete, delegate { DeleteApp(appId); });
            }

            float nameX = rect.X + 52f;
            float nameMaxW = Math.Max(80f, edit.X - 10f - nameX);
            int nameTextW = Draw.TextWidth(app.name, UiFonts.H3);
            float nameW = Math.Min(nameMaxW, nameTextW + 4f);
            Draw.Label(g, app.name, UiFonts.H3, new RectangleF(nameX, rect.Y + 7f, nameW, 24f), Palette.Ink, Draw.Single);

            RuleDefinition rule = RoadmapEngine.FindRule(store.State, app.ruleId);
            CompiledRoute route = RoadmapEngine.CompileRoute(store.State, app, DateTime.Now);
            string chipText = rule == null ? "规则缺失" : (route.MissingParams.Count > 0 ? "缺参 · 待补全" : "");
            if (chipText.Length > 0)
            {
                float chipX = nameX + nameW + 8f;
                if (chipX < edit.X - 74f)
                {
                    Color chipFill = rule == null ? Palette.ErrorSoft : Palette.WarnSoft;
                    Color chipBorder = rule == null ? Palette.ErrorLine : Palette.WarnLine;
                    Color chipInk = rule == null ? Palette.Error : Palette.Warn;
                    Draw.DrawChip(g, chipText, ref chipX, rect.Y + 8f, chipFill, chipBorder, chipInk);
                }
            }

            float pathW = Math.Max(80f, edit.X - 10f - nameX);
            string pathText = route.Target.Trim().Length == 0 ? "未设置目标路径" : route.Target;
            Color pathColor = route.MissingParams.Count > 0 || rule == null ? Palette.Error : Palette.Muted;
            Draw.Label(g, pathText, UiFonts.Mono, new RectangleF(nameX, rect.Y + 31f, pathW, 21f), pathColor, Draw.Single);
        }

        // ------------------------------------------------------------------
        // Locations tab: download locations grouped as a folder tree.
        // ------------------------------------------------------------------

        private void DrawTreeRootCard(Graphics g, RectangleF rect, string title, int count, string summary, bool folderIcon)
        {
            Draw.Card(g, rect, 8f, Palette.BrandSoft, Palette.BrandLine);
            RectangleF iconRect = new RectangleF(rect.X + 12f, rect.Y + 13f, 16f, 16f);
            if (folderIcon) Draw.IconFolder(g, iconRect, Palette.BrandDark);
            else Draw.IconBranch(g, iconRect, Palette.BrandDark, 1.25f);
            float titleX = rect.X + 36f;
            int titleW = Draw.TextWidth(title, UiFonts.H3);
            Draw.Label(g, title, UiFonts.H3, new RectangleF(titleX, rect.Y + 8f, titleW + 6f, 26f), Palette.Ink, Draw.Single);
            string countText = count.ToString();
            float countW = Math.Max(30f, Draw.TextWidth(countText, UiFonts.TinyBold) + 16f);
            RectangleF pill = new RectangleF(titleX + titleW + 8f, rect.Y + 11f, countW, 20f);
            Draw.FillRound(g, pill, 10f, Palette.Surface);
            Draw.StrokeRound(g, pill, 10f, Palette.BrandLine, 1f);
            Draw.Label(g, countText, UiFonts.TinyBold, pill, Palette.BrandDark, Draw.SingleCenter);
            Draw.Label(g, summary, UiFonts.Tiny, new RectangleF(pill.Right + 9f, rect.Y + 10f, Math.Max(20f, rect.Right - pill.Right - 18f), 22f), Palette.Muted, Draw.Single);
        }

        private void DrawRootToGroups(Graphics g, RectangleF rootRect, List<RectangleF> headers, float groupH)
        {
            if (headers.Count == 0) return;
            float trunkX = rootRect.X + 20f;
            float lastCenter = headers[headers.Count - 1].Y + groupH / 2f;
            using (Pen rail = new Pen(Palette.TreeLineStrong, 2f))
            {
                rail.StartCap = LineCap.Round;
                rail.EndCap = LineCap.Round;
                rail.LineJoin = LineJoin.Round;
                g.DrawLine(rail, trunkX, rootRect.Bottom, trunkX, lastCenter);
                for (int i = 0; i < headers.Count; i++)
                {
                    float cy = headers[i].Y + groupH / 2f;
                    g.DrawLine(rail, trunkX, cy, headers[i].X, cy);
                }
            }
        }

        private void DrawGroupToLeaves(Graphics g, RectangleF header, List<RectangleF> leaves, float leafH)
        {
            if (leaves.Count == 0) return;
            float trunkX = header.X + 15f;
            float lastCenter = leaves[leaves.Count - 1].Y + leafH / 2f;
            using (Pen branch = new Pen(Palette.TreeLine, 1.7f))
            {
                branch.StartCap = LineCap.Round;
                branch.EndCap = LineCap.Round;
                branch.LineJoin = LineJoin.Round;
                g.DrawLine(branch, trunkX, header.Bottom, trunkX, lastCenter);
                for (int i = 0; i < leaves.Count; i++)
                {
                    float cy = leaves[i].Y + leafH / 2f;
                    g.DrawLine(branch, trunkX, cy, leaves[i].X, cy);
                }
            }
        }

        private static string ParentFolder(string path)
        {
            string norm = Environment.ExpandEnvironmentVariables((path ?? "").Trim()).Replace('/', '\\');
            while (norm.Length > 3 && norm.EndsWith("\\")) norm = norm.Substring(0, norm.Length - 1);
            if (norm.Length == 0) return "其他位置";
            int idx = norm.LastIndexOf('\\');
            if (idx < 0) return "其他位置";
            if (idx == 0) return "\\";
            if (idx <= 2 && norm.Length >= 2 && norm[1] == ':') return norm.Substring(0, 3);
            return norm.Substring(0, idx);
        }

        private List<LocationTreeGroup> BuildLocationGroups()
        {
            List<LocationTreeGroup> groups = new List<LocationTreeGroup>();
            Dictionary<string, LocationTreeGroup> byParent = new Dictionary<string, LocationTreeGroup>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < store.State.locations.Count; i++)
            {
                LocationDefinition item = store.State.locations[i];
                string parent = ParentFolder(item.path);
                LocationTreeGroup group;
                if (!byParent.TryGetValue(parent, out group))
                {
                    group = new LocationTreeGroup();
                    group.ParentPath = parent;
                    byParent[parent] = group;
                    groups.Add(group);
                }
                group.Items.Add(item);
            }
            return groups;
        }

        private void ToggleLocationGroup(string parentPath)
        {
            if (!collapsedLocationGroups.Remove(parentPath)) collapsedLocationGroups.Add(parentPath);
            hoverKey = "";
            Invalidate();
        }

        private void DrawLocationsTree(Graphics g)
        {
            LocationsViewMode = "tree";
            AppsViewMode = "locations";
            RulesViewMode = "";
            RenderedGroupCount = 0;
            List<LocationDefinition> items = store.State.locations;
            if (items.Count == 0)
            {
                Draw.Label(g, "路线图里还没有下载位置。点击右上角“添加位置”，创建第一个存放目录。", UiFonts.Body,
                    new RectangleF(listRect.X + 16f, listRect.Y + 24f, listRect.Width - 32f, 26f), Palette.Muted, Draw.Single);
                DrawVerticalScroll(g, 0);
                return;
            }
            List<LocationTreeGroup> groups = BuildLocationGroups();
            RenderedGroupCount = groups.Count;
            const float rootH = 42f, groupH = 42f, leafH = 78f, leafGap = 6f, groupGap = 16f;

            float total = 6f + rootH + 14f;
            for (int i = 0; i < groups.Count; i++)
            {
                LocationTreeGroup group = groups[i];
                group.Expanded = !collapsedLocationGroups.Contains(group.ParentPath);
                total += groupH;
                if (group.Expanded && group.Items.Count > 0)
                    total += 6f + group.Items.Count * leafH + (group.Items.Count - 1) * leafGap + 8f;
                total += groupGap;
            }
            int contentH = (int)Math.Ceiling(total - groupGap + 8f);
            ClampScroll(contentH);

            float originY = listRect.Y - CurrentScroll;
            float y = originY + 6f;
            float rootX = listRect.X + 4f;
            RectangleF rootRect = new RectangleF(rootX, y, 304f, rootH);
            y += rootH + 14f;
            float groupX = rootX + 36f;
            float groupW = listRect.Right - 12f - groupX;
            float leafX = groupX + 30f;
            float leafW = groupW - 30f;
            for (int i = 0; i < groups.Count; i++)
            {
                LocationTreeGroup group = groups[i];
                group.LeafRects = new List<RectangleF>();
                group.HeaderRect = new RectangleF(groupX, y, groupW, groupH);
                y += groupH;
                if (group.Expanded && group.Items.Count > 0)
                {
                    y += 6f;
                    for (int a = 0; a < group.Items.Count; a++)
                    {
                        group.LeafRects.Add(new RectangleF(leafX, y, leafW, leafH));
                        y += leafH;
                        if (a + 1 < group.Items.Count) y += leafGap;
                    }
                    y += 8f;
                }
                y += groupGap;
            }

            GraphicsState saved = g.Save();
            g.SetClip(listRect);
            DrawTreeRootCard(g, rootRect, "全部下载位置", items.Count, "按 " + groups.Count + " 个文件夹分组", true);
            List<RectangleF> headers = new List<RectangleF>();
            for (int i = 0; i < groups.Count; i++) headers.Add(groups[i].HeaderRect);
            DrawRootToGroups(g, rootRect, headers, groupH);

            for (int i = 0; i < groups.Count; i++)
            {
                LocationTreeGroup group = groups[i];
                RectangleF gr = group.HeaderRect;
                string groupKey = "group:loc:" + group.ParentPath;
                bool groupHover = hoverKey == groupKey;
                bool headerFullyVisible = gr.Y >= listRect.Y - 0.5f && gr.Bottom <= listRect.Bottom + 0.5f;
                Draw.Glass(g, gr, 10f, Palette.GlassSoftTop, Palette.GlassSoftBottom, groupHover ? Palette.BrandBright : Palette.GlassSoftBorder, false);
                if (groupHover) { Draw.FillRound(g, gr, 10f, Palette.GlassHover); Draw.StrokeRound(g, gr, 10f, Palette.BrandBright, 1f); }
                Draw.IconFolder(g, new RectangleF(gr.X + 12f, gr.Y + 13f, 16f, 16f), Palette.BrandDark);

                string countText = group.Items.Count.ToString();
                float pillW = Math.Max(30f, Draw.TextWidth(countText, UiFonts.TinyBold) + 16f);
                RectangleF countPill = new RectangleF(gr.Right - 26f - pillW, gr.Y + 11f, pillW, 20f);
                Draw.FillRound(g, countPill, 10f, Palette.Surface);
                Draw.StrokeRound(g, countPill, 10f, Palette.GlassInsetBorder, 1f);
                Draw.Label(g, countText, UiFonts.TinyBold, countPill, Palette.BrandDark, Draw.SingleCenter);
                float nameX = gr.X + 36f;
                float nameW = Math.Max(60f, countPill.X - 8f - nameX);
                Draw.Label(g, group.ParentPath, UiFonts.MonoBold, new RectangleF(nameX, gr.Y + 9f, nameW, 24f), Palette.Ink, Draw.Single);
                if (group.Expanded) Draw.IconChevronDown(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted);
                else Draw.IconChevron(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted, true);
                if (headerFullyVisible)
                {
                    string parent = group.ParentPath;
                    hits.Add(groupKey, gr, delegate { ToggleLocationGroup(parent); });
                }
                if (group.Expanded) DrawGroupToLeaves(g, gr, group.LeafRects, leafH);
                for (int a = 0; a < group.LeafRects.Count; a++)
                {
                    RectangleF lr = group.LeafRects[a];
                    if (lr.Bottom < listRect.Y - 1f || lr.Y > listRect.Bottom + 1f) continue;
                    bool leafFullyVisible = lr.Y >= listRect.Y - 0.5f && lr.Bottom <= listRect.Bottom + 0.5f;
                    DrawLocationLeaf(g, lr, group.Items[a], leafFullyVisible);
                }
            }
            g.Restore(saved);
            DrawVerticalScroll(g, contentH);
        }

        private void DrawLocationLeaf(Graphics g, RectangleF rect, LocationDefinition item, bool interactive)
        {
            Draw.GlassInset(g, rect, 10f);
            RectangleF tile = new RectangleF(rect.X + 12f, rect.Y + 24f, 30f, 30f);
            Draw.GlassAccentInset(g, tile, 9f, false);
            Draw.IconFolder(g, new RectangleF(tile.X + 7f, tile.Y + 7f, 16f, 16f), Palette.BrandDark);
            RectangleF delete = new RectangleF(rect.Right - 10f - 50f, rect.Y + 26f, 50f, 26f);
            RectangleF edit = new RectangleF(delete.X - 4f - 50f, rect.Y + 26f, 50f, 26f);
            DrawAction(g, "edit:loc:" + item.id, "编辑", edit, false);
            DrawAction(g, "del:loc:" + item.id, "删除", delete, true);
            if (interactive)
            {
                string id = item.id;
                hits.Add("edit:loc:" + id, edit, delegate { OpenRecord(RecordKind.Location, id); });
                hits.Add("del:loc:" + id, delete, delegate { DeleteLocation(id); });
            }
            float textX = rect.X + 52f;
            float textW = Math.Max(80f, edit.X - 10f - textX);
            Draw.Label(g, item.name, UiFonts.H3, new RectangleF(textX, rect.Y + 6f, textW, 24f), Palette.Ink, Draw.Single);
            Draw.Label(g, item.path, UiFonts.Mono, new RectangleF(textX, rect.Y + 29f, textW, 21f), Palette.BrandDark, Draw.Single);
            Draw.Label(g, item.why, UiFonts.Small, new RectangleF(textX, rect.Y + 52f, textW, 19f), Palette.Muted, Draw.Single);
        }

        // ------------------------------------------------------------------
        // Rules tab: rules grouped by their target root, each an expandable branch.
        // ------------------------------------------------------------------

        private static string RuleTargetRoot(string template)
        {
            // Expand %USERPROFILE% and similar variables so the editor groups
            // templates by their real target folder instead of by the raw token.
            string t = Environment.ExpandEnvironmentVariables((template ?? "").Trim()).Replace('/', '\\');
            while (t.Length > 3 && t.EndsWith("\\")) t = t.Substring(0, t.Length - 1);
            if (!(t.Length >= 3 && char.IsLetter(t[0]) && t[1] == ':' && t[2] == '\\')) return "系统固定路径";
            int placeholder = t.IndexOf('{');
            if (placeholder == 3) return "系统固定路径";
            string prefix = (placeholder > 0 ? t.Substring(0, placeholder) : t).TrimEnd('\\');
            if (prefix.Length <= 2) return prefix.ToUpperInvariant() + "\\";
            return prefix;
        }

        private List<RuleTreeGroup> BuildRuleGroups()
        {
            List<RuleTreeGroup> groups = new List<RuleTreeGroup>();
            Dictionary<string, RuleTreeGroup> byRoot = new Dictionary<string, RuleTreeGroup>(StringComparer.Ordinal);
            for (int i = 0; i < store.State.rules.Count; i++)
            {
                RuleDefinition rule = store.State.rules[i];
                string root = RuleTargetRoot(rule.targetTemplate);
                RuleTreeGroup group;
                if (!byRoot.TryGetValue(root, out group))
                {
                    group = new RuleTreeGroup();
                    group.TargetRoot = root;
                    byRoot[root] = group;
                    groups.Add(group);
                }
                group.Rules.Add(rule);
            }
            groups.Sort(delegate(RuleTreeGroup a, RuleTreeGroup b) { return String.CompareOrdinal(a.TargetRoot, b.TargetRoot); });
            return groups;
        }

        private void ToggleRuleGroup(string targetRoot)
        {
            if (!collapsedRuleGroups.Remove(targetRoot)) collapsedRuleGroups.Add(targetRoot);
            hoverKey = "";
            Invalidate();
        }

        private void DrawRulesTree(Graphics g)
        {
            RulesViewMode = "tree";
            AppsViewMode = "rules";
            LocationsViewMode = "";
            RenderedGroupCount = 0;
            List<RuleDefinition> items = store.State.rules;
            if (items.Count == 0)
            {
                Draw.Label(g, "路线图里还没有路线规则。点击右上角“添加规则”，创建第一条规则。", UiFonts.Body,
                    new RectangleF(listRect.X + 16f, listRect.Y + 24f, listRect.Width - 32f, 26f), Palette.Muted, Draw.Single);
                DrawVerticalScroll(g, 0);
                return;
            }
            List<RuleTreeGroup> groups = BuildRuleGroups();
            RenderedGroupCount = groups.Count;
            const float rootH = 42f, groupH = 42f, leafH = 104f, leafGap = 6f, groupGap = 16f;

            float total = 6f + rootH + 14f;
            for (int i = 0; i < groups.Count; i++)
            {
                RuleTreeGroup group = groups[i];
                group.Expanded = !collapsedRuleGroups.Contains(group.TargetRoot);
                total += groupH;
                if (group.Expanded && group.Rules.Count > 0)
                    total += 6f + group.Rules.Count * leafH + (group.Rules.Count - 1) * leafGap + 8f;
                total += groupGap;
            }
            int contentH = (int)Math.Ceiling(total - groupGap + 8f);
            ClampScroll(contentH);

            float originY = listRect.Y - CurrentScroll;
            float y = originY + 6f;
            float rootX = listRect.X + 4f;
            RectangleF rootRect = new RectangleF(rootX, y, 310f, rootH);
            y += rootH + 14f;
            float groupX = rootX + 36f;
            float groupW = listRect.Right - 12f - groupX;
            float leafX = groupX + 30f;
            float leafW = groupW - 30f;
            for (int i = 0; i < groups.Count; i++)
            {
                RuleTreeGroup group = groups[i];
                group.LeafRects = new List<RectangleF>();
                group.HeaderRect = new RectangleF(groupX, y, groupW, groupH);
                y += groupH;
                if (group.Expanded && group.Rules.Count > 0)
                {
                    y += 6f;
                    for (int a = 0; a < group.Rules.Count; a++)
                    {
                        group.LeafRects.Add(new RectangleF(leafX, y, leafW, leafH));
                        y += leafH;
                        if (a + 1 < group.Rules.Count) y += leafGap;
                    }
                    y += 8f;
                }
                y += groupGap;
            }

            GraphicsState saved = g.Save();
            g.SetClip(listRect);
            DrawTreeRootCard(g, rootRect, "全部路线规则", items.Count, "按 " + groups.Count + " 个目标位置分组", true);
            List<RectangleF> headers = new List<RectangleF>();
            for (int i = 0; i < groups.Count; i++) headers.Add(groups[i].HeaderRect);
            DrawRootToGroups(g, rootRect, headers, groupH);

            for (int i = 0; i < groups.Count; i++)
            {
                RuleTreeGroup group = groups[i];
                RectangleF gr = group.HeaderRect;
                string groupKey = "group:rule:" + group.TargetRoot;
                bool groupHover = hoverKey == groupKey;
                bool headerFullyVisible = gr.Y >= listRect.Y - 0.5f && gr.Bottom <= listRect.Bottom + 0.5f;
                Draw.Glass(g, gr, 10f, Palette.GlassSoftTop, Palette.GlassSoftBottom, groupHover ? Palette.BrandBright : Palette.GlassSoftBorder, false);
                if (groupHover) { Draw.FillRound(g, gr, 10f, Palette.GlassHover); Draw.StrokeRound(g, gr, 10f, Palette.BrandBright, 1f); }
                Draw.IconFolder(g, new RectangleF(gr.X + 12f, gr.Y + 13f, 16f, 16f), Palette.BrandDark);

                string countText = group.Rules.Count.ToString();
                float pillW = Math.Max(30f, Draw.TextWidth(countText, UiFonts.TinyBold) + 16f);
                RectangleF countPill = new RectangleF(gr.Right - 26f - pillW, gr.Y + 11f, pillW, 20f);
                Draw.FillRound(g, countPill, 10f, Palette.Surface);
                Draw.StrokeRound(g, countPill, 10f, Palette.GlassInsetBorder, 1f);
                Draw.Label(g, countText, UiFonts.TinyBold, countPill, Palette.BrandDark, Draw.SingleCenter);
                float nameX = gr.X + 36f;
                float nameW = Math.Max(60f, countPill.X - 8f - nameX);
                bool isDriveRoot = group.TargetRoot.Length >= 2 && group.TargetRoot[1] == ':';
                if (isDriveRoot) Draw.Label(g, group.TargetRoot, UiFonts.MonoBold, new RectangleF(nameX, gr.Y + 9f, nameW, 24f), Palette.Ink, Draw.Single);
                else Draw.Label(g, group.TargetRoot, UiFonts.H3, new RectangleF(nameX, gr.Y + 8f, nameW, 26f), Palette.Ink, Draw.Single);
                if (group.Expanded) Draw.IconChevronDown(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted);
                else Draw.IconChevron(g, new RectangleF(gr.Right - 22f, gr.Y + 14f, 13f, 13f), Palette.Muted, true);
                if (headerFullyVisible)
                {
                    string rootKey = group.TargetRoot;
                    hits.Add(groupKey, gr, delegate { ToggleRuleGroup(rootKey); });
                }
                if (group.Expanded) DrawGroupToLeaves(g, gr, group.LeafRects, leafH);
                for (int a = 0; a < group.LeafRects.Count; a++)
                {
                    RectangleF lr = group.LeafRects[a];
                    if (lr.Bottom < listRect.Y - 1f || lr.Y > listRect.Bottom + 1f) continue;
                    bool leafFullyVisible = lr.Y >= listRect.Y - 0.5f && lr.Bottom <= listRect.Bottom + 0.5f;
                    DrawRuleLeaf(g, lr, group.Rules[a], leafFullyVisible);
                }
            }
            g.Restore(saved);
            DrawVerticalScroll(g, contentH);
        }

        private void DrawRuleLeaf(Graphics g, RectangleF rect, RuleDefinition item, bool interactive)
        {
            Draw.GlassInset(g, rect, 10f);
            RectangleF tile = new RectangleF(rect.X + 12f, rect.Y + 12f, 30f, 30f);
            Draw.GlassAccentInset(g, tile, 9f, true);
            Draw.IconBranch(g, new RectangleF(tile.X + 8f, tile.Y + 8f, 14f, 14f), Palette.VioletDark, 1.1f);
            RectangleF delete = new RectangleF(rect.Right - 10f - 50f, rect.Y + 14f, 50f, 26f);
            RectangleF edit = new RectangleF(delete.X - 4f - 50f, rect.Y + 14f, 50f, 26f);
            DrawAction(g, "edit:rule:" + item.id, "编辑", edit, false);
            DrawAction(g, "del:rule:" + item.id, "删除", delete, true);
            if (interactive)
            {
                string id = item.id;
                hits.Add("edit:rule:" + id, edit, delegate { OpenRecord(RecordKind.Rule, id); });
                hits.Add("del:rule:" + id, delete, delegate { DeleteRule(id); });
            }

            float textX = rect.X + 52f;
            float textW = Math.Max(80f, edit.X - 10f - textX);
            int nameW = Math.Min((int)textW, Draw.TextWidth(item.name, UiFonts.H3) + 4);
            Draw.Label(g, item.name, UiFonts.H3, new RectangleF(textX, rect.Y + 6f, nameW, 24f), Palette.Ink, Draw.Single);

            int used = 0;
            for (int a = 0; a < store.State.apps.Count; a++) if (store.State.apps[a].ruleId == item.id) used++;
            string usage = used == 0 ? "暂无应用" : used + " 个应用";
            float chipW = Draw.TextWidth(usage, UiFonts.TinyBold) + 16f;
            float chipX = textX + nameW + 8f;
            if (chipX + chipW <= edit.X - 8f)
            {
                Color chipFill = used == 0 ? Palette.SurfaceAlt : Palette.BrandSoft;
                Color chipBorder = used == 0 ? Palette.Border : Palette.BrandLine;
                Color chipInk = used == 0 ? Palette.Muted : Palette.BrandDark;
                Draw.DrawChip(g, usage, ref chipX, rect.Y + 7f, chipFill, chipBorder, chipInk);
            }

            Draw.Label(g, item.targetTemplate, UiFonts.Mono, new RectangleF(textX, rect.Y + 30f, textW, 21f), Palette.BrandDark, Draw.Single);
            List<string> keys = RoadmapEngine.ExtractPlaceholders(item.targetTemplate);
            string keyText = keys.Count == 0 ? "无需占位参数" : "占位参数：" + JoinBraced(keys);
            string steps = item.nextSteps != null && item.nextSteps.Count > 0 ? item.nextSteps.Count + " 步后续" : "无后续步骤";
            string meta = keyText + "  ·  " + used + " 个应用在用  ·  " + steps;
            Draw.Label(g, meta, UiFonts.Small, new RectangleF(textX, rect.Y + 53f, textW, 19f), Palette.Muted, Draw.Single);
            Draw.Label(g, item.why, UiFonts.Small, new RectangleF(textX, rect.Y + 75f, textW, 19f), Palette.Muted, Draw.Single);
        }

        private static string JoinBraced(List<string> keys)
        {
            string text = "";
            for (int i = 0; i < keys.Count; i++)
            {
                if (i > 0) text += "、";
                text += "{" + keys[i] + "}";
            }
            return text;
        }

        private void DrawAction(Graphics g, string key, string label, RectangleF rect, bool danger)
        {
            bool hover = hoverKey == key || focusKey == key;
            if (danger)
            {
                Draw.Card(g, rect, 4f, hover ? Palette.ErrorSoft : Palette.Surface, hover ? Palette.ErrorLine : Palette.BorderStrong);
                Draw.Label(g, label, UiFonts.SmallBold, rect, Palette.Error, Draw.SingleCenter);
            }
            else
            {
                Draw.Card(g, rect, 4f, hover ? Palette.Hover : Palette.Surface, hover ? Palette.Brand : Palette.BorderStrong);
                Draw.Label(g, label, UiFonts.SmallBold, rect, hover ? Palette.BrandDark : Palette.Ink, Draw.SingleCenter);
            }
        }

        private void OpenRecord(RecordKind kind, string id)
        {
            bool adding = id == null;
            using (RecordDialog dialog = new RecordDialog(store, kind, id))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    if (kind == RecordKind.App && !String.IsNullOrEmpty(dialog.SavedRecordId))
                    {
                        AppToReveal = dialog.SavedRecordId;
                        AppDefinition saved = RoadmapEngine.FindApp(store.State, AppToReveal);
                        if (saved != null) collapsedGroups.Remove(saved.ruleId ?? "");
                    }
                    else if (kind == RecordKind.Location && !String.IsNullOrEmpty(dialog.SavedRecordId))
                    {
                        LocationDefinition savedLocation = RoadmapEngine.FindLocation(store.State, dialog.SavedRecordId);
                        if (savedLocation != null) collapsedLocationGroups.Remove(ParentFolder(savedLocation.path));
                    }
                    else if (kind == RecordKind.Rule && !String.IsNullOrEmpty(dialog.SavedRecordId))
                    {
                        RuleDefinition savedRule = RoadmapEngine.FindRule(store.State, dialog.SavedRecordId);
                        if (savedRule != null) collapsedRuleGroups.Remove(RuleTargetRoot(savedRule.targetTemplate));
                    }
                    if (adding)
                    {
                        CurrentScroll = Int32.MaxValue / 2;
                    }
                    hoverKey = "";
                    Invalidate();
                }
            }
        }

        private void DeleteApp(string id)
        {
            AppDefinition app = RoadmapEngine.FindApp(store.State, id);
            if (app == null) return;
            if (!ConfirmDialog.Ask(this, "删除应用", "要从路线图里删除“" + app.name + "”吗？\n\n这只会移除这条规划路线，不会删除电脑里的文件。", "确认删除", "取消", true)) return;
            store.State.apps.Remove(app);
            if (PersistOrWarn()) Invalidate();
        }

        private void DeleteLocation(string id)
        {
            LocationDefinition item = RoadmapEngine.FindLocation(store.State, id);
            if (item == null) return;
            int used = 0;
            for (int i = 0; i < store.State.apps.Count; i++) if (store.State.apps[i].downloadId == id) used++;
            if (used > 0)
            {
                ConfirmDialog.Info(this, "暂时不能删除", "还有 " + used + " 个应用在使用下载位置“" + item.name + "”。\n请先在“应用树”里给这些应用换一个下载位置。");
                return;
            }
            if (store.State.locations.Count <= 1)
            {
                ConfirmDialog.Info(this, "暂时不能删除", "至少要保留一个下载位置。");
                return;
            }
            if (!ConfirmDialog.Ask(this, "删除下载位置", "要删除下载位置“" + item.name + "”吗？\n\n" + item.path, "确认删除", "取消", true)) return;
            store.State.locations.Remove(item);
            if (PersistOrWarn()) Invalidate();
        }

        private void DeleteRule(string id)
        {
            RuleDefinition item = RoadmapEngine.FindRule(store.State, id);
            if (item == null) return;
            int used = 0;
            for (int i = 0; i < store.State.apps.Count; i++) if (store.State.apps[i].ruleId == id) used++;
            if (used > 0)
            {
                ConfirmDialog.Info(this, "暂时不能删除", "还有 " + used + " 个应用在使用路线规则“" + item.name + "”。\n请先在“应用树”里给这些应用换一条规则。");
                return;
            }
            if (store.State.rules.Count <= 1)
            {
                ConfirmDialog.Info(this, "暂时不能删除", "至少要保留一条路线规则。");
                return;
            }
            if (!ConfirmDialog.Ask(this, "删除路线规则", "要删除路线规则“" + item.name + "”吗？\n\n" + item.targetTemplate, "确认删除", "取消", true)) return;
            store.State.rules.Remove(item);
            if (PersistOrWarn()) Invalidate();
        }

        private void ResetRoadmap()
        {
            if (!ConfirmDialog.Ask(this, "恢复初始路线图", "确定恢复为初始路线图吗？\n\n你对应用、下载位置和规则的所有修改都会被覆盖，无法撤销。", "确认恢复", "取消", true)) return;
            if (store.ResetToInitial())
            {
                scrolls[0] = 0; scrolls[1] = 0; scrolls[2] = 0;
                collapsedGroups.Clear();
                collapsedLocationGroups.Clear();
                collapsedRuleGroups.Clear();
                tabIndex = 0;
                AppToReveal = null;
                hoverKey = "";
                Invalidate();
            }
            else
            {
                FailAndReload(store.LastSaveError);
            }
        }

        private bool PersistOrWarn()
        {
            if (store.Commit()) return true;
            FailAndReload(store.LastSaveError);
            return false;
        }

        private void FailAndReload(string error)
        {
            store.Load();
            scrolls[0] = 0; scrolls[1] = 0; scrolls[2] = 0;
            collapsedGroups.Clear();
            collapsedLocationGroups.Clear();
            collapsedRuleGroups.Clear();
            Invalidate();
            ConfirmDialog.Info(this, "没有保存成功", "保存路线图时遇到问题：\n" + (error ?? "未知错误") + "\n\n已重新读取上一次保存成功的路线图。");
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            HitTarget hit = hits.Find(e.Location);
            string next = hit == null ? "" : hit.Key;
            if (next != hoverKey)
            {
                hoverKey = next;
                Cursor = hit == null ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverKey.Length > 0) { hoverKey = ""; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            HitTarget hit = hits.Find(e.Location);
            if (hit == null || hit.Action == null) return;
            focusKey = hit.Key;
            hoverKey = "";
            Invalidate();
            hit.Action();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            PointF logical = new PointF(e.Location.X / Ui.DpiScale, e.Location.Y / Ui.DpiScale);
            if (!listRect.Contains(logical)) return;
            int direction = e.Delta > 0 ? -1 : 1;
            CurrentScroll = Math.Max(0, Math.Min(listMaxScroll, CurrentScroll + direction * 80));
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void CycleEditorFocus(int delta)
        {
            List<string> order = hits.Keys();
            if (order.Count == 0) return;
            int index = order.IndexOf(focusKey);
            int next;
            if (index < 0) next = delta > 0 ? 0 : order.Count - 1;
            else next = ((index + delta) % order.Count + order.Count) % order.Count;
            focusKey = order[next];
            hoverKey = "";
            Invalidate();
        }

        /// <summary>
        /// Gives the painted editor the same keyboard contract as native
        /// WinForms controls: Tab/Shift+Tab walk visible actions, Enter/Space
        /// invoke the focused one, and arrows change tabs while a tab is
        /// focused. Modal record/confirm dialogs keep their native focus.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            bool shift = (keyData & Keys.Shift) == Keys.Shift;
            if (key == Keys.Tab)
            {
                CycleEditorFocus(shift ? -1 : 1);
                return true;
            }
            if ((key == Keys.Enter || key == Keys.Space) && focusKey.Length > 0)
            {
                hits.Invoke(focusKey);
                return true;
            }
            if (focusKey.StartsWith("tab:", StringComparison.Ordinal) && (key == Keys.Left || key == Keys.Right))
            {
                int next = ((tabIndex + (key == Keys.Right ? 1 : -1)) % 3 + 3) % 3;
                SwitchTab(next);
                focusKey = "tab:" + next;
                Invalidate();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
