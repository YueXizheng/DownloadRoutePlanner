using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    /// <summary>Small themed dialog for the optional OpenAI-compatible AI provider used by "AI 判断并填入".</summary>
    public class AiSettingsDialog : ThemedForm
    {
        private readonly string dataDirectory;
        private readonly Label titleLabel;
        private readonly Label subtitleLabel;
        private readonly Label endpointLabel;
        private readonly Label modelLabel;
        private readonly Label keyLabel;
        private readonly Label endpointHint;
        private readonly Label modelHint;
        private readonly Label keyHint;
        private readonly Label privacyLabel;
        private readonly Label errorLabel;
        private readonly TextBox endpointBox;
        private readonly TextBox modelBox;
        private readonly TextBox keyBox;
        private readonly FluentInputHost endpointHost;
        private readonly FluentInputHost modelHost;
        private readonly FluentInputHost keyHost;
        private readonly Button saveButton;
        private readonly Button cancelButton;

        public AiSettingsDialog(string dataDirectory)
        {
            this.dataDirectory = String.IsNullOrWhiteSpace(dataDirectory) ? RoadmapStore.DefaultDataDirectory() : dataDirectory;
            AiConnectionSettings current = AiSettingsStore.Resolve(this.dataDirectory);
            Text = "AI 判断设置";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = Ui.Size(640, 566);
            Font = UiFonts.Body;
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            titleLabel = NewLabel("AI 判断设置", UiFonts.PageTitle, Palette.Ink);
            titleLabel.SetBounds(Ui.S(30), Ui.S(16), Ui.S(580), Ui.S(36));
            subtitleLabel = NewLabel("给“AI 判断并填入”配置模型；手动路线规划仍然完全离线可用。", UiFonts.Body, Palette.Muted);
            subtitleLabel.SetBounds(Ui.S(32), Ui.S(52), Ui.S(576), Ui.S(22));
            Controls.Add(titleLabel);
            Controls.Add(subtitleLabel);

            endpointLabel = NewLabel("AI 接口地址（OpenAI 兼容的 base URL）", UiFonts.SmallBold, Palette.InkSoft);
            endpointLabel.SetBounds(Ui.S(32), Ui.S(92), Ui.S(576), Ui.S(20));
            endpointBox = NewInput("AI 接口地址");
            endpointBox.Text = current.Endpoint;
            endpointBox.TextChanged += delegate { ClearError(); };
            endpointHost = new FluentInputHost(endpointBox);
            Ui.SetBounds(endpointHost, 32, 114, 576, 38);
            endpointHint = NewLabel("OpenAI 兼容接口的 base URL，通常以 /v1 结尾；默认值仅为示例，请按你的服务修改。", UiFonts.Small, Palette.Muted);
            endpointHint.SetBounds(Ui.S(32), Ui.S(154), Ui.S(576), Ui.S(20));
            Controls.Add(endpointLabel);
            Controls.Add(endpointHost);
            Controls.Add(endpointHint);

            modelLabel = NewLabel("模型名称", UiFonts.SmallBold, Palette.InkSoft);
            modelLabel.SetBounds(Ui.S(32), Ui.S(186), Ui.S(576), Ui.S(20));
            modelBox = NewInput("AI 模型");
            modelBox.Text = current.Model;
            modelBox.TextChanged += delegate { ClearError(); };
            modelHost = new FluentInputHost(modelBox);
            Ui.SetBounds(modelHost, 32, 208, 576, 38);
            modelHint = NewLabel("默认 gpt-4o-mini 仅作示例；请填写该服务实际提供的对话模型 ID。", UiFonts.Small, Palette.Muted);
            modelHint.SetBounds(Ui.S(32), Ui.S(248), Ui.S(576), Ui.S(20));
            Controls.Add(modelLabel);
            Controls.Add(modelHost);
            Controls.Add(modelHint);

            keyLabel = NewLabel("API Key（留空则保持现有密钥来源）", UiFonts.SmallBold, Palette.InkSoft);
            keyLabel.SetBounds(Ui.S(32), Ui.S(280), Ui.S(576), Ui.S(20));
            keyBox = NewInput("AI API Key");
            keyBox.UseSystemPasswordChar = true;
            keyBox.Text = "";
            keyBox.TextChanged += delegate { ClearError(); };
            keyHost = new FluentInputHost(keyBox);
            Ui.SetBounds(keyHost, 32, 302, 576, 38);
            keyHint = NewLabel("", UiFonts.Small, Palette.Muted);
            keyHint.SetBounds(Ui.S(32), Ui.S(342), Ui.S(576), Ui.S(54));
            string sourceHint;
            if (AiSettingsStore.HasSavedKey(this.dataDirectory))
                sourceHint = "当前使用：本应用加密保存的 API Key。留空保持不变；填写新值会覆盖旧密钥，并用当前 Windows 用户的 DPAPI 加密后保存到路线图数据目录。";
            else if (current.HasKey)
                sourceHint = "当前使用：" + current.KeySource + "。留空可继续复用；填写新 Key 会单独加密保存，不再依赖该来源。";
            else
                sourceHint = "尚未找到可用密钥。请填写 API Key，或在环境变量中设置 DRP_AI_API_KEY / OPENAI_API_KEY 后重新打开本窗口。密钥不会写入路线图，也不会显示给 AI 模型。";
            keyHint.Text = sourceHint;
            Controls.Add(keyLabel);
            Controls.Add(keyHost);
            Controls.Add(keyHint);

            privacyLabel = NewLabel("AI 判断会把你的描述和当前路线规则发送给所配置的模型服务；不会上传本地文件。接口、模型与加密密钥只保存在本机数据目录的 ai-settings.json。", UiFonts.Small, Palette.Muted);
            privacyLabel.SetBounds(Ui.S(32), Ui.S(404), Ui.S(576), Ui.S(46));
            Controls.Add(privacyLabel);

            errorLabel = NewLabel("", UiFonts.SmallBold, Palette.Error);
            errorLabel.SetBounds(Ui.S(32), Ui.S(462), Ui.S(576), Ui.S(24));
            Controls.Add(errorLabel);

            saveButton = MakeButton("保存设置", true);
            saveButton.SetBounds(Ui.S(484), Ui.S(504), Ui.S(124), Ui.S(40));
            cancelButton = MakeButton("取消", false);
            cancelButton.SetBounds(Ui.S(386), Ui.S(504), Ui.S(88), Ui.S(40));
            ApplyRoundedRegion(saveButton, 4f);
            ApplyRoundedRegion(cancelButton, 4f);
            saveButton.Click += SaveClicked;
            cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = saveButton;
            CancelButton = cancelButton;
            Controls.Add(cancelButton);
            Controls.Add(saveButton);

            ApplyTheme();
            Shown += delegate { ApplyTheme(); endpointBox.Focus(); endpointBox.Select(endpointBox.Text.Length, 0); };
        }

        private static Label NewLabel(string text, Font font, Color color)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.UseMnemonic = false;
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Palette.Surface;
            label.TextAlign = ContentAlignment.TopLeft;
            return label;
        }

        private static TextBox NewInput(string accessibleName)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Palette.InputBg;
            box.ForeColor = Palette.Ink;
            box.Font = UiFonts.Input;
            box.AccessibleName = accessibleName;
            return box;
        }

        private static Button MakeButton(string text, bool primary)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = UiFonts.BodyBold;
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
            button.TabStop = true;
            StyleButton(button, primary);
            return button;
        }

        private static void ApplyRoundedRegion(Button button, float logicalRadius)
        {
            if (button == null) return;
            if (button.Region != null) button.Region.Dispose();
            using (GraphicsPath path = Draw.RoundRect(new RectangleF(0, 0, button.Width, button.Height), Ui.S(logicalRadius)))
            {
                button.Region = new Region(path);
            }
        }

        private static void StyleButton(Button button, bool primary)
        {
            if (button == null) return;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Palette.BorderStrong;
            if (primary)
            {
                button.BackColor = Palette.Brand;
                button.ForeColor = Palette.OnBrand;
                button.FlatAppearance.MouseOverBackColor = Palette.BrandHover;
                button.FlatAppearance.MouseDownBackColor = Palette.BrandPressed;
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

        private void ApplyTheme()
        {
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            Color ink = Palette.Ink, inkSoft = Palette.InkSoft, muted = Palette.Muted, error = Palette.Error;
            for (int i = 0; i < Controls.Count; i++)
            {
                Label label = Controls[i] as Label;
                if (label == null) continue;
                label.BackColor = Palette.Surface;
                if (label == titleLabel) label.ForeColor = ink;
                else if (label == errorLabel) label.ForeColor = error;
                else if (label == subtitleLabel || label == endpointHint || label == modelHint || label == keyHint || label == privacyLabel) label.ForeColor = muted;
                else label.ForeColor = inkSoft;
            }
            if (endpointHost != null) endpointHost.RefreshTheme();
            if (modelHost != null) modelHost.RefreshTheme();
            if (keyHost != null) keyHost.RefreshTheme();
            if (endpointBox != null) { endpointBox.BackColor = Palette.InputBg; endpointBox.ForeColor = Palette.Ink; }
            if (modelBox != null) { modelBox.BackColor = Palette.InputBg; modelBox.ForeColor = Palette.Ink; }
            if (keyBox != null) { keyBox.BackColor = Palette.InputBg; keyBox.ForeColor = Palette.Ink; }
            StyleButton(saveButton, true);
            StyleButton(cancelButton, false);
            foreach (Control c in Controls)
            {
                if (c is TextBox || c is FluentInputHost) Win11Chrome.ApplyControlTheme(c);
            }
            Invalidate(true);
        }

        protected override void OnThemeChanged()
        {
            ApplyTheme();
        }

        private void ClearError()
        {
            if (errorLabel != null) errorLabel.Text = "";
        }

        private void SetError(string message)
        {
            errorLabel.Text = message ?? "";
            errorLabel.BringToFront();
        }

        private void SaveClicked(object sender, EventArgs e)
        {
            string endpoint = (endpointBox.Text ?? "").Trim();
            string model = (modelBox.Text ?? "").Trim();
            string newKey = (keyBox.Text ?? "").Trim();
            try
            {
                AiSettingsStore.Save(dataDirectory, endpoint, model, newKey);
            }
            catch (Exception ex)
            {
                SetError("保存失败：" + ex.Message);
                return;
            }
            keyBox.Text = "";
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
