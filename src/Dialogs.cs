using System;
using System.Drawing;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    /// <summary>A small, quiet in-app confirmation dialog with Chinese buttons.</summary>
    public class ConfirmDialog : ThemedForm
    {
        private readonly string titleText;
        private readonly string messageText;
        private readonly string confirmText;
        private readonly string cancelText;
        private readonly bool danger;
        private readonly bool showCancel;
        private readonly HitMap hits = new HitMap();
        private string hoverKey = "";
        private string focusKey = "";
        private RectangleF confirmRect;
        private RectangleF cancelRect;
        private RectangleF messageRect;
        private readonly int logicalHeight;

        public ConfirmDialog(string title, string message, string confirmText, string cancelText, bool danger, bool showCancel)
        {
            this.titleText = title;
            this.messageText = message ?? "";
            this.confirmText = confirmText ?? "确定";
            this.cancelText = cancelText ?? "取消";
            this.danger = danger;
            this.showCancel = showCancel;

            int width = 486;
            int textWidth = width - 64;
            int messageHeight;
            using (Graphics g = CreateGraphics())
            {
                messageHeight = Math.Max(26, Draw.WrappedHeight(g, this.messageText, UiFonts.Body, textWidth));
            }
            logicalHeight = 84 + messageHeight + 26 + 40 + 24;
            ClientSize = Ui.Size(width, logicalHeight);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            Font = UiFonts.Body;
            Text = title;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            messageRect = new RectangleF(32f, 80f, textWidth, messageHeight);
            int bottom = logicalHeight - 24 - 40;
            int confirmW = 124;
            if (showCancel)
            {
                cancelRect = new RectangleF(width - 32 - confirmW, bottom, confirmW, 40f);
                confirmRect = new RectangleF(cancelRect.X - 10f - 92f, bottom, 92f, 40f);
            }
            else
            {
                confirmRect = new RectangleF(width - 32 - 112f, bottom, 112f, 40f);
            }
            // Safe default mirrors the original Enter behaviour: destructive
            // confirmations start on Cancel; neutral/info prompts start on the
            // primary action. Tab or Left/Right visibly moves this focus.
            focusKey = (danger && showCancel) ? "cancel" : "confirm";
        }

        protected override void OnThemeChanged()
        {
            BackColor = Palette.Surface;
            ForeColor = Palette.Ink;
            Invalidate();
        }

        public static bool Ask(IWin32Window owner, string title, string message, string confirmText, string cancelText, bool danger)
        {
            using (ConfirmDialog dialog = new ConfirmDialog(title, message, confirmText, cancelText, danger, true))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK;
            }
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            using (ConfirmDialog dialog = new ConfirmDialog(title, message, "知道了", "", false, false))
            {
                dialog.ShowDialog(owner);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            hits.Clear();
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Palette.Surface);
            g.ScaleTransform(Ui.DpiScale, Ui.DpiScale);
            float width = ClientSize.Width / Ui.DpiScale;
            float height = ClientSize.Height / Ui.DpiScale;

            // Settings-style confirmation surface: solid card colour already
            // set on the native rounded window, a quiet tinted icon disc, clear
            // hierarchy, and standard secondary/primary (or destructive) actions.
            RectangleF iconDisc = new RectangleF(32f, 24f, 34f, 34f);
            if (danger)
            {
                Draw.Card(g, iconDisc, 17f, Palette.ErrorSoft, Palette.ErrorLine);
                Draw.IconWarning(g, new RectangleF(iconDisc.X + 9f, iconDisc.Y + 9f, 16f, 16f), Palette.Error, 1.55f);
            }
            else
            {
                Draw.Card(g, iconDisc, 17f, Palette.BrandSoft, Palette.BrandLine);
                Draw.IconInfo(g, new RectangleF(iconDisc.X + 8f, iconDisc.Y + 8f, 18f, 18f), Palette.BrandDark, 1.6f);
            }
            Draw.Label(g, titleText, UiFonts.H2, new RectangleF(78f, 25f, width - 110f, 34f), Palette.Ink, Draw.Single);
            Draw.Label(g, messageText, UiFonts.Body, messageRect, Palette.InkSoft, Draw.Wrap);

            Color confirmFill = danger ? Palette.DangerFill : Palette.Brand;
            Color confirmHover = danger ? Palette.DangerHover : Palette.BrandHover;
            Color confirmColor = hoverKey == "confirm" ? confirmHover : confirmFill;
            Draw.FillRound(g, confirmRect, 4f, confirmColor);
            Draw.Label(g, confirmText, UiFonts.BodyBold, confirmRect, danger ? Palette.OnDanger : Palette.OnBrand, Draw.SingleCenter);
            hits.Add("confirm", confirmRect, Confirm);

            if (showCancel && cancelRect.Width > 0)
            {
                bool cancelHover = hoverKey == "cancel";
                Draw.Card(g, cancelRect, 4f, cancelHover ? Palette.Hover : Palette.Surface, Palette.BorderStrong);
                Draw.Label(g, cancelText, UiFonts.BodyBold, cancelRect, Palette.Ink, Draw.SingleCenter);
                hits.Add("cancel", cancelRect, Cancel);
            }
            hits.DrawFocus(g, focusKey);
        }

        private void Confirm()
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        private void Cancel()
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            HitTarget hit = hits.Find(e.Location);
            string key = hit == null ? "" : hit.Key;
            if (key != hoverKey)
            {
                hoverKey = key;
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
            Invalidate();
            hit.Action();
        }

        private void CycleFocus(int delta)
        {
            if (!showCancel || cancelRect.Width <= 0) { focusKey = "confirm"; Invalidate(); return; }
            focusKey = focusKey == "confirm" ? "cancel" : "confirm";
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            bool shift = (keyData & Keys.Shift) == Keys.Shift;
            if (key == Keys.Escape)
            {
                Cancel();
                return true;
            }
            if (key == Keys.Tab)
            {
                CycleFocus(shift ? -1 : 1);
                return true;
            }
            if (showCancel && (key == Keys.Left || key == Keys.Right))
            {
                focusKey = key == Keys.Left ? "cancel" : "confirm";
                Invalidate();
                return true;
            }
            if (key == Keys.Enter || key == Keys.Space)
            {
                if (focusKey == "cancel" && showCancel) Cancel(); else Confirm();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
