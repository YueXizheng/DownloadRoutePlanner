using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    /// <summary>A focused form for editing one app, download location or rule.</summary>
    public class RecordDialog : ThemedForm
    {
        private class Option
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }

        private readonly RoadmapStore store;
        private readonly RecordKind kind;
        private readonly string recordId;
        private readonly bool isNew;
        private readonly Panel scrollPanel;
        private readonly FlowLayoutPanel flow;
        private readonly Label titleLabel;
        private readonly Label subtitleLabel;
        private readonly Label errorLabel;
        private readonly Button cancelButton;
        private readonly Button saveButton;
        private readonly List<Panel> rows = new List<Panel>();
        private readonly List<Control> inputs = new List<Control>();
        private readonly List<Label> hints = new List<Label>();
        private readonly List<Label> fieldLabels = new List<Label>();
        private readonly List<Label> passiveLabels = new List<Label>();
        private string originalSignature = "";
        private bool allowClose;
        private bool saved;
        private bool building;
        public string SavedRecordId { get; private set; }

        // App fields
        private TextBox appName;
        private ComboBox appRule;
        private ComboBox appDownload;
        private TextBox appExtraWhy;
        private TextBox appExtraNext;
        private TextBox aiInput;
        private Button aiButton;
        private Button aiSettingsButton;
        private FlowLayoutPanel aiActions;
        private Label aiStatusLabel;
        private bool aiBusy;
        private readonly Dictionary<string, Control> paramControls = new Dictionary<string, Control>();
        private readonly Dictionary<string, string> draftParams = new Dictionary<string, string>();
        private string draftRuleId = "";
        private string draftDownloadId = "";

        // Location / rule fields
        private TextBox locName;
        private TextBox locPath;
        private TextBox locWhy;
        private TextBox ruleName;
        private TextBox ruleTarget;
        private TextBox ruleWhy;
        private TextBox ruleNext;
        private TextBox ruleCategories;

        public RecordDialog(RoadmapStore store, RecordKind kind, string id)
        {
            this.store = store;
            this.kind = kind;
            recordId = id;
            isNew = String.IsNullOrEmpty(id);
            building = true;

            Text = RecordTitle();
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            int desiredWidth = 650;
            int desiredHeight = kind == RecordKind.App ? 850 : (kind == RecordKind.Rule ? 760 : 680);
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int workW = Ui.Logical(work.Width);
            int workH = Ui.Logical(work.Height);
            ClientSize = Ui.Size(Math.Min(desiredWidth, Math.Max(540, workW - 32)), Math.Min(desiredHeight, Math.Max(480, workH - 40)));
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            Font = UiFonts.Body;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            titleLabel = new Label();
            titleLabel.AutoSize = false;
            titleLabel.Font = UiFonts.PageTitle;
            titleLabel.ForeColor = Palette.Ink;
            titleLabel.BackColor = Palette.Surface;
            titleLabel.Text = RecordTitle();
            Controls.Add(titleLabel);

            subtitleLabel = new Label();
            subtitleLabel.AutoSize = false;
            subtitleLabel.Font = UiFonts.Body;
            subtitleLabel.ForeColor = Palette.Muted;
            subtitleLabel.BackColor = Palette.Surface;
            subtitleLabel.Text = RecordSubtitle();
            Controls.Add(subtitleLabel);

            scrollPanel = new Panel();
            scrollPanel.BackColor = Palette.Surface;
            scrollPanel.AutoScroll = true;
            Controls.Add(scrollPanel);

            flow = new FlowLayoutPanel();
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoSize = true;
            flow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flow.BackColor = Palette.Surface;
            flow.Padding = new Padding(0);
            flow.Margin = new Padding(0);
            scrollPanel.Controls.Add(flow);

            errorLabel = new Label();
            errorLabel.AutoSize = false;
            errorLabel.Font = UiFonts.SmallBold;
            errorLabel.ForeColor = Palette.Error;
            errorLabel.BackColor = Palette.Surface;
            errorLabel.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(errorLabel);

            cancelButton = MakeButton("取消", false, false);
            saveButton = MakeButton(isNew ? AddButtonText() : "保存修改", true, false);
            AcceptButton = saveButton;
            CancelButton = cancelButton;
            cancelButton.Click += delegate { TryCancel(); };
            saveButton.Click += delegate { TrySave(); };
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            BuildForm();
            building = false;
            originalSignature = CurrentSignature();
            LayoutControls();
            AcceptButton = saveButton;
            CancelButton = cancelButton;
            Shown += delegate
            {
                ApplyControlThemes();
                FocusFirstField();
            };
        }

        private string RecordTitle()
        {
            if (kind == RecordKind.App) return isNew ? "添加应用" : "编辑应用";
            if (kind == RecordKind.Location) return isNew ? "添加下载位置" : "编辑下载位置";
            return isNew ? "添加路线规则" : "编辑路线规则";
        }

        private string RecordSubtitle()
        {
            if (kind == RecordKind.App) return isNew ? "手动选择规则并填好参数，或先让 AI 判断再核对；保存后自动生成路线树。" : "可让 AI 重新判断并填入表单，核对后保存，这个应用的树状路线会立即重算。";
            if (kind == RecordKind.Location) return "保存后，使用这个下载位置的应用路线会自动更新。";
            return "目标模板里可以用 {占位参数}；保存后所有使用这条规则的应用会自动重算。";
        }

        private string AddButtonText()
        {
            if (kind == RecordKind.App) return "添加应用";
            if (kind == RecordKind.Location) return "添加位置";
            return "添加规则";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.ScaleTransform(Ui.DpiScale, Ui.DpiScale);
            float w = ClientSize.Width / Ui.DpiScale;
            float h = ClientSize.Height / Ui.DpiScale;
            using (Pen line = new Pen(Palette.Border, 1f))
                g.DrawLine(line, 0f, h - 76f, w, h - 76f);
        }

        protected override void OnThemeChanged()
        {
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            if (titleLabel != null) { titleLabel.ForeColor = Palette.Ink; titleLabel.BackColor = Palette.Surface; }
            if (subtitleLabel != null) { subtitleLabel.ForeColor = Palette.Muted; subtitleLabel.BackColor = Palette.Surface; }
            if (scrollPanel != null) scrollPanel.BackColor = Palette.Surface;
            if (flow != null) flow.BackColor = Palette.Surface;
            if (errorLabel != null) { errorLabel.ForeColor = Palette.Error; errorLabel.BackColor = Palette.Surface; }
            for (int i = 0; i < rows.Count; i++) rows[i].BackColor = Palette.Surface;
            for (int i = 0; i < fieldLabels.Count; i++)
            {
                fieldLabels[i].ForeColor = Palette.InkSoft;
                fieldLabels[i].BackColor = Palette.Surface;
            }
            for (int i = 0; i < hints.Count; i++)
            {
                hints[i].ForeColor = Palette.Muted;
                hints[i].BackColor = Palette.Surface;
            }
            for (int i = 0; i < passiveLabels.Count; i++)
            {
                passiveLabels[i].ForeColor = Palette.Muted;
                passiveLabels[i].BackColor = Palette.Surface;
            }
            for (int i = 0; i < inputs.Count; i++)
            {
                FluentInputHost host = inputs[i] as FluentInputHost;
                if (host != null) host.RefreshTheme();
            }
            StyleButton(cancelButton, false, false);
            StyleButton(saveButton, true, false);
            if (aiButton != null) StyleButton(aiButton, true, false);
            if (aiSettingsButton != null) StyleButton(aiSettingsButton, false, false);
            if (aiActions != null) aiActions.BackColor = Palette.Surface;
            if (aiStatusLabel != null) { aiStatusLabel.BackColor = Palette.Surface; aiStatusLabel.ForeColor = Palette.Muted; }
            if (IsHandleCreated)
            {
                ApplyControlThemes();
                LayoutControls();
            }
            Invalidate(true);
        }

        private void ApplyControlThemes()
        {
            if (scrollPanel != null) Win11Chrome.ApplyControlTheme(scrollPanel);
            ApplyControlThemesRecursive(this);
        }

        private static void ApplyControlThemesRecursive(Control root)
        {
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control child = root.Controls[i];
                if (child is TextBox || child is ComboBox || child is FluentInputHost)
                    Win11Chrome.ApplyControlTheme(child);
                ApplyControlThemesRecursive(child);
            }
        }

        private void LayoutControls()
        {
            int w = Ui.Logical(ClientSize.Width);
            int h = Ui.Logical(ClientSize.Height);
            Ui.SetBounds(titleLabel, 30, 15, w - 60, 36);
            Ui.SetBounds(subtitleLabel, 32, 53, w - 64, 22);
            Ui.SetBounds(scrollPanel, 24, 82, w - 48, h - 82 - 108);
            Ui.SetBounds(errorLabel, 32, h - 102, w - 64, 24);
            int buttonY = h - 22 - 38;
            int saveX = w - 32 - 124;
            int cancelX = saveX - 10 - 88;
            Ui.SetBounds(saveButton, saveX, buttonY, 124, 38);
            Ui.SetBounds(cancelButton, cancelX, buttonY, 88, 38);
            ApplyRoundedRegion(cancelButton);
            ApplyRoundedRegion(saveButton);

            // When the form is too short, let the vertical scrollbar appear first,
            // then fit the flow to the *actual* remaining client width. Otherwise
            // WinForms also shows a stray horizontal scrollbar.
            scrollPanel.AutoScroll = false;
            int fullFlowWidth = Math.Max(Ui.S(300), scrollPanel.ClientSize.Width - Ui.S(28));
            ArrangeFlow(fullFlowWidth);
            if (flow.PreferredSize.Height > scrollPanel.ClientSize.Height)
            {
                scrollPanel.AutoScroll = true;
                scrollPanel.PerformLayout();
                int narrowed = Math.Max(Ui.S(300), scrollPanel.ClientSize.Width - Ui.S(28));
                ArrangeFlow(narrowed);
                scrollPanel.PerformLayout();
                int settled = Math.Max(Ui.S(300), scrollPanel.ClientSize.Width - Ui.S(28));
                if (settled != narrowed) ArrangeFlow(settled);
            }
            else
            {
                scrollPanel.AutoScroll = true;
                scrollPanel.PerformLayout();
            }
        }

        private void ArrangeFlow(int flowWidth)
        {
            int inset = Ui.S(2);
            flow.SetBounds(Ui.S(6), Ui.S(2), flowWidth, flow.PreferredSize.Height);
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Width = flowWidth;
            }
            for (int i = 0; i < inputs.Count; i++)
            {
                inputs[i].Width = flowWidth - inset;
            }
            for (int i = 0; i < hints.Count; i++)
            {
                hints[i].MaximumSize = new Size(flowWidth - inset, 0);
                hints[i].Width = flowWidth - inset;
            }
            flow.PerformLayout();
            flow.Height = flow.PreferredSize.Height;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (flow != null) LayoutControls();
            Invalidate();
        }

        private Button MakeButton(string text, bool primary, bool danger)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = UiFonts.BodyBold;
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
            button.TabStop = true;
            StyleButton(button, primary, danger);
            button.Size = Ui.Size(88, 38);
            return button;
        }

        private static void StyleButton(Button button, bool primary, bool danger)
        {
            if (button == null) return;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Palette.BorderStrong;
            if (primary)
            {
                button.BackColor = danger ? Palette.DangerFill : Palette.Brand;
                button.ForeColor = danger ? Palette.OnDanger : Palette.OnBrand;
                button.FlatAppearance.MouseOverBackColor = danger ? Palette.DangerHover : Palette.BrandHover;
                button.FlatAppearance.MouseDownBackColor = danger ? Palette.DangerPressed : Palette.BrandPressed;
            }
            else
            {
                button.BackColor = Palette.Surface;
                button.ForeColor = Palette.InkSoft;
                button.FlatAppearance.MouseOverBackColor = Palette.SurfaceAlt;
                button.FlatAppearance.MouseDownBackColor = Palette.Border;
            }
            button.Invalidate();
        }

        private static void ApplyRoundedRegion(Button button)
        {
            if (button == null) return;
            if (button.Region != null) button.Region.Dispose();
            using (GraphicsPath path = Draw.RoundRect(new RectangleF(0, 0, button.Width, button.Height), Ui.S(4f)))
            {
                button.Region = new Region(path);
            }
        }

        private TextBox NewTextBox(bool multiline, int height, string accessibleName)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Palette.InputBg;
            box.ForeColor = Palette.Ink;
            box.Font = UiFonts.Input;
            box.Multiline = multiline;
            if (multiline)
            {
                box.AcceptsReturn = true;
                box.ScrollBars = height >= 64 ? ScrollBars.Vertical : ScrollBars.None;
                box.Height = Ui.S(height);
            }
            box.AccessibleName = accessibleName;
            box.TextChanged += delegate { ClearError(); };
            return box;
        }

        private ComboBox NewComboBox(string accessibleName)
        {
            ComboBox box = new ComboBox();
            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.FlatStyle = FlatStyle.Flat;
            box.BackColor = Palette.InputBg;
            box.ForeColor = Palette.Ink;
            box.Font = UiFonts.Input;
            box.AccessibleName = accessibleName;
            PrepareComboBox(box);
            box.SelectedIndexChanged += delegate { ClearError(); };
            return box;
        }

        private static void PrepareComboBox(ComboBox box)
        {
            // Native DropDownList combos keep a white interior in dark mode;
            // owner-drawing gives the closed field and the popup a Fluent surface.
            box.FlatStyle = FlatStyle.Flat;
            box.DrawMode = DrawMode.OwnerDrawFixed;
            box.ItemHeight = Ui.S(24);
            box.DrawItem += ComboDrawItem;
        }

        private static void ComboDrawItem(object sender, DrawItemEventArgs e)
        {
            ComboBox combo = sender as ComboBox;
            if (combo == null || e.Index < 0 || e.Index >= combo.Items.Count) return;
            bool highlighted = (e.State & DrawItemState.Selected) == DrawItemState.Selected &&
                               (e.State & DrawItemState.ComboBoxEdit) != DrawItemState.ComboBoxEdit;
            Color back = highlighted ? Palette.Brand : Palette.InputBg;
            Color fore = highlighted ? Palette.OnBrand : Palette.Ink;
            using (SolidBrush brush = new SolidBrush(back)) e.Graphics.FillRectangle(brush, e.Bounds);
            string text = combo.GetItemText(combo.Items[e.Index]);
            Rectangle textRect = new Rectangle(e.Bounds.X + Ui.S(8), e.Bounds.Y, Math.Max(1, e.Bounds.Width - Ui.S(16)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, combo.Font, textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private void AddField(string labelText, Control input, string hint)
        {
            Panel row = new Panel();
            row.BackColor = Palette.Surface;
            row.Margin = new Padding(0);
            row.Width = Ui.S(575);
            Label label = new Label();
            label.AutoSize = false;
            label.Font = UiFonts.SmallBold;
            label.ForeColor = Palette.InkSoft;
            label.BackColor = Palette.Surface;
            label.Text = labelText;
            label.SetBounds(0, 0, Ui.S(575), Ui.S(18));
            row.Controls.Add(label);
            fieldLabels.Add(label);
            Control visual = input;
            if (input is TextBoxBase || input is ComboBox)
            {
                FluentInputHost host = new FluentInputHost(input);
                host.Width = Ui.S(573);
                if (input is TextBox && ((TextBox)input).Multiline) host.Height = Math.Max(Ui.S(32), input.Height + Ui.S(10));
                else host.Height = Ui.S(32);
                inputs.Add(host);
                visual = host;
            }
            else
            {
                Label passive = input as Label;
                if (passive != null)
                {
                    passive.BackColor = Palette.Surface;
                    passive.ForeColor = Palette.Muted;
                    passiveLabels.Add(passive);
                }
            }
            visual.Location = new Point(0, Ui.S(20));
            visual.Width = Ui.S(573);
            row.Controls.Add(visual);
            int bottom = visual.Bottom;
            if (!String.IsNullOrEmpty(hint))
            {
                Label hintLabel = new Label();
                hintLabel.AutoSize = true;
                hintLabel.Font = UiFonts.Small;
                hintLabel.ForeColor = Palette.Muted;
                hintLabel.BackColor = Palette.Surface;
                hintLabel.Text = hint;
                hintLabel.MaximumSize = new Size(Ui.S(573), 0);
                hintLabel.Location = new Point(0, bottom + Ui.S(1));
                row.Controls.Add(hintLabel);
                hints.Add(hintLabel);
                bottom = hintLabel.Bottom;
            }
            row.Height = bottom + Ui.S(2);
            rows.Add(row);
            flow.Controls.Add(row);
        }

        private void ClearError()
        {
            if (building) return;
            if (errorLabel.Text.Length > 0) errorLabel.Text = "";
        }

        private void SetError(string message)
        {
            errorLabel.Text = message ?? "";
            errorLabel.BringToFront();
        }

        private void ClearFields()
        {
            flow.SuspendLayout();
            flow.Controls.Clear();
            rows.Clear();
            inputs.Clear();
            hints.Clear();
            fieldLabels.Clear();
            passiveLabels.Clear();
            paramControls.Clear();
            flow.ResumeLayout();
        }

        private void BuildForm()
        {
            if (kind == RecordKind.App) BuildAppForm();
            else if (kind == RecordKind.Location) BuildLocationForm();
            else BuildRuleForm();
            flow.PerformLayout();
            LayoutControls();
        }

        private void LoadAppDraft()
        {
            AppDefinition app = isNew ? null : RoadmapEngine.FindApp(store.State, recordId);
            if (app != null)
            {
                appName = NewTextBox(false, 0, "应用名称");
                appName.Text = app.name ?? "";
                draftRuleId = app.ruleId ?? "";
                draftDownloadId = app.downloadId ?? "";
                draftParams.Clear();
                if (app.parameters != null)
                    foreach (KeyValuePair<string, string> pair in app.parameters) draftParams[pair.Key] = pair.Value;
                appExtraWhy = NewTextBox(true, 52, "补充说明");
                appExtraWhy.Text = app.extraWhy ?? "";
                appExtraNext = NewTextBox(true, 68, "额外步骤");
                appExtraNext.Text = app.extraNext == null ? "" : String.Join(Environment.NewLine, app.extraNext.ToArray());
            }
            else
            {
                appName = NewTextBox(false, 0, "应用名称");
                RuleDefinition preferred = RoadmapEngine.FindRule(store.State, "installed-app");
                if (preferred == null && store.State.rules.Count > 0) preferred = store.State.rules[0];
                draftRuleId = preferred == null ? "" : preferred.id;
                LocationDefinition preferredLocation = RoadmapEngine.FindLocation(store.State, "inbox");
                if (preferredLocation == null && store.State.locations.Count > 0) preferredLocation = store.State.locations[0];
                draftDownloadId = preferredLocation == null ? "" : preferredLocation.id;
                draftParams.Clear();
                appExtraWhy = NewTextBox(true, 52, "补充说明");
                appExtraNext = NewTextBox(true, 68, "额外步骤");
            }
            InitAiControls();

            appRule = NewComboBox("走哪条路线规则");
            appRule.Items.Clear();
            for (int i = 0; i < store.State.rules.Count; i++)
                appRule.Items.Add(new Option { Id = store.State.rules[i].id, Name = store.State.rules[i].name });
            SelectOption(appRule, draftRuleId);
            appRule.SelectedIndexChanged += AppRuleChanged;

            appDownload = NewComboBox("下载文件先存到");
            appDownload.Items.Clear();
            for (int i = 0; i < store.State.locations.Count; i++)
                appDownload.Items.Add(new Option { Id = store.State.locations[i].id, Name = store.State.locations[i].name });
            SelectOption(appDownload, draftDownloadId);
            appDownload.SelectedIndexChanged += delegate { ClearError(); };
        }

        private static void SelectOption(ComboBox box, string id)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                Option option = box.Items[i] as Option;
                if (option != null && option.Id == id) { box.SelectedIndex = i; return; }
            }
            if (box.Items.Count > 0) box.SelectedIndex = 0;
        }

        private void BuildAppForm()
        {
            if (appName == null) LoadAppDraft();
            ClearFields();
            flow.SuspendLayout();
            AddField("AI 智能判断（可选：先描述，让 AI 帮你选）", aiInput,
                "例如：“刚下载了一个新软件安装包，应该装到哪里？”AI 只给建议并填入表单，保存前由你核对。");
            AddField(" ", aiActions,
                "AI 判断需要联网，会把你的描述和当前路线规则发送给所配置的模型服务，不会上传本地文件。");
            inputs.Add(aiActions);
            AddField("应用名称（给自己看的名字）", appName, "例如：微信、WPS Office。");
            AddField("走哪条路线规则", appRule, "规则决定目标路径模板、原因和接下来的步骤。");
            AddField("下载文件先存到", appDownload, "这里是下载文件的暂存入口，默认是当前用户的下载文件夹；下载后再按归档目录整理。");

            RuleDefinition rule = RoadmapEngine.FindRule(store.State, draftRuleId);
            List<string> keys = rule == null ? new List<string>() : RoadmapEngine.ExtractPlaceholders(rule.targetTemplate);
            if (keys.Count > 0)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    string labelText = ParamLabel(key);
                    string hint = ParamHint(key, rule);
                    Control input;
                    string existing = draftParams.ContainsKey(key) ? draftParams[key] : "";
                    if (key == "category")
                    {
                        ComboBox combo = new ComboBox();
                        combo.DropDownStyle = ComboBoxStyle.DropDown;
                        combo.FlatStyle = FlatStyle.Flat;
                        combo.BackColor = Palette.InputBg;
                        combo.ForeColor = Palette.Ink;
                        combo.Font = UiFonts.Input;
                        combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                        combo.AutoCompleteSource = AutoCompleteSource.ListItems;
                        combo.AccessibleName = labelText;
                        PrepareComboBox(combo);
                        if (rule != null && rule.categories != null)
                            for (int c = 0; c < rule.categories.Count; c++) combo.Items.Add(rule.categories[c]);
                        combo.Text = existing;
                        combo.TextChanged += OnParamChanged;
                        combo.SelectedIndexChanged += OnParamChanged;
                        input = combo;
                    }
                    else
                    {
                        TextBox text = NewTextBox(false, 0, labelText);
                        text.Text = existing;
                        text.TextChanged += OnParamChanged;
                        input = text;
                    }
                    input.Tag = key;
                    paramControls[key] = input;
                    AddField(labelText, input, hint);
                }
            }
            else
            {
                Label none = new Label();
                none.AutoSize = true;
                none.Font = UiFonts.Small;
                none.ForeColor = Palette.Muted;
                none.Text = "这条规则不需要占位参数，所有使用它的应用共用同一个目标模板。";
                AddField("目标路径", none, "");
            }
            AddField("补充说明（可选）", appExtraWhy, "补充这条路线特有的原因；会和规则里的原因一起显示。");
            AddField("额外步骤（可选，每行一条）", appExtraNext, "例如：装好后在应用设置里把文件保存路径改到指定目录。");
            flow.ResumeLayout();
            flow.PerformLayout();
            LayoutControls();
        }

        private void InitAiControls()
        {
            if (aiInput != null) return;
            aiInput = NewTextBox(true, 54, "AI 描述");
            aiButton = MakeButton("AI 判断并填入", true, false);
            aiButton.Width = Ui.S(148);
            aiButton.Height = Ui.S(38);
            aiButton.AccessibleName = "AI 判断并填入";
            aiButton.Click += AiButtonClicked;
            aiSettingsButton = MakeButton("AI 设置", false, false);
            aiSettingsButton.Width = Ui.S(88);
            aiSettingsButton.Height = Ui.S(38);
            aiSettingsButton.AccessibleName = "AI 设置";
            aiSettingsButton.Click += delegate { OpenAiSettings(); };
            aiStatusLabel = new Label();
            aiStatusLabel.AutoSize = false;
            aiStatusLabel.UseMnemonic = false;
            aiStatusLabel.Font = UiFonts.Small;
            aiStatusLabel.ForeColor = Palette.Muted;
            aiStatusLabel.BackColor = Palette.Surface;
            aiStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
            aiStatusLabel.AccessibleName = "AI 状态";
            aiStatusLabel.Text = "";
            aiStatusLabel.AutoEllipsis = true;
            aiStatusLabel.Size = new Size(Ui.S(208), Ui.S(40));
            aiStatusLabel.Margin = new Padding(Ui.S(4), 0, 0, 0);
            aiActions = new FlowLayoutPanel();
            aiActions.FlowDirection = FlowDirection.LeftToRight;
            aiActions.WrapContents = false;
            aiActions.AutoSize = false;
            aiActions.BackColor = Palette.Surface;
            aiActions.Margin = new Padding(0);
            aiActions.Padding = new Padding(0);
            aiActions.Height = Ui.S(40);
            aiButton.Margin = new Padding(0, Ui.S(1), Ui.S(8), 0);
            aiSettingsButton.Margin = new Padding(0, Ui.S(1), 0, 0);
            aiActions.Controls.Add(aiButton);
            aiActions.Controls.Add(aiSettingsButton);
            aiActions.Controls.Add(aiStatusLabel);
            ApplyRoundedRegion(aiButton);
            ApplyRoundedRegion(aiSettingsButton);
        }

        private static string ShortMessage(string message, int maxLength)
        {
            string text = (message ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (text.Length > maxLength) text = text.Substring(0, maxLength - 1) + "…";
            return text;
        }

        private static string ConfidenceLabel(string confidence)
        {
            if (confidence == "high") return "高";
            if (confidence == "low") return "低";
            return "中";
        }

        private void OpenAiSettings()
        {
            using (AiSettingsDialog dialog = new AiSettingsDialog(store.DataDirectory))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    ClearError();
                    if (aiStatusLabel != null) aiStatusLabel.Text = "AI 设置已保存";
                }
            }
        }

        private void FinishAiRequest()
        {
            aiBusy = false;
            if (!IsDisposed)
            {
                if (aiButton != null) aiButton.Enabled = true;
                if (saveButton != null) saveButton.Enabled = true;
            }
        }

        private void HandleAiFailure(Exception ex)
        {
            if (aiStatusLabel != null) aiStatusLabel.Text = "判断失败，可重试或手动填写";
            SetError("AI 判断失败：" + ShortMessage(ex == null ? "未知错误" : ex.Message, 110));
        }

        private void AiButtonClicked(object sender, EventArgs e)
        {
            if (aiBusy) return;
            string input = (aiInput == null ? "" : aiInput.Text ?? "").Trim();
            if (input.Length == 0 && appName != null) input = (appName.Text ?? "").Trim();
            if (input.Length == 0)
            {
                SetError("请先在 AI 描述框里填应用名称或一句说明，再让 AI 判断。");
                if (aiInput != null) aiInput.Focus();
                return;
            }
            ClearError();
            aiBusy = true;
            if (aiButton != null) aiButton.Enabled = false;
            if (saveButton != null) saveButton.Enabled = false;
            if (aiStatusLabel != null) aiStatusLabel.Text = "正在请 AI 判断，请稍候…";
            AiConnectionSettings settings = AiSettingsStore.Resolve(store.DataDirectory);
            Roadmap snapshot = store.State;
            string userInput = input;
            // Do the blocking HTTP work off the UI thread. Completion is explicitly
            // marshalled back with BeginInvoke so this also works when the form is
            // driven by a message pump other than Application.Run (as in UI tests).
            Task.Run(delegate
            {
                AiSuggestion suggestion = null;
                Exception failure = null;
                try { suggestion = AiRouteAdvisor.Suggest(snapshot, userInput, settings); }
                catch (Exception ex) { failure = ex; }
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke((Action)delegate
                    {
                        if (IsDisposed) return;
                        try
                        {
                            if (failure != null) HandleAiFailure(failure);
                            else ApplyAiSuggestion(suggestion);
                        }
                        catch (Exception ex)
                        {
                            HandleAiFailure(ex);
                        }
                        finally
                        {
                            FinishAiRequest();
                        }
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        private void ApplyAiSuggestion(AiSuggestion suggestion)
        {
            if (suggestion == null) throw new AiServiceException("AI 没有返回判断结果。");
            SyncAppDraft();
            building = true;
            try
            {
                draftRuleId = suggestion.RuleId;
                draftDownloadId = suggestion.DownloadId;
                draftParams.Clear();
                foreach (KeyValuePair<string, string> pair in suggestion.Parameters) draftParams[pair.Key] = pair.Value;
                appName.Text = suggestion.Name ?? "";
                appExtraWhy.Text = suggestion.ExtraWhy ?? "";
                appExtraNext.Text = suggestion.ExtraNext == null ? "" : String.Join(Environment.NewLine, suggestion.ExtraNext.ToArray());
                SelectOption(appRule, draftRuleId);
                SelectOption(appDownload, draftDownloadId);
            }
            finally
            {
                building = false;
            }
            BuildAppForm();
            ClearError();
            if (aiStatusLabel != null)
            {
                aiStatusLabel.Text = "已填入（置信度" + ConfidenceLabel(suggestion.Confidence) + "），请核对";
                aiStatusLabel.AccessibleDescription = suggestion.Reason ?? "";
            }
        }

        private void AppRuleChanged(object sender, EventArgs e)
        {
            if (building) return;
            Option chosen = appRule.SelectedItem as Option;
            if (chosen == null) return;
            SyncAppDraft();
            draftRuleId = chosen.Id;
            ClearError();
            BuildAppForm();
        }

        private void OnParamChanged(object sender, EventArgs e)
        {
            Control control = sender as Control;
            if (control == null || !(control.Tag is string)) return;
            draftParams[(string)control.Tag] = control.Text ?? "";
            ClearError();
        }

        private string ParamLabel(string key)
        {
            if (key == "category") return "类别目录";
            if (key == "softwareName") return "软件名（官方英文名）";
            if (key == "toolName") return "工具名";
            if (key == "version") return "版本号";
            if (key == "path") return "默认安装位置";
            if (key == "gameName") return "游戏名";
            if (key == "installPath") return "实际安装路径（相对 Games 根目录）";
            if (key == "dataFolder") return "数据目录名";
            if (key == "client") return "客户端数据目录名";
            if (key == "subfolder") return "缓存子目录";
            return key;
        }

        private string ParamHint(string key, RuleDefinition rule)
        {
            if (key == "category")
            {
                string cats = rule != null && rule.categories != null && rule.categories.Count > 0
                    ? "已登记：" + String.Join("、", rule.categories.ToArray()) + "。" : "";
                return "从已登记的类别里选；新类别请先到“路线规则”里登记。" + cats;
            }
            if (key == "softwareName") return "沿用实际顶层目录名，不加空格；例如 TencentMeeting、VSCode，嵌套时可写 Vendor\\App。";
            if (key == "toolName") return "免安装工具的顶层目录名，例如 TBTool、Everything。";
            if (key == "version") return "实际二级目录名或版本号，例如 v1.0、win64。";
            if (key == "path") return "只在保留默认位置时使用；填实际完整路径，例如 C:\\Program Files\\... 或 %ProgramFiles%\\...。";
            if (key == "gameName") return "Steam 库 common 下的实际游戏目录名，例如 Stellaris、Hollow Knight。";
            if (key == "installPath") return "填相对 Games 根目录的实际路径，例如 ExampleStudio\\ExampleGame。";
            if (key == "dataFolder") return "填应用数据目录名，例如 ExampleApp。";
            if (key == "client") return "例如微信填 WeChat，QQ 填 QQ，钉钉填 DingTalk。";
            if (key == "subfolder") return "例如下载器缓存填 Downloader，解压缓存填 Unzip。";
            return "对应规则目标模板里的 {" + key + "}。";
        }

        private void SyncAppDraft()
        {
            if (appName == null) return;
            Option rule = appRule == null ? null : appRule.SelectedItem as Option;
            Option download = appDownload == null ? null : appDownload.SelectedItem as Option;
            if (rule != null) draftRuleId = rule.Id;
            if (download != null) draftDownloadId = download.Id;
            foreach (KeyValuePair<string, Control> pair in paramControls)
            {
                draftParams[pair.Key] = pair.Value.Text ?? "";
            }
        }

        private void BuildLocationForm()
        {
            LocationDefinition location = isNew ? null : RoadmapEngine.FindLocation(store.State, recordId);
            locName = NewTextBox(false, 0, "位置名称");
            locPath = NewTextBox(false, 0, "保存路径");
            locWhy = NewTextBox(true, 70, "为什么放这里");
            if (location != null)
            {
                locName.Text = location.name ?? "";
                locPath.Text = location.path ?? "";
                locWhy.Text = location.why ?? "";
            }
            ClearFields();
            flow.SuspendLayout();
            AddField("位置名称", locName, "例如：默认下载入口、软件安装包。");
            AddField("保存路径", locPath, "可以保留 YYYY-MM 这类写法；规划路线时会自动替换成当前年月。");
            AddField("为什么放这里 / 说明", locWhy, "用一句新手也能看懂的话说明用途。");
            flow.ResumeLayout();
            flow.PerformLayout();
            LayoutControls();
        }

        private void BuildRuleForm()
        {
            RuleDefinition rule = isNew ? null : RoadmapEngine.FindRule(store.State, recordId);
            ruleName = NewTextBox(false, 0, "规则名称");
            ruleTarget = NewTextBox(false, 0, "目标路径模板");
            ruleWhy = NewTextBox(true, 66, "为什么这样放");
            ruleNext = NewTextBox(true, 82, "接下来怎么做");
            ruleCategories = NewTextBox(true, 52, "类别清单");
            if (rule != null)
            {
                ruleName.Text = rule.name ?? "";
                ruleTarget.Text = rule.targetTemplate ?? "";
                ruleWhy.Text = rule.why ?? "";
                ruleNext.Text = rule.nextSteps == null ? "" : String.Join(Environment.NewLine, rule.nextSteps.ToArray());
                ruleCategories.Text = rule.categories == null ? "" : String.Join(", ", rule.categories.ToArray());
            }
            ClearFields();
            flow.SuspendLayout();
            AddField("规则名称", ruleName, "例如：免安装工具、需安装的应用软件。");
            AddField("目标路径模板", ruleTarget, "用花括号写占位参数，例如 {category}；不需要参数时直接写固定路径（不能留空）。");
            AddField("为什么这样放", ruleWhy, "显示在路线树“落点”节点里的原因。");
            AddField("接下来怎么做（每行一条）", ruleNext, "每行一个步骤，会显示在路线树“接下来要做”的分支下。");
            AddField("类别清单（可选，用逗号或换行分隔）", ruleCategories, "只有带 {category} 占位参数的路线会检查类别是否已登记。");
            flow.ResumeLayout();
            flow.PerformLayout();
            LayoutControls();
        }

        private void FocusFirstField()
        {
            Control first = null;
            if (kind == RecordKind.App) first = appName;
            else if (kind == RecordKind.Location) first = locName;
            else first = ruleName;
            if (first != null)
            {
                first.Focus();
                TextBox box = first as TextBox;
                if (box != null) box.SelectAll();
            }
        }

        private string CurrentSignature()
        {
            StringBuilder sb = new StringBuilder();
            if (kind == RecordKind.App)
            {
                if (appName == null) return "";
                SyncAppDraft();
                sb.Append(appName.Text ?? "").Append('\u001f');
                sb.Append(draftRuleId ?? "").Append('\u001f');
                sb.Append(draftDownloadId ?? "").Append('\u001f');
                if (appRule != null && appRule.SelectedItem is Option) sb.Append(((Option)appRule.SelectedItem).Id);
                sb.Append('\u001f');
                if (appDownload != null && appDownload.SelectedItem is Option) sb.Append(((Option)appDownload.SelectedItem).Id);
                sb.Append('\u001f');
                List<string> keys = new List<string>(draftParams.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count; i++) sb.Append(keys[i]).Append('=').Append(draftParams[keys[i]] ?? "").Append('\u001e');
                sb.Append('\u001f').Append(appExtraWhy == null ? "" : appExtraWhy.Text ?? "").Append('\u001f');
                sb.Append(appExtraNext == null ? "" : appExtraNext.Text ?? "");
            }
            else if (kind == RecordKind.Location)
            {
                if (locName == null) return "";
                sb.Append(locName.Text ?? "").Append('\u001f').Append(locPath.Text ?? "").Append('\u001f').Append(locWhy.Text ?? "");
            }
            else
            {
                if (ruleName == null) return "";
                sb.Append(ruleName.Text ?? "").Append('\u001f').Append(ruleTarget.Text ?? "").Append('\u001f');
                sb.Append(ruleWhy.Text ?? "").Append('\u001f').Append(ruleNext.Text ?? "").Append('\u001f').Append(ruleCategories.Text ?? "");
            }
            return sb.ToString();
        }

        private bool IsDirty()
        {
            return CurrentSignature() != originalSignature;
        }

        private void TryCancel()
        {
            if (IsDirty())
            {
                if (!ConfirmDialog.Ask(this, "放弃修改", "当前表单还有没保存的修改，确定放弃吗？", "放弃修改", "继续编辑", true)) return;
            }
            allowClose = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowClose && !saved && !building && IsDirty())
            {
                e.Cancel = true;
                if (ConfirmDialog.Ask(this, "放弃修改", "当前表单还有没保存的修改，确定放弃吗？", "放弃修改", "继续编辑", true))
                {
                    allowClose = true;
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                return;
            }
            base.OnFormClosing(e);
        }

        private void TrySave()
        {
            ClearError();
            bool ok = false;
            if (kind == RecordKind.App) ok = SaveApp();
            else if (kind == RecordKind.Location) ok = SaveLocation();
            else ok = SaveRule();
            if (!ok) return;
            saved = true;
            allowClose = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private Roadmap BackupState()
        {
            return JsonCodec.Clone(store.State);
        }

        private void Rollback(Roadmap backup)
        {
            store.State.apps = backup.apps;
            store.State.locations = backup.locations;
            store.State.rules = backup.rules;
            store.State.updatedAt = backup.updatedAt;
        }

        private bool SaveWithBackup(Roadmap backup)
        {
            if (store.Commit()) return true;
            string message = store.LastSaveError ?? "未知错误";
            Rollback(backup);
            SetError("没有保存成功：" + message);
            return false;
        }

        private bool SaveApp()
        {
            SyncAppDraft();
            string name = (appName.Text ?? "").Trim();
            if (name.Length == 0) { SetError("请填写应用名称。"); appName.Focus(); return false; }
            for (int i = 0; i < store.State.apps.Count; i++)
            {
                AppDefinition other = store.State.apps[i];
                if (!isNew && other.id == recordId) continue;
                if (other.name != null && other.name.Trim().ToLowerInvariant() == name.ToLowerInvariant())
                {
                    SetError("已存在同名应用，请换一个名称或直接编辑原来的应用。");
                    appName.Focus();
                    return false;
                }
            }
            RuleDefinition rule = RoadmapEngine.FindRule(store.State, draftRuleId);
            if (rule == null) { SetError("请选择一条有效的路线规则。"); appRule.Focus(); return false; }
            List<string> keys = RoadmapEngine.ExtractPlaceholders(rule.targetTemplate);
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                string raw = draftParams.ContainsKey(key) ? draftParams[key] : "";
                string value = (raw ?? "").Trim();
                if (value.Length == 0)
                {
                    SetError("请填写“" + ParamLabel(key) + "”。");
                    FocusParam(key);
                    return false;
                }
                if (key == "softwareName" && Regex.IsMatch(value, @"\s"))
                {
                    SetError("软件名不要包含空格：请使用官方英文名，不加版本号。");
                    FocusParam(key);
                    return false;
                }
                if (key == "category" && rule.categories != null && rule.categories.Count > 0 && !rule.categories.Contains(value))
                {
                    SetError("类别“" + value + "”还没登记：请先关闭本窗口，在“路线规则”登记后再重新添加。");
                    FocusParam(key);
                    return false;
                }
                values[key] = value;
            }
            LocationDefinition location = RoadmapEngine.FindLocation(store.State, draftDownloadId);
            if (location == null) { SetError("请选择一个下载位置。"); appDownload.Focus(); return false; }

            Roadmap backup = BackupState();
            string id = isNew ? RoadmapEngine.MakeId("app", AppIds()) : recordId;
            AppDefinition next = new AppDefinition();
            next.id = id;
            next.name = name;
            next.ruleId = rule.id;
            next.downloadId = location.id;
            next.parameters = values;
            next.extraWhy = (appExtraWhy.Text ?? "").Trim();
            next.extraNext = RoadmapEngine.SplitLines(appExtraNext.Text);
            AppDefinition existing = RoadmapEngine.FindApp(store.State, id);
            if (existing == null) store.State.apps.Add(next);
            else
            {
                int index = store.State.apps.IndexOf(existing);
                if (index < 0) store.State.apps.Add(next); else store.State.apps[index] = next;
            }
            bool ok = SaveWithBackup(backup);
            if (ok) SavedRecordId = id;
            return ok;
        }

        private IEnumerable<string> AppIds()
        {
            List<string> ids = new List<string>();
            for (int i = 0; i < store.State.apps.Count; i++) ids.Add(store.State.apps[i].id);
            return ids;
        }

        private void FocusParam(string key)
        {
            Control control;
            if (paramControls.TryGetValue(key, out control)) control.Focus();
        }

        private bool SaveLocation()
        {
            string name = (locName.Text ?? "").Trim();
            string path = (locPath.Text ?? "").Trim();
            if (name.Length == 0) { SetError("请填写位置名称。"); locName.Focus(); return false; }
            for (int i = 0; i < store.State.locations.Count; i++)
            {
                LocationDefinition other = store.State.locations[i];
                if (!isNew && other.id == recordId) continue;
                if (other.name != null && other.name.Trim().ToLowerInvariant() == name.ToLowerInvariant())
                {
                    SetError("已存在同名下载位置，请换一个名称。");
                    locName.Focus();
                    return false;
                }
            }
            if (path.Length == 0) { SetError("请填写保存路径。"); locPath.Focus(); return false; }
            Roadmap backup = BackupState();
            string id = isNew ? RoadmapEngine.MakeId("location", LocationIds()) : recordId;
            LocationDefinition next = new LocationDefinition();
            next.id = id;
            next.name = name;
            next.path = path;
            next.why = (locWhy.Text ?? "").Trim();
            LocationDefinition existing = RoadmapEngine.FindLocation(store.State, id);
            if (existing == null) store.State.locations.Add(next);
            else
            {
                int index = store.State.locations.IndexOf(existing);
                if (index < 0) store.State.locations.Add(next); else store.State.locations[index] = next;
            }
            return SaveWithBackup(backup);
        }

        private IEnumerable<string> LocationIds()
        {
            List<string> ids = new List<string>();
            for (int i = 0; i < store.State.locations.Count; i++) ids.Add(store.State.locations[i].id);
            return ids;
        }

        private bool SaveRule()
        {
            string name = (ruleName.Text ?? "").Trim();
            string target = (ruleTarget.Text ?? "").Trim();
            if (name.Length == 0) { SetError("请填写规则名称。"); ruleName.Focus(); return false; }
            for (int i = 0; i < store.State.rules.Count; i++)
            {
                RuleDefinition other = store.State.rules[i];
                if (!isNew && other.id == recordId) continue;
                if (other.name != null && other.name.Trim().ToLowerInvariant() == name.ToLowerInvariant())
                {
                    SetError("已存在同名路线规则，请换一个名称。");
                    ruleName.Focus();
                    return false;
                }
            }
            if (target.Length == 0) { SetError("请填写目标路径模板。"); ruleTarget.Focus(); return false; }
            List<string> categories = RoadmapEngine.SplitCategories(ruleCategories.Text);
            RuleDefinition existing = isNew ? null : RoadmapEngine.FindRule(store.State, recordId);
            if (existing != null && existing.categories != null)
            {
                for (int i = 0; i < store.State.apps.Count; i++)
                {
                    AppDefinition app = store.State.apps[i];
                    if (app.ruleId != existing.id) continue;
                    string category = app.parameters != null && app.parameters.ContainsKey("category") ? app.parameters["category"] : "";
                    if (category.Length > 0 && existing.categories.Contains(category) && !categories.Contains(category))
                    {
                        SetError("类别“" + category + "”还有应用在使用，不能从清单里移除。");
                        ruleCategories.Focus();
                        return false;
                    }
                }
            }
            Roadmap backup = BackupState();
            string id = isNew ? RoadmapEngine.MakeId("rule", RuleIds()) : recordId;
            RuleDefinition next = new RuleDefinition();
            next.id = id;
            next.name = name;
            next.targetTemplate = target;
            next.why = (ruleWhy.Text ?? "").Trim();
            next.nextSteps = RoadmapEngine.SplitLines(ruleNext.Text);
            next.categories = categories.Count > 0 ? categories : null;
            if (existing == null) store.State.rules.Add(next);
            else
            {
                int index = store.State.rules.IndexOf(existing);
                if (index < 0) store.State.rules.Add(next); else store.State.rules[index] = next;
            }
            return SaveWithBackup(backup);
        }

        private IEnumerable<string> RuleIds()
        {
            List<string> ids = new List<string>();
            for (int i = 0; i < store.State.rules.Count; i++) ids.Add(store.State.rules[i].id);
            return ids;
        }
    }
}
