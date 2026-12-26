using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    /// <summary>
    /// Windows 11-style planning surface. The route of the selected app is drawn
    /// as a real branching tree: a download root, a landing node, then one leaf
    /// for every follow-up action.
    /// </summary>
    public class MainForm : ThemedForm
    {
        private const int EM_SETCUEBANNER = 0x1501;
        private const float TreeCardPad = 14f;
        private const float TreeHeaderH = 52f;
        private const float TreeHeaderGap = 10f;
        private const float TreeBoxPadX = 10f;
        private const float TreeCopyW = 60f;
        private const float TreeCopyH = 24f;
        private const float TreeSectionGap = 8f;
        private const float TreeBlockGap = 12f;
        private const float TreeWhyLabelH = 17f;
        private const int NavRowH = 40;
        private const int NavWideWidth = 300;
        private const int NavCompactWidth = 276;
        private const int PageTop = 112;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private class TreeCardMetrics
        {
            public string Eyebrow = "";
            public string Title = "";
            public string Subtitle = "";
            public string PathText = "";
            public string CopyKey = "";
            public string WhyLabel = "";
            public string WhyText = "";
            public string NoteText = "";
            public string AlertText = "";
            public List<string> PathLines = new List<string>();
            public float BoxH;
            public float NoteH;
            public float AlertH;
            public float WhyBodyH;
            public float Height;
            public bool CanCopy;
            public bool HasNote;
            public bool HasAlert;
            public bool IsMissing;
        }

        private class TreeLeafMetrics
        {
            public string Text = "";
            public float TextH;
            public float Height;
            public bool IsPlaceholder;
        }

        private readonly RoadmapStore store;
        private readonly TextBox searchBox;
        private readonly Timer feedbackTimer;
        private readonly HitMap hits = new HitMap();
        private string hoverKey = "";
        private string selectedAppId = "";
        private int sidebarScroll;
        private int sidebarMaxScroll;
        private int routeScroll;
        private int routeMaxScroll;
        private int routeContentHeight;
        private RectangleF searchRect;
        private RectangleF sidebarRect;
        private RectangleF sidebarListRect;
        private RectangleF routeRect;
        private RectangleF routeInnerClip;
        private string feedbackKey = "";
        private bool feedbackOk = true;
        private bool editorOpening;
        private string focusKey = "search";
        // Layout facts kept after a paint so the preview harness can verify the
        // tree structure and orientation without parsing pixels.
        private RectangleF rootCardRect;
        private RectangleF targetCardRect;
        private readonly List<RectangleF> leafCardRects = new List<RectangleF>();
        private string TreeOrientation { get; set; }

        public MainForm(RoadmapStore store)
        {
            this.store = store;
            Text = "下载路线规划";
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int desiredW = 1280;
            int desiredH = 840;
            int workW = Ui.Logical(work.Width);
            int workH = Ui.Logical(work.Height);
            ClientSize = Ui.Size(Math.Min(desiredW, Math.Max(1000, workW - 64)), Math.Min(desiredH, Math.Max(640, workH - 64)));
            MinimumSize = Ui.Size(Math.Min(1060, Math.Max(920, workW - 24)), Math.Min(700, Math.Max(600, workH - 24)));
            BackColor = Palette.Bg;
            ForeColor = Palette.Ink;
            Font = UiFonts.Body;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            searchBox = new TextBox();
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.BackColor = Palette.InputBg;
            searchBox.ForeColor = Palette.Ink;
            searchBox.Font = UiFonts.Body;
            searchBox.AccessibleName = "搜索应用";
            searchBox.HandleCreated += delegate { SendMessage(searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "搜索应用"); };
            searchBox.TextChanged += delegate
            {
                sidebarScroll = 0;
                routeScroll = 0;
                EnsureSelectionInsideFilter();
                LayoutSearchBox();
                Invalidate();
            };
            searchBox.GotFocus += delegate { focusKey = "search"; Invalidate(); };
            searchBox.LostFocus += delegate { Invalidate(); };
            searchBox.KeyDown += SearchBoxKeyDown;
            searchBox.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                sidebarScroll = Math.Max(0, Math.Min(sidebarMaxScroll, sidebarScroll + (e.Delta > 0 ? -56 : 56)));
                Invalidate();
            };
            Controls.Add(searchBox);

            feedbackTimer = new Timer();
            feedbackTimer.Interval = 1700;
            feedbackTimer.Tick += delegate
            {
                feedbackTimer.Stop();
                feedbackKey = "";
                Invalidate();
            };

            if (store.State.apps.Count > 0) selectedAppId = store.State.apps[0].id;
            Shown += delegate
            {
                focusKey = "search";
                searchBox.Focus();
                if (!String.IsNullOrEmpty(store.LoadWarning))
                {
                    ConfirmDialog.Info(this, "路线图提示", store.LoadWarning + "\n\n已为你载入初始路线图。");
                }
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutSearchBox();
            if (searchBox.IsHandleCreated) SendMessage(searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "搜索应用");
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutSearchBox();
            Invalidate();
        }

        private void LayoutSearchBox()
        {
            if (searchBox == null || searchRect.Width <= 0) return;
            int boxX = Ui.S((int)Math.Round(searchRect.X + 38f));
            int boxY = Ui.S((int)Math.Round(searchRect.Y + 7f));
            // Reserve room for the trailing painted clear button only while
            // there is text, so the caret and long queries never sit on top
            // of that affordance.
            int trailing = (searchBox.Text ?? "").Length > 0 ? 34 : 14;
            int boxW = Ui.S(Math.Max(60, (int)Math.Round(searchRect.Width - 38f - trailing)));
            int boxH = Ui.S(21);
            if (searchBox.Left != boxX || searchBox.Top != boxY || searchBox.Width != boxW || searchBox.Height != boxH)
                searchBox.SetBounds(boxX, boxY, boxW, boxH);
        }

        private int LogicalW { get { return Ui.Logical(ClientSize.Width); } }
        private int LogicalH { get { return Ui.Logical(ClientSize.Height); } }

        protected override void OnThemeChanged()
        {
            BackColor = Palette.Bg;
            ForeColor = Palette.Ink;
            if (searchBox != null)
            {
                searchBox.BackColor = Palette.InputBg;
                searchBox.ForeColor = Palette.Ink;
            }
            LayoutSearchBox();
        }

        private void SearchBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { MoveSelection(1); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { MoveSelection(-1); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter && FilteredApps().Count > 0)
            {
                // Enter commits the highlighted match into the list's keyboard
                // scope, where arrows/Home/End keep browsing and Tab continues.
                SetKeyboardFocus("app-list");
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (searchBox.Text.Length > 0) searchBox.Text = "";
                else SetKeyboardFocus("search");
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void ClearSearch()
        {
            if (searchBox.Text.Length > 0) searchBox.Text = "";
            SetKeyboardFocus("search");
        }

        /// <summary>
        /// Keyboard scope for the custom-painted Win11-style navigation and
        /// route actions. The real search TextBox stays native; Tab moves from
        /// it through these controls in reading order. The list is one stop so
        /// a keyboard user does not have to Tab through all 40 applications.
        /// </summary>
        private List<string> KeyboardOrder()
        {
            List<string> order = new List<string>();
            if (hits.FindByKey("sidebar-add") != null) order.Add("sidebar-add");
            if (hits.FindByKey("empty-add") != null) order.Add("empty-add");
            if (FilteredApps().Count > 0) order.Add("app-list");
            if (hits.FindByKey("open-editor") != null) order.Add("open-editor");
            if (hits.FindByKey("copy:location") != null) order.Add("copy:location");
            if (hits.FindByKey("copy:target") != null) order.Add("copy:target");
            if (searchBox.Text.Length > 0) order.Add("search-clear");
            if (hits.FindByKey("clear-search") != null) order.Add("clear-search");
            return order;
        }

        private void SetKeyboardFocus(string key)
        {
            if (key == "search")
            {
                focusKey = "search";
                ActiveControl = searchBox;
                if (!searchBox.Focused) searchBox.Focus();
                Invalidate();
                return;
            }
            if (String.IsNullOrEmpty(key)) return;
            focusKey = key;
            ActiveControl = null;
            Focus();
            Invalidate();
        }

        private void CycleKeyboardFocus(int delta)
        {
            List<string> order = KeyboardOrder();
            if (order.Count == 0) return;
            int current = order.IndexOf(focusKey);
            int next;
            if (current < 0) next = delta > 0 ? 0 : order.Count - 1;
            else next = ((current + delta) % order.Count + order.Count) % order.Count;
            SetKeyboardFocus(order[next]);
        }

        private void MoveSelectionEdge(bool last)
        {
            List<AppDefinition> list = FilteredApps();
            if (list.Count == 0) return;
            string next = last ? list[list.Count - 1].id : list[0].id;
            if (next == selectedAppId) return;
            // Reuse the same reset/repaint path as a single-step move.
            int current = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].id == selectedAppId) { current = i; break; }
            SelectApp(next);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id == selectedAppId)
                {
                    EnsureSelectedRowVisible(i, list.Count);
                    break;
                }
            }
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            bool shift = (keyData & Keys.Shift) == Keys.Shift;
            if (key == Keys.Tab)
            {
                CycleKeyboardFocus(shift ? -1 : 1);
                return true;
            }
            // While the native search box owns the caret, let it receive text,
            // arrows and editing shortcuts normally. Its KeyDown handler turns
            // Down/Up into highlight changes and Enter into list scope.
            if (focusKey == "search" || searchBox.Focused) return base.ProcessCmdKey(ref msg, keyData);

            if (focusKey == "app-list")
            {
                if (key == Keys.Down) { MoveSelection(1); return true; }
                if (key == Keys.Up) { MoveSelection(-1); return true; }
                if (key == Keys.Home) { MoveSelectionEdge(false); return true; }
                if (key == Keys.End) { MoveSelectionEdge(true); return true; }
                if (key == Keys.PageDown) { MoveSelection(5); return true; }
                if (key == Keys.PageUp) { MoveSelection(-5); return true; }
            }
            if (key == Keys.Escape)
            {
                SetKeyboardFocus("search");
                return true;
            }
            if (key == Keys.Enter || key == Keys.Space)
            {
                if (focusKey != "app-list") hits.Invoke(focusKey);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private List<AppDefinition> FilteredApps()
        {
            string needle = (searchBox.Text ?? "").Trim().ToLowerInvariant();
            List<AppDefinition> result = new List<AppDefinition>();
            if (store.State.apps == null) return result;
            for (int i = 0; i < store.State.apps.Count; i++)
            {
                AppDefinition app = store.State.apps[i];
                if (needle.Length == 0)
                {
                    result.Add(app);
                    continue;
                }
                RuleDefinition rule = RoadmapEngine.FindRule(store.State, app.ruleId);
                LocationDefinition location = RoadmapEngine.FindLocation(store.State, app.downloadId);
                CompiledRoute route = RoadmapEngine.CompileRoute(store.State, app, DateTime.Now);
                System.Text.StringBuilder haystack = new System.Text.StringBuilder();
                haystack.Append(app.name).Append(' ');
                if (rule != null) haystack.Append(rule.name).Append(' ');
                if (location != null) haystack.Append(location.name).Append(' ').Append(location.path).Append(' ');
                haystack.Append(route.Target).Append(' ');
                if (app.parameters != null)
                {
                    foreach (KeyValuePair<string, string> pair in app.parameters) haystack.Append(pair.Value).Append(' ');
                }
                if (haystack.ToString().ToLowerInvariant().Contains(needle)) result.Add(app);
            }
            return result;
        }

        private void EnsureSelectionInsideFilter()
        {
            List<AppDefinition> list = FilteredApps();
            if (list.Count == 0) return;
            bool found = false;
            for (int i = 0; i < list.Count; i++) if (list[i].id == selectedAppId) { found = true; break; }
            if (!found)
            {
                selectedAppId = list[0].id;
                routeScroll = 0;
            }
        }

        private void MoveSelection(int delta)
        {
            List<AppDefinition> list = FilteredApps();
            if (list.Count == 0) return;
            int index = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].id == selectedAppId) { index = i; break; }
            index = Math.Max(0, Math.Min(list.Count - 1, index + delta));
            if (selectedAppId != list[index].id)
            {
                selectedAppId = list[index].id;
                routeScroll = 0;
                feedbackKey = "";
                feedbackTimer.Stop();
                EnsureSelectedRowVisible(index, list.Count);
                Invalidate();
            }
        }

        private void EnsureSelectedRowVisible(int index, int count)
        {
            if (sidebarListRect.Height <= 0) return;
            int rowH = NavRowH;
            int top = index * rowH;
            int bottom = top + rowH;
            if (top < sidebarScroll) sidebarScroll = top;
            else if (bottom > sidebarScroll + (int)sidebarListRect.Height) sidebarScroll = bottom - (int)sidebarListRect.Height;
            sidebarScroll = Math.Max(0, Math.Min(sidebarMaxScroll, sidebarScroll));
        }

        private void SelectApp(string id)
        {
            if (selectedAppId == id) return;
            selectedAppId = id;
            routeScroll = 0;
            hoverKey = "";
            feedbackKey = "";
            feedbackTimer.Stop();
            Invalidate();
        }

        private void CopyText(string key, string text)
        {
            bool ok = true;
            try
            {
                if (String.IsNullOrEmpty(text)) ok = false;
                else Clipboard.SetText(text);
            }
            catch
            {
                ok = false;
            }
            feedbackKey = key;
            feedbackOk = ok;
            feedbackTimer.Stop();
            feedbackTimer.Start();
            Invalidate();
        }

        private void OpenEditor(bool newApp)
        {
            if (editorOpening) return;
            editorOpening = true;
            feedbackTimer.Stop();
            hoverKey = "";
            string revealId = null;
            try
            {
                using (EditorForm editor = new EditorForm(store, newApp))
                {
                    editor.ShowDialog(this);
                    revealId = editor.AppToReveal;
                }
            }
            finally
            {
                editorOpening = false;
            }
            if (!String.IsNullOrEmpty(revealId) && RoadmapEngine.FindApp(store.State, revealId) != null)
            {
                if (searchBox.Text.Length > 0) searchBox.Text = "";
                selectedAppId = revealId;
                List<AppDefinition> all = FilteredApps();
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].id == revealId)
                    {
                        EnsureSelectedRowVisible(i, all.Count);
                        break;
                    }
                }
            }
            else if (store.State.apps.Count > 0 && RoadmapEngine.FindApp(store.State, selectedAppId) == null)
            {
                selectedAppId = store.State.apps[0].id;
            }
            EnsureSelectionInsideFilter();
            routeScroll = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            hits.Clear();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Palette.Bg);
            g.ScaleTransform(Ui.DpiScale, Ui.DpiScale);
            Draw.AcrylicBackdrop(g, new RectangleF(0f, 0f, ClientSize.Width / Ui.DpiScale, ClientSize.Height / Ui.DpiScale));

            // Windows 11 Settings-inspired information architecture: a
            // full-height navigation pane and a quiet right-hand page canvas.
            int sidebarW = LogicalW >= 1120 ? NavWideWidth : NavCompactWidth;
            int pad = 32;
            sidebarRect = new RectangleF(0f, 0f, sidebarW, LogicalH);
            routeRect = new RectangleF(sidebarW + pad, PageTop,
                Math.Max(240f, LogicalW - sidebarW - pad - pad), Math.Max(120f, LogicalH - PageTop - 16f));
            DrawHeader(g);
            DrawSidebar(g);
            DrawRoute(g);
            if (focusKey.Length > 0 && focusKey != "search")
            {
                if (focusKey == "app-list" && !String.IsNullOrEmpty(selectedAppId))
                    hits.DrawFocus(g, "app:" + selectedAppId);
                else
                    hits.DrawFocus(g, focusKey);
            }
        }

        private void DrawHeader(Graphics g)
        {
            // Right-page heading: one generous Fluent page title, a quiet
            // description beneath it and a single primary action at the end.
            float left = routeRect.X;
            float titleW = Math.Max(120f, routeRect.Width - 156f);
            Draw.Label(g, "路线规划", UiFonts.Display, new RectangleF(left, 20f, titleW, 42f), Palette.Ink, Draw.Single);
            Draw.Label(g, "选择左侧应用，查看下载入口、最终落点和后续步骤。", UiFonts.Body,
                new RectangleF(left + 1f, 64f, titleW, 22f), Palette.Muted, Draw.Single);

            RectangleF edit = new RectangleF(routeRect.Right - 132f, 28f, 132f, 36f);
            string key = "open-editor";
            bool hover = hoverKey == key;
            Color accent = hover ? Palette.BrandHover : Palette.Brand;
            Draw.FillRound(g, edit, 4f, accent);
            Draw.IconPencil(g, new RectangleF(edit.X + 16f, edit.Y + 10f, 16f, 16f), Palette.OnBrand);
            Draw.Label(g, "编辑路线图", UiFonts.BodyBold, new RectangleF(edit.X + 39f, edit.Y, edit.Width - 46f, edit.Height), Palette.OnBrand, Draw.Single);
            hits.Add(key, edit, delegate { OpenEditor(false); });
        }

        private void DrawSidebar(Graphics g)
        {
            // Full-height Settings-style navigation pane. It sits directly on
            // the same neutral canvas as the page; there is no floating glass
            // widget, and the accent pill alone marks the current destination.
            float x = sidebarRect.X;
            float y = sidebarRect.Y;
            float w = sidebarRect.Width;
            using (Pen divider = new Pen(Palette.Border, 1f))
                g.DrawLine(divider, sidebarRect.Right - 0.5f, 0f, sidebarRect.Right - 0.5f, LogicalH);

            // Original route mark acts as the app identity; no Windows logo or
            // settings glyph is copied.
            RectangleF mark = new RectangleF(x + 20f, y + 15f, 32f, 32f);
            Draw.DrawBrandMark(g, mark);
            Draw.Label(g, "下载路线规划", UiFonts.Title, new RectangleF(x + 60f, y + 10f, w - 76f, 30f), Palette.Ink, Draw.Single);
            Draw.Label(g, "本地离线路线规划", UiFonts.Tiny, new RectangleF(x + 61f, y + 38f, w - 78f, 18f), Palette.Muted, Draw.Single);

            // Search box: native TextBox inside a quiet Fluent frame, with an
            // accent underline on focus and a painted clear affordance.
            searchRect = new RectangleF(x + 20f, y + 68f, w - 40f, 34f);
            bool focused = searchBox.Focused;
            Draw.FillRound(g, searchRect, 4f, Palette.InputBg);
            Draw.StrokeRound(g, searchRect, 4f, focused ? Palette.Brand : Palette.BorderStrong, focused ? 1.5f : 1f);
            if (focused)
                Draw.FillRound(g, new RectangleF(searchRect.X + 7f, searchRect.Bottom - 4.1f, searchRect.Width - 14f, 2.5f), 1.25f, Palette.Brand);
            Draw.IconSearch(g, new RectangleF(searchRect.X + 12f, searchRect.Y + 9f, 16f, 16f), focused ? Palette.BrandDark : Palette.Muted);
            searchBox.BackColor = Palette.InputBg;
            searchBox.ForeColor = Palette.Ink;
            LayoutSearchBox();
            if (searchBox.Text.Length > 0)
            {
                RectangleF clear = new RectangleF(searchRect.Right - 34f, searchRect.Y + 3f, 30f, searchRect.Height - 6f);
                bool clearActive = hoverKey == "search-clear" || focusKey == "search-clear";
                if (clearActive) Draw.FillRound(g, clear, 4f, Palette.NavHover);
                Draw.IconClose(g, new RectangleF(clear.X + 9f, clear.Y + (clear.Height - 12f) / 2f, 12f, 12f), Palette.InkSoft);
                hits.Add("search-clear", clear, ClearSearch);
            }

            // Small group heading plus one secondary "Add" button.
            float headingY = y + 110f;
            Draw.Label(g, "应用", UiFonts.H3, new RectangleF(x + 24f, headingY, 80f, 32f), Palette.Ink, Draw.Single);
            int totalApps = store.State.apps.Count;
            string totalText = totalApps.ToString();
            Draw.Label(g, totalText, UiFonts.Small, new RectangleF(x + 24f + Draw.TextWidth("应用", UiFonts.H3) + 8f, headingY, 48f, 32f), Palette.Muted, Draw.Single);

            RectangleF add = new RectangleF(w - 20f - 68f, headingY + 2f, 68f, 28f);
            string addKey = "sidebar-add";
            bool addHover = hoverKey == addKey || focusKey == addKey;
            Draw.FillRound(g, add, 4f, addHover ? Palette.Hover : Palette.Surface);
            Draw.StrokeRound(g, add, 4f, addHover ? Palette.Brand : Palette.CardBorder, 1f);
            Draw.IconPlus(g, new RectangleF(add.X + 10f, add.Y + 8f, 12f, 12f), Palette.BrandDark, 1.6f);
            Draw.Label(g, "添加", UiFonts.SmallBold, new RectangleF(add.X + 27f, add.Y, 36f, add.Height), Palette.BrandDark, Draw.Single);
            hits.Add("sidebar-add", add, delegate { OpenEditor(true); });

            float listTop = y + 150f;
            float footerTop = sidebarRect.Bottom - 36f;
            sidebarListRect = new RectangleF(x + 10f, listTop, w - 20f, Math.Max(10f, footerTop - listTop - 2f));
            List<AppDefinition> apps = FilteredApps();
            int rowH = NavRowH;
            int contentH = apps.Count * rowH;
            sidebarMaxScroll = Math.Max(0, contentH - (int)sidebarListRect.Height);
            if (sidebarScroll > sidebarMaxScroll) sidebarScroll = sidebarMaxScroll;
            if (sidebarScroll < 0) sidebarScroll = 0;

            GraphicsState state = g.Save();
            g.SetClip(sidebarListRect);
            RectangleF? previousLabelClip = Draw.PushLabelClip(sidebarListRect);
            if (apps.Count == 0)
            {
                string emptyText = store.State.apps.Count == 0 ? "路线图里还没有应用" : "没有找到匹配的应用";
                Draw.Label(g, emptyText, UiFonts.Small, new RectangleF(sidebarListRect.X + 14f, listTop + 16f, sidebarListRect.Width - 28f, 24f), Palette.Muted, Draw.Single);
            }
            int first = Math.Max(0, sidebarScroll / rowH);
            int last = Math.Min(apps.Count - 1, (sidebarScroll + (int)sidebarListRect.Height) / rowH + 1);
            for (int i = first; i <= last; i++)
            {
                AppDefinition app = apps[i];
                float ry = listTop + i * rowH - sidebarScroll;
                RectangleF row = new RectangleF(sidebarListRect.X + 4f, ry + 1f, sidebarListRect.Width - 8f, rowH - 2f);
                string key = "app:" + app.id;
                bool selected = app.id == selectedAppId;
                bool hover = hoverKey == key;
                if (selected)
                {
                    Draw.FillRound(g, row, 4f, Palette.NavSelected);
                    Draw.StrokeRound(g, row, 4f, Palette.CardBorder, 1f);
                    Draw.FillRound(g, new RectangleF(row.X, row.Y + (row.Height - 16f) / 2f, 3f, 16f), 1.5f, Palette.Brand);
                }
                else if (hover)
                {
                    Draw.FillRound(g, row, 4f, Palette.NavHover);
                }

                RectangleF avatar = new RectangleF(row.X + 12f, row.Y + (row.Height - 24f) / 2f, 24f, 24f);
                Draw.AppGlyph(g, avatar, app.name, UiFonts.SmallBold);
                Draw.Label(g, app.name, UiFonts.BodyBold, new RectangleF(row.X + 46f, row.Y + 4f, Math.Max(40f, row.Width - 58f), row.Height - 8f), Palette.Ink, Draw.Single);
                hits.Add(key, row, delegate { SelectApp(app.id); });
            }
            g.Restore(state);
            Draw.PopLabelClip(previousLabelClip);

            if (sidebarMaxScroll > 0)
            {
                RectangleF track = new RectangleF(sidebarRect.Right - 7f, listTop + 4f, 3.5f, sidebarListRect.Height - 8f);
                DrawThinScrollbar(g, track, sidebarScroll, sidebarMaxScroll, contentH);
            }

            Draw.Label(g, apps.Count == store.State.apps.Count ? "共 " + apps.Count + " 个应用" : "找到 " + apps.Count + " 个应用",
                UiFonts.Small, new RectangleF(x + 24f, footerTop + 6f, w - 48f, 22f), Palette.Muted, Draw.Single);
        }

        private static void DrawThinScrollbar(Graphics g, RectangleF track, int scroll, int maxScroll, float contentHeight)
        {
            if (maxScroll <= 0 || track.Height <= 0) return;
            Draw.FillRound(g, track, track.Width / 2f, Palette.ScrollTrack);
            float visible = track.Height / Math.Max(track.Height + 1f, contentHeight);
            float thumbH = Math.Max(32f, track.Height * Math.Min(1f, visible));
            float thumbY = track.Y + (track.Height - thumbH) * Math.Max(0f, Math.Min(1f, scroll / (float)maxScroll));
            Draw.FillRound(g, new RectangleF(track.X, thumbY, track.Width, thumbH), track.Width / 2f, Palette.ScrollThumb);
        }

        private void DrawRoute(Graphics g)
        {
            rootCardRect = RectangleF.Empty;
            targetCardRect = RectangleF.Empty;
            leafCardRects.Clear();
            TreeOrientation = "";
            // The route lives directly on the acrylic desktop: an identity
            // widget on top and floating glass route widgets below. No giant
            // opaque page card wraps everything.
            routeInnerClip = routeRect;
            List<AppDefinition> filtered = FilteredApps();
            if (store.State.apps.Count == 0)
            {
                DrawEmptyRoute(g, true, false);
                return;
            }
            if (filtered.Count == 0)
            {
                DrawEmptyRoute(g, false, true);
                return;
            }
            AppDefinition app = null;
            for (int i = 0; i < filtered.Count; i++) if (filtered[i].id == selectedAppId) { app = filtered[i]; break; }
            if (app == null)
            {
                app = filtered[0];
                selectedAppId = app.id;
            }

            DateTime now = DateTime.Now;
            CompiledRoute route = RoadmapEngine.CompileRoute(store.State, app, now);
            float innerX = routeRect.X;
            float innerW = routeRect.Width;
            float scrollY = routeRect.Y - routeScroll;

            GraphicsState saved = g.Save();
            using (GraphicsPath clip = Draw.RoundRect(routeInnerClip, 2f))
            {
                g.SetClip(clip, CombineMode.Intersect);
                RectangleF? previousLabelClip = Draw.PushLabelClip(routeInnerClip);

                // ---- Grouped overview card ------------------------------
                RectangleF identity = new RectangleF(innerX, scrollY, innerW, 80f);
                Draw.SurfaceCard(g, identity, 8f);
                RectangleF avatar = new RectangleF(identity.X + 18f, identity.Y + 20f, 40f, 40f);
                Draw.AppGlyph(g, avatar, app.name, UiFonts.BodyBold);
                Draw.Label(g, app.name, UiFonts.H2, new RectangleF(identity.X + 72f, identity.Y + 10f, Math.Max(120f, innerW - 72f - 160f), 28f), Palette.Ink, Draw.Single);
                float chipX = identity.X + 70f;
                float chipY = identity.Y + 43f;
                if (route.Rule != null)
                    Draw.DrawChip(g, route.Rule.name, ref chipX, chipY, Palette.BrandSoft, Palette.BrandLine, Palette.BrandDark);
                else
                    Draw.DrawChip(g, "未设置路线规则", ref chipX, chipY, Palette.ErrorSoft, Palette.ErrorLine, Palette.Error);
                string category = "";
                if (app.parameters != null && app.parameters.ContainsKey("category")) category = app.parameters["category"];
                if (route.Rule != null && route.Rule.id == "installed-app" && !String.IsNullOrWhiteSpace(category))
                    Draw.DrawChip(g, "类别 " + category, ref chipX, chipY, Palette.SurfaceAlt, Palette.Border, Palette.InkSoft);
                if (route.MissingParams.Count > 0)
                    Draw.DrawChip(g, "缺参 · 待补全", ref chipX, chipY, Palette.WarnSoft, Palette.WarnLine, Palette.Warn);

                // Quiet "live" status on the right, aligned with the app name.
                float autoRight = identity.Right - 20f;
                int autoTextW = Draw.TextWidth("自动生成", UiFonts.Tiny);
                float autoTextX = autoRight - autoTextW;
                using (SolidBrush dotBrush = new SolidBrush(Palette.Brand)) g.FillEllipse(dotBrush, autoTextX - 13f, identity.Y + 23f, 6f, 6f);
                Draw.Label(g, "自动生成", UiFonts.Tiny, new RectangleF(autoTextX, identity.Y + 15f, autoTextW + 2f, 22f), Palette.Muted, Draw.Single);

                // Section heading for the route tree, with a reading hint.
                float secY = identity.Bottom + 14f;
                bool willBeHorizontal = innerW >= 760f;
                Draw.IconBranch(g, new RectangleF(innerX + 1f, secY + 3f, 16f, 16f), Palette.BrandDark, 1.25f);
                Draw.Label(g, "路线树", UiFonts.H3, new RectangleF(innerX + 26f, secY, 64f, 22f), Palette.Ink, Draw.Single);
                string hint = willBeHorizontal ? "沿着连线从左往右看：先下载，再存放，最后看后续" : "沿着连线自上而下看：先下载，再存放，最后看后续";
                Draw.Label(g, hint, UiFonts.Small, new RectangleF(innerX + 96f, secY + 1f, Math.Max(100f, innerW - 96f), 22f), Palette.Muted, Draw.Single);

                float canvasTop = secY + 36f;
                float canvasBottom = DrawRouteTree(g, route, innerX, innerW, canvasTop);

                // Footer rule source.
                float footerY = canvasBottom + 12f;
                using (Pen divider = new Pen(Palette.Border, 1f)) g.DrawLine(divider, innerX, footerY, innerX + innerW, footerY);
                footerY += 10f;
                Draw.IconInfo(g, new RectangleF(innerX, footerY + 2f, 15f, 15f), Palette.Muted, 1.4f);
                string footer = (route.Rule == null ? "未设置路线规则" : "依据规则：" + route.Rule.name) + "  ·  修改路线图后，这条路线会自动重算";
                Draw.Label(g, footer, UiFonts.Small, new RectangleF(innerX + 23f, footerY, innerW - 23f, 22f), Palette.Muted, Draw.Single);
                float contentBottom = footerY + 22f + 20f;
                // contentBottom is expressed in scrolled coordinates; add the
                // scroll offset back so the scroll range stays stable while
                // the user scrolls (otherwise the maximum would shrink on
                // every scrolled repaint and the view would spring back).
                routeContentHeight = (int)Math.Ceiling(contentBottom + routeScroll - routeRect.Y);
                routeMaxScroll = Math.Max(0, routeContentHeight - (int)routeRect.Height);
                Draw.PopLabelClip(previousLabelClip);
                g.Restore(saved);
            }

            if (routeMaxScroll > 0)
            {
                if (routeScroll > routeMaxScroll)
                {
                    routeScroll = routeMaxScroll;
                    Invalidate();
                }
                RectangleF track = new RectangleF(routeRect.Right + 15f, routeRect.Y + 16f, 3.5f, routeRect.Height - 32f);
                DrawThinScrollbar(g, track, routeScroll, routeMaxScroll, Math.Max(routeContentHeight, routeRect.Height + 1));
            }
        }

        private static string BuildMissingText(CompiledRoute route)
        {
            if (route.MissingParams.Count == 0) return "";
            string keys = "";
            for (int i = 0; i < route.MissingParams.Count; i++)
            {
                if (i > 0) keys += "、";
                keys += "{" + route.MissingParams[i] + "}";
            }
            return "目标模板里还有没填的占位参数：" + keys + "。请点右上角「编辑路线图」补全。";
        }

        private static string TargetActionTitle(RuleDefinition rule)
        {
            if (rule == null) return "未设置路线规则";
            string id = rule.id ?? "";
            if (id == "portable" || id == "portable-flat") return "解压到这里";
            if (id == "steam-game" || id == "other-game" || id == "installed-app") return "安装到这里";
            if (id == "game-tool") return "实际安装在这里";
            if (id == "system") return "保留在默认位置";
            if (id == "chat-data") return "存到数据目录";
            if (id == "download-content" || id == "fallback") return "先存到这里";
            if (id == "temp-cache") return "作为临时缓存";
            if (id == "dsh-config") return "固定在配置目录";
            if (id == "app-data") return "数据存到这里";
            return "放到这里";
        }

        private static List<string> WrapPathLines(string path, Font font, float maxWidth)
        {
            List<string> lines = new List<string>();
            string remaining = path ?? "";
            if (remaining.Length == 0)
            {
                lines.Add("");
                return lines;
            }
            int limit = Math.Max(24, (int)Math.Floor(maxWidth));
            while (remaining.Length > 0)
            {
                int fit = 0;
                for (int len = 1; len <= remaining.Length; len++)
                {
                    if (Draw.TextWidth(remaining.Substring(0, len), font) > limit) break;
                    fit = len;
                }
                if (fit <= 0) fit = 1;
                if (fit < remaining.Length)
                {
                    int slash = remaining.LastIndexOf('\\', fit - 1, fit);
                    if (slash >= 4) fit = slash;
                }
                lines.Add(remaining.Substring(0, fit));
                remaining = remaining.Substring(fit);
            }
            return lines;
        }

        private static void CompleteCardMetrics(Graphics g, TreeCardMetrics m, float cardW)
        {
            float innerW = Math.Max(80f, cardW - TreeCardPad * 2f);
            float pathW = Math.Max(40f, innerW - TreeBoxPadX * 2f);
            m.PathLines = WrapPathLines(m.PathText, UiFonts.MonoBold, pathW);
            int lineH = Draw.LineHeight(UiFonts.MonoBold);
            m.BoxH = 7f + TreeCopyH + 2f + m.PathLines.Count * lineH + 8f;
            m.AlertH = 0f;
            if (m.HasAlert)
            {
                float textW = Math.Max(40f, innerW - 42f);
                m.AlertH = Math.Max(16f, Draw.WrappedHeight(g, m.AlertText, UiFonts.Small, (int)textW)) + 14f;
            }
            m.NoteH = 0f;
            if (m.HasNote)
            {
                float textW = Math.Max(40f, innerW - 18f);
                m.NoteH = Math.Max(Draw.LineHeight(UiFonts.Small), Draw.WrappedHeight(g, m.NoteText, UiFonts.Small, (int)textW));
            }
            m.WhyBodyH = Math.Max(Draw.LineHeight(UiFonts.TreeNode), Draw.WrappedHeight(g, m.WhyText, UiFonts.TreeNode, (int)innerW));
            float h = TreeCardPad + TreeHeaderH + TreeHeaderGap + m.BoxH;
            if (m.HasAlert) h += TreeSectionGap + m.AlertH;
            if (m.HasNote) h += TreeSectionGap + m.NoteH;
            h += TreeBlockGap + TreeWhyLabelH + m.WhyBodyH + TreeCardPad;
            m.Height = h;
        }

        private static TreeCardMetrics MeasureRootCard(Graphics g, CompiledRoute route, float cardW)
        {
            TreeCardMetrics m = new TreeCardMetrics();
            m.Eyebrow = "起点  ·  下载暂存";
            m.Title = "先保存到这里";
            m.Subtitle = route.Location != null && !String.IsNullOrWhiteSpace(route.Location.name) ? route.Location.name.Trim() : "未选择下载位置";
            m.CopyKey = "copy:location";
            m.CanCopy = route.CanCopyLocation && route.Location != null;
            m.PathText = m.CanCopy ? route.LocationPath : (String.IsNullOrWhiteSpace(route.LocationPath) ? "未选择下载位置" : "未填写下载路径");
            m.WhyLabel = "为什么先放这里";
            m.WhyText = route.Location != null && !String.IsNullOrWhiteSpace(route.Location.why)
                ? route.Location.why.Trim() : "默认下载入口，先放在这里，之后再按类型整理。";
            m.HasNote = route.LocationDateResolved && m.CanCopy;
            m.NoteText = m.HasNote ? "已按当前年月解析：YYYY-MM → " + route.ResolvedMonth : "";
            m.HasAlert = false;
            CompleteCardMetrics(g, m, cardW);
            return m;
        }

        private static TreeCardMetrics MeasureTargetCard(Graphics g, CompiledRoute route, float cardW)
        {
            TreeCardMetrics m = new TreeCardMetrics();
            m.Eyebrow = "落点  ·  最终存放";
            m.Title = TargetActionTitle(route.Rule);
            m.Subtitle = route.Rule != null && !String.IsNullOrWhiteSpace(route.Rule.name) ? route.Rule.name.Trim() : "未设置路线规则";
            m.CopyKey = "copy:target";
            m.CanCopy = route.CanCopyTarget && route.Rule != null;
            m.PathText = route.Rule == null ? "未设置路线规则" : (String.IsNullOrWhiteSpace(route.Target) ? "未填写目标路径" : route.Target);
            m.HasAlert = route.MissingParams.Count > 0;
            m.AlertText = BuildMissingText(route);
            m.IsMissing = m.HasAlert;
            m.HasNote = route.TargetDateResolved && route.Rule != null;
            m.NoteText = m.HasNote ? "已按当前年月解析：YYYY-MM → " + route.ResolvedMonth : "";
            m.WhyLabel = "为什么放这里";
            m.WhyText = route.Rule == null ? "当前应用引用了不存在的路线规则，请到编辑路线图重新选择。"
                : (!String.IsNullOrWhiteSpace(route.Why) ? route.Why.Trim() : "按照当前选择的路线规则存放。");
            CompleteCardMetrics(g, m, cardW);
            return m;
        }

        private static List<TreeLeafMetrics> MeasureLeaves(Graphics g, CompiledRoute route, float leafW)
        {
            List<TreeLeafMetrics> leaves = new List<TreeLeafMetrics>();
            float textW = Math.Max(60f, leafW - 12f - 24f - 10f - 12f);
            if (route.NextSteps == null || route.NextSteps.Count == 0)
            {
                TreeLeafMetrics placeholder = new TreeLeafMetrics();
                placeholder.Text = "暂时没有额外的后续步骤。";
                placeholder.IsPlaceholder = true;
                placeholder.TextH = Math.Max(Draw.LineHeight(UiFonts.TreeNode), Draw.WrappedHeight(g, placeholder.Text, UiFonts.TreeNode, (int)textW));
                placeholder.Height = Math.Max(42f, placeholder.TextH + 18f);
                leaves.Add(placeholder);
                return leaves;
            }
            for (int i = 0; i < route.NextSteps.Count; i++)
            {
                TreeLeafMetrics leaf = new TreeLeafMetrics();
                leaf.Text = route.NextSteps[i];
                leaf.TextH = Math.Max(Draw.LineHeight(UiFonts.TreeNode), Draw.WrappedHeight(g, leaf.Text, UiFonts.TreeNode, (int)textW));
                leaf.Height = Math.Max(42f, leaf.TextH + 18f);
                leaves.Add(leaf);
            }
            return leaves;
        }

        private float DrawRouteTree(Graphics g, CompiledRoute route, float innerX, float innerW, float canvasTop)
        {
            if (innerW >= 760f)
            {
                TreeOrientation = "horizontal";
                return DrawHorizontalTree(g, route, innerX, innerW, canvasTop);
            }
            TreeOrientation = "vertical";
            return DrawVerticalTree(g, route, innerX, innerW, canvasTop);
        }

        private float DrawHorizontalTree(Graphics g, CompiledRoute route, float innerX, float innerW, float canvasTop)
        {
            float rootW, targetW, gap1, gap2;
            if (innerW >= 860f)
            {
                rootW = 232f; targetW = 248f; gap1 = 34f; gap2 = 38f;
            }
            else if (innerW >= 790f)
            {
                rootW = 224f; targetW = 240f; gap1 = 30f; gap2 = 34f;
            }
            else
            {
                rootW = 216f; targetW = 232f; gap1 = 28f; gap2 = 30f;
            }
            float leavesW = Math.Max(190f, innerW - rootW - targetW - gap1 - gap2);

            TreeCardMetrics rootM = MeasureRootCard(g, route, rootW);
            TreeCardMetrics targetM = MeasureTargetCard(g, route, targetW);
            List<TreeLeafMetrics> leaves = MeasureLeaves(g, route, leavesW);
            float leafStartGap = 44f;
            float leafGap = 16f;
            float leavesTotal = leafStartGap;
            for (int i = 0; i < leaves.Count; i++)
            {
                leavesTotal += leaves[i].Height;
                if (i + 1 < leaves.Count) leavesTotal += leafGap;
            }
            float contentH = Math.Max(rootM.Height, Math.Max(targetM.Height, leavesTotal));

            float top = canvasTop;
            float rootX = innerX;
            float targetX = rootX + rootW + gap1;
            float leafX = targetX + targetW + gap2;
            RectangleF rr = new RectangleF(rootX, top, rootW, rootM.Height);
            RectangleF tr = new RectangleF(targetX, top, targetW, targetM.Height);
            List<RectangleF> leafRects = new List<RectangleF>();
            float ly = top + leafStartGap;
            for (int i = 0; i < leaves.Count; i++)
            {
                leafRects.Add(new RectangleF(leafX, ly, leavesW, leaves[i].Height));
                ly += leaves[i].Height + leafGap;
            }
            rootCardRect = rr;
            targetCardRect = tr;

            // Edges first, so they slide neatly underneath the rounded cards.
            using (Pen strong = new Pen(Palette.TreeLineStrong, 2f))
            {
                strong.StartCap = LineCap.Round;
                strong.EndCap = LineCap.Round;
                DrawBranchCurve(g, strong, rr.Right, rr.Y + rr.Height / 2f, tr.X, tr.Y + tr.Height / 2f);
            }
            using (Pen branch = new Pen(Palette.TreeLine, 1.7f))
            {
                branch.StartCap = LineCap.Round;
                branch.EndCap = LineCap.Round;
                float sx = tr.Right, sy = tr.Y + tr.Height / 2f;
                for (int i = 0; i < leafRects.Count; i++)
                    DrawBranchCurve(g, branch, sx, sy, leafRects[i].X, leafRects[i].Y + leafRects[i].Height / 2f);
            }

            DrawTreeCard(g, rr, rootM, false, route);
            DrawTreeCard(g, tr, targetM, true, route);

            // A small junction dot where the next-step branches fan out.
            float jx = tr.Right, jy = tr.Y + tr.Height / 2f;
            using (SolidBrush white = new SolidBrush(Palette.Surface)) g.FillEllipse(white, jx - 4.6f, jy - 4.6f, 9.2f, 9.2f);
            using (Pen port = new Pen(Palette.BrandDark, 1.8f)) g.DrawEllipse(port, jx - 4.6f, jy - 4.6f, 9.2f, 9.2f);

            DrawLeafHeader(g, new RectangleF(leafX, top, leavesW, 26f), leaves.Count, route.NextSteps.Count == 0);
            for (int i = 0; i < leaves.Count; i++)
            {
                DrawLeaf(g, leafRects[i], leaves[i], i);
                leafCardRects.Add(leafRects[i]);
            }
            return top + contentH;
        }

        private float DrawVerticalTree(Graphics g, CompiledRoute route, float innerX, float innerW, float canvasTop)
        {
            float pad = 0f;
            float indent = 22f;
            float vGap = 18f;
            float rootW = innerW - pad * 2f;
            TreeCardMetrics rootM = MeasureRootCard(g, route, rootW);
            float targetX = innerX + pad + indent;
            float targetW = rootW - indent;
            TreeCardMetrics targetM = MeasureTargetCard(g, route, targetW);
            float leafX = targetX + indent;
            float leafW = rootW - indent * 2f;
            List<TreeLeafMetrics> leaves = MeasureLeaves(g, route, leafW);
            float leafGap = 12f;
            float top = canvasTop;
            RectangleF rr = new RectangleF(innerX + pad, top, rootW, rootM.Height);
            RectangleF tr = new RectangleF(targetX, rr.Bottom + vGap, targetW, targetM.Height);
            float leafHeaderTop = tr.Bottom + vGap;
            float leafY = leafHeaderTop + 34f;
            List<RectangleF> leafRects = new List<RectangleF>();
            for (int i = 0; i < leaves.Count; i++)
            {
                leafRects.Add(new RectangleF(leafX, leafY, leafW, leaves[i].Height));
                leafY += leaves[i].Height + leafGap;
            }
            float bottom = leafRects[leafRects.Count - 1].Bottom;
            rootCardRect = rr;
            targetCardRect = tr;

            using (Pen strong = new Pen(Palette.TreeLineStrong, 2f))
            {
                strong.StartCap = LineCap.Round;
                strong.EndCap = LineCap.Round;
                float x1 = rr.X + rr.Width / 2f, y1 = rr.Bottom;
                float x2 = tr.X + tr.Width / 2f, y2 = tr.Y;
                using (GraphicsPath link = new GraphicsPath())
                {
                    float dy = (y2 - y1) * 0.5f;
                    link.AddBezier(x1, y1, x1, y1 + dy, x2, y2 - dy, x2, y2);
                    g.DrawPath(strong, link);
                }
            }
            using (Pen branch = new Pen(Palette.TreeLine, 1.7f))
            {
                branch.StartCap = LineCap.Round;
                branch.EndCap = LineCap.Round;
                branch.LineJoin = LineJoin.Round;
                float sx = tr.X + tr.Width / 2f;
                float sy = tr.Bottom;
                float elbow = sy + 9f;
                float trunkX = leafX - indent / 2f;
                float lastCenterY = leafRects[leafRects.Count - 1].Y + leafRects[leafRects.Count - 1].Height / 2f;
                g.DrawLine(branch, sx, sy, sx, elbow);
                g.DrawLine(branch, sx, elbow, trunkX, elbow);
                g.DrawLine(branch, trunkX, elbow, trunkX, lastCenterY);
                for (int i = 0; i < leafRects.Count; i++)
                    g.DrawLine(branch, trunkX, leafRects[i].Y + leafRects[i].Height / 2f, leafRects[i].X, leafRects[i].Y + leafRects[i].Height / 2f);
            }

            DrawTreeCard(g, rr, rootM, false, route);
            DrawTreeCard(g, tr, targetM, true, route);
            DrawLeafHeader(g, new RectangleF(leafX, leafHeaderTop, leafW, 26f), leaves.Count, route.NextSteps.Count == 0);
            for (int i = 0; i < leaves.Count; i++)
            {
                DrawLeaf(g, leafRects[i], leaves[i], i);
                leafCardRects.Add(leafRects[i]);
            }
            return bottom;
        }

        private static void DrawBranchCurve(Graphics g, Pen pen, float x1, float y1, float x2, float y2)
        {
            float dx = Math.Max(18f, Math.Abs(x2 - x1) * 0.52f);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(x1, y1, x1 + dx, y1, x2 - dx, y2, x2, y2);
                g.DrawPath(pen, path);
            }
        }

        private void DrawTreeCard(Graphics g, RectangleF rect, TreeCardMetrics m, bool target, CompiledRoute route)
        {
            Draw.SurfaceCard(g, rect, 8f);
            if (target && m.IsMissing) Draw.StrokeRound(g, rect, 8f, Palette.ErrorLine, 1.5f);
            Color iconColor = target ? (m.IsMissing ? Palette.Error : Palette.BrandDark) : Palette.BrandDark;
            Color eyebrowColor = iconColor;
            float px = rect.X + TreeCardPad;
            float py = rect.Y + TreeCardPad;
            float innerW = rect.Width - TreeCardPad * 2f;

            RectangleF tile = new RectangleF(px, py + 5f, 34f, 34f);
            if (target && m.IsMissing)
            {
                Draw.Card(g, tile, 6f, Palette.ErrorSoft, Palette.ErrorLine);
            }
            else
            {
                // A quiet accent tinted glyph tile; download and landing share
                // the single system accent and are distinguished by their icons.
                Draw.Card(g, tile, 6f, Palette.BrandSoft, Palette.BrandLine);
            }
            RectangleF icon = new RectangleF(tile.X + 8f, tile.Y + 8f, 18f, 18f);
            if (target) Draw.IconTarget(g, icon, iconColor);
            else Draw.IconFolder(g, icon, iconColor);
            float tx = px + 44f;
            float tw = rect.Width - TreeCardPad * 2f - 44f;
            Draw.Label(g, m.Eyebrow, UiFonts.TinyBold, new RectangleF(tx, py - 1f, tw, 15f), eyebrowColor, Draw.Single);
            Draw.Label(g, m.Title, UiFonts.TreeTitle, new RectangleF(tx, py + 12f, tw, 24f), Palette.Ink, Draw.Single);
            Draw.Label(g, m.Subtitle, UiFonts.Tiny, new RectangleF(tx, py + 35f, tw, 16f), Palette.Muted, Draw.Single);

            float y = py + TreeHeaderH + TreeHeaderGap;
            RectangleF box = new RectangleF(px, y, innerW, m.BoxH);
            if (target)
            {
                if (m.IsMissing) Draw.Card(g, box, 6f, Palette.ErrorSoft, Palette.ErrorLine);
                else if (route.Rule != null) Draw.Card(g, box, 6f, Palette.BrandSoft, Palette.BrandLine);
                else Draw.Card(g, box, 6f, Palette.SurfaceAlt, Palette.Border);
            }
            else Draw.Card(g, box, 6f, Palette.SurfaceAlt, Palette.Border);
            Color labelColor = target
                ? (m.IsMissing ? Palette.Error : (route.Rule != null ? Palette.BrandDark : Palette.Muted))
                : (m.CanCopy ? Palette.BrandDark : Palette.Muted);
            Draw.Label(g, target ? "目标路径" : "下载路径", UiFonts.TinyBold,
                new RectangleF(box.X + 10f, box.Y + 6f, Math.Max(36f, box.Width - 10f - TreeCopyW - 16f), TreeCopyH), labelColor, Draw.Single);
            if (m.CanCopy)
            {
                DrawCopyButton(g, m.CopyKey, new RectangleF(box.Right - 8f - TreeCopyW, box.Y + 6f, TreeCopyW, TreeCopyH), target ? route.Target : route.LocationPath);
            }
            else if (target && m.IsMissing)
            {
                RectangleF badge = new RectangleF(box.Right - 8f - TreeCopyW, box.Y + 6f, TreeCopyW, TreeCopyH);
                Draw.FillRound(g, badge, 5f, Palette.Surface);
                Draw.StrokeRound(g, badge, 5f, Palette.ErrorLine, 1f);
                Draw.Label(g, "待补全", UiFonts.TinyBold, badge, Palette.Error, Draw.SingleCenter);
            }

            float lineY = box.Y + 7f + TreeCopyH + 2f;
            int lineH = Draw.LineHeight(UiFonts.MonoBold);
            Color pathColor = m.IsMissing ? Palette.Error : (m.CanCopy ? Palette.Ink : Palette.Muted);
            for (int i = 0; i < m.PathLines.Count; i++)
            {
                Draw.Label(g, m.PathLines[i], UiFonts.MonoBold, new RectangleF(box.X + 10f, lineY, box.Width - 20f, lineH + 1f), pathColor, Draw.PathLine);
                lineY += lineH;
            }
            y = box.Bottom;

            if (m.HasAlert)
            {
                y += TreeSectionGap;
                RectangleF alert = new RectangleF(px, y, innerW, m.AlertH);
                Draw.Card(g, alert, 6f, Palette.ErrorSoft, Palette.ErrorLine);
                Draw.IconWarning(g, new RectangleF(alert.X + 11f, alert.Y + 8f, 14f, 14f), Palette.Error, 1.4f);
                Draw.Label(g, m.AlertText, UiFonts.Small, new RectangleF(alert.X + 31f, alert.Y + 6f, alert.Width - 42f, alert.Height - 12f), Palette.Error, Draw.Wrap);
                y = alert.Bottom;
            }
            if (m.HasNote)
            {
                y += TreeSectionGap;
                Draw.IconInfo(g, new RectangleF(px, y + 1f, 13f, 13f), Palette.Muted, 1.4f);
                Draw.Label(g, m.NoteText, UiFonts.Small, new RectangleF(px + 18f, y - 1f, innerW - 18f, m.NoteH + 2f), Palette.Muted, Draw.Wrap);
                y += m.NoteH;
            }
            y += TreeBlockGap;
            Draw.Label(g, m.WhyLabel, UiFonts.TinyBold, new RectangleF(px, y, innerW, 15f), Palette.InkSoft, Draw.Single);
            y += TreeWhyLabelH;
            Draw.Label(g, m.WhyText, UiFonts.TreeNode, new RectangleF(px, y, innerW, m.WhyBodyH + 2f), Palette.Muted, Draw.Wrap);
        }

        private static void DrawLeafHeader(Graphics g, RectangleF rect, int count, bool placeholderOnly)
        {
            Draw.Card(g, new RectangleF(rect.X, rect.Y + 2f, 22f, 22f), 11f, Palette.BrandSoft, Palette.BrandLine);
            Draw.IconCheck(g, new RectangleF(rect.X + 5.5f, rect.Y + 7.5f, 11f, 11f), Palette.BrandDark, 1.7f);
            Draw.Label(g, "接下来要做", UiFonts.SmallBold, new RectangleF(rect.X + 29f, rect.Y, Math.Max(60f, rect.Width - 122f), 26f), Palette.Ink, Draw.Single);
            string text = placeholderOnly ? "无额外步骤" : count + " 项";
            float cw = Math.Max(40f, Draw.TextWidth(text, UiFonts.TinyBold) + 16f);
            RectangleF pill = new RectangleF(rect.Right - cw, rect.Y + 4f, cw, 18f);
            if (placeholderOnly) Draw.Card(g, pill, 9f, Palette.SurfaceAlt, Palette.Border);
            else
            {
                Draw.Card(g, pill, 9f, Palette.BrandSoft, Palette.BrandLine);
            }
            Draw.Label(g, text, UiFonts.TinyBold, pill, placeholderOnly ? Palette.Muted : Palette.BrandDark, Draw.SingleCenter);
        }

        private static void DrawLeaf(Graphics g, RectangleF rect, TreeLeafMetrics m, int index)
        {
            Draw.SurfaceCard(g, rect, 8f);
            float numSize = 24f;
            RectangleF badge = new RectangleF(rect.X + 12f, rect.Y + (rect.Height - numSize) / 2f, numSize, numSize);
            Draw.Card(g, badge, 6f, Palette.BrandSoft, Palette.BrandLine);
            if (m.IsPlaceholder)
                Draw.IconCheck(g, new RectangleF(badge.X + 5f, badge.Y + 5f, 14f, 14f), Palette.BrandDark, 1.7f);
            else
                Draw.Label(g, (index + 1).ToString(), UiFonts.Number, badge, Palette.BrandDark, Draw.SingleCenter);
            float textX = rect.X + 12f + numSize + 10f;
            float textW = rect.Right - textX - 14f;
            float textY = rect.Y + (rect.Height - m.TextH) / 2f;
            Draw.Label(g, m.Text, UiFonts.TreeNode, new RectangleF(textX, textY, textW, m.TextH + 2f), m.IsPlaceholder ? Palette.Muted : Palette.Ink, Draw.Wrap);
        }

        private void DrawCopyButton(Graphics g, string key, RectangleF rect, string text)
        {
            bool hover = hoverKey == key || focusKey == key;
            bool justCopied = feedbackKey == key;
            string label = "复制";
            Color fill = Palette.Surface;
            Color border = Palette.BorderStrong;
            Color ink = Palette.BrandDark;
            if (justCopied)
            {
                label = feedbackOk ? "已复制" : "复制失败";
                fill = feedbackOk ? Palette.Brand : Palette.ErrorSoft;
                border = feedbackOk ? Palette.Brand : Palette.ErrorLine;
                ink = feedbackOk ? Palette.OnBrand : Palette.Error;
            }
            else if (hover)
            {
                fill = Palette.SurfaceAlt;
                border = Palette.Brand;
                ink = Palette.BrandDark;
            }
            Draw.FillRound(g, rect, 4f, fill);
            Draw.StrokeRound(g, rect, 4f, border, 1f);
            Draw.Label(g, label, UiFonts.TinyBold, rect, ink, Draw.SingleCenter);
            hits.Add(key, rect, delegate { CopyText(key, text); });
        }

        private void DrawEmptyRoute(Graphics g, bool noApps, bool searchEmpty)
        {
            routeMaxScroll = 0;
            rootCardRect = RectangleF.Empty;
            targetCardRect = RectangleF.Empty;
            leafCardRects.Clear();
            TreeOrientation = "";
            float cx = routeRect.X + routeRect.Width / 2f;
            float cy = routeRect.Y + routeRect.Height / 2f - 50f;
            Draw.DrawBrandMark(g, new RectangleF(cx - 29f, cy - 66f, 58f, 58f));
            string title = noApps ? "路线图里还没有应用" : "没有找到匹配的应用";
            string desc = noApps ? "添加一个应用，就能按路线图自动生成保存位置。" : "换个关键词试试，或者清除搜索查看全部应用。";
            Draw.Label(g, title, UiFonts.H2, new RectangleF(routeRect.X + 30f, cy + 6f, routeRect.Width - 60f, 30f), Palette.Ink, Draw.SingleCenter);
            Draw.Label(g, desc, UiFonts.Body, new RectangleF(routeRect.X + 50f, cy + 42f, routeRect.Width - 100f, 26f), Palette.Muted, Draw.SingleCenter);
            string label = noApps ? "添加应用" : "清除搜索";
            RectangleF button = new RectangleF(cx - 58f, cy + 86f, 116f, 38f);
            string key = noApps ? "empty-add" : "clear-search";
            bool hover = hoverKey == key || focusKey == key;
            Draw.FillRound(g, button, 4f, hover ? Palette.BrandHover : Palette.Brand);
            Draw.Label(g, label, UiFonts.BodyBold, button, Palette.OnBrand, Draw.SingleCenter);
            if (noApps) hits.Add(key, button, delegate { OpenEditor(true); });
            else hits.Add(key, button, ClearSearch);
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
            if (hoverKey.Length > 0)
            {
                hoverKey = "";
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            HitTarget hit = hits.Find(e.Location);
            if (hit == null || hit.Action == null) return;
            // Mirror native focus behaviour for painted controls: a click gives
            // the target keyboard scope, so following arrows/Enter act on what
            // was just pressed, while app rows share the single list stop.
            if (hit.Key.StartsWith("app:", StringComparison.Ordinal)) focusKey = "app-list";
            else focusKey = hit.Key;
            ActiveControl = null;
            Focus();
            Invalidate();
            hit.Action();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            RouteWheel(e);
        }

        private void RouteWheel(MouseEventArgs e)
        {
            Point pt = e.Location;
            if (pt == Point.Empty)
            {
                try { pt = PointToClient(Cursor.Position); } catch { }
            }
            int direction = e.Delta > 0 ? -1 : 1;
            PointF logical = new PointF(pt.X / Ui.DpiScale, pt.Y / Ui.DpiScale);
            if (sidebarRect.Contains(logical))
            {
                sidebarScroll = Math.Max(0, Math.Min(sidebarMaxScroll, sidebarScroll + direction * 56));
                Invalidate();
            }
            else if (routeRect.Contains(logical))
            {
                routeScroll = Math.Max(0, Math.Min(routeMaxScroll, routeScroll + direction * 72));
                Invalidate();
            }
        }
    }
}
