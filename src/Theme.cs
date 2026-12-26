using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DownloadRoutePlanner
{
    /// <summary>Logical-pixel (96 DPI) to device-pixel helpers for crisp HiDPI drawing.</summary>
    public static class Ui
    {
        private static readonly float scale = ComputeScale();

        public static float DpiScale { get { return scale; } }
        public static int Dpi { get { return (int)Math.Round(scale * 96f); } }

        public static float S(float value) { return value * scale; }
        public static int S(int value) { return (int)Math.Round(value * scale); }
        public static Size Size(int width, int height) { return new Size(S(width), S(height)); }
        public static int Logical(int device) { return (int)Math.Round(device / scale); }
        public static float LogicalF(float device) { return device / scale; }
        public static int LogicalCeil(float device) { return (int)Math.Ceiling(device / scale); }
        public static void SetBounds(Control control, int x, int y, int width, int height)
        {
            control.SetBounds(S(x), S(y), Math.Max(1, S(width)), Math.Max(1, S(height)));
        }

        public static Rectangle DeviceRect(RectangleF logical)
        {
            int left = (int)Math.Round(logical.X * scale);
            int top = (int)Math.Round(logical.Y * scale);
            int right = (int)Math.Round(logical.Right * scale);
            int bottom = (int)Math.Round(logical.Bottom * scale);
            return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }

        private static float ComputeScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float dpi = g.DpiX;
                    if (dpi >= 96f && dpi <= 480f) return dpi / 96f;
                }
            }
            catch { }
            return 1f;
        }
    }

    /// <summary>Small color-mixing helpers used to derive accessible accents.</summary>
    internal static class ColorMath
    {
        public static Color Mix(Color a, Color b, float amount)
        {
            if (amount < 0f) amount = 0f;
            if (amount > 1f) amount = 1f;
            return Color.FromArgb(
                a.A + (int)Math.Round((b.A - a.A) * amount),
                a.R + (int)Math.Round((b.R - a.R) * amount),
                a.G + (int)Math.Round((b.G - a.G) * amount),
                a.B + (int)Math.Round((b.B - a.B) * amount));
        }

        public static double Luminance(Color c)
        {
            double r = Linear(c.R / 255.0), g = Linear(c.G / 255.0), b = Linear(c.B / 255.0);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static double Linear(double v)
        {
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        public static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        public static Color EnsureContrast(Color color, Color background, double minimum, Color fallbackMixColor)
        {
            Color result = color;
            for (int i = 0; i < 20 && Contrast(result, background) < minimum; i++)
                result = Mix(result, fallbackMixColor, 0.09f);
            return result;
        }
    }

    /// <summary>
    /// Runtime Fluent palette. It follows Windows light/dark mode and the
    /// user's DWM accent color, and can be replaced live without restarting.
    /// </summary>
    public static class Palette
    {
        public static readonly Color DefaultAccent = Color.FromArgb(0, 103, 192);
        public static readonly Color White = Color.White;

        public static bool IsDark { get; private set; }
        public static Color Bg { get; private set; }
        public static Color BgTop { get; private set; }
        public static Color BgBottom { get; private set; }
        public static Color Surface { get; private set; }
        public static Color SurfaceSoft { get; private set; }
        public static Color SurfaceAlt { get; private set; }
        public static Color InputBg { get; private set; }
        public static Color Border { get; private set; }
        public static Color BorderStrong { get; private set; }
        public static Color RaisedBorder { get; private set; }
        public static Color Ink { get; private set; }
        public static Color InkSoft { get; private set; }
        public static Color Muted { get; private set; }
        public static Color Subtle { get; private set; }
        public static Color Brand { get; private set; }
        public static Color BrandHover { get; private set; }
        public static Color BrandPressed { get; private set; }
        public static Color BrandDark { get; private set; }
        public static Color BrandSoft { get; private set; }
        public static Color BrandSoftHover { get; private set; }
        public static Color BrandLine { get; private set; }
        public static Color BrandBright { get; private set; }
        public static Color OnBrand { get; private set; }
        public static Color Hover { get; private set; }
        public static Color Selection { get; private set; }
        public static Color SelectionHover { get; private set; }
        public static Color AvatarBg { get; private set; }
        public static Color Warn { get; private set; }
        public static Color WarnSoft { get; private set; }
        public static Color WarnLine { get; private set; }
        public static Color Error { get; private set; }
        public static Color ErrorSoft { get; private set; }
        public static Color ErrorLine { get; private set; }
        public static Color DangerFill { get; private set; }
        public static Color DangerHover { get; private set; }
        public static Color DangerPressed { get; private set; }
        public static Color OnDanger { get; private set; }
        public static Color Violet { get; private set; }
        public static Color VioletDark { get; private set; }
        public static Color VioletSoft { get; private set; }
        public static Color VioletLine { get; private set; }
        public static Color TreeCanvas { get; private set; }
        public static Color TreeCanvasBorder { get; private set; }
        public static Color TreeCardBorder { get; private set; }
        public static Color TreeLineStrong { get; private set; }
        public static Color TreeLine { get; private set; }
        public static Color ScrollTrack { get; private set; }
        public static Color ScrollThumb { get; private set; }
        public static Color ShadowSoft { get; private set; }
        public static Color ShadowStrong { get; private set; }
        public static Color AccentStart { get; private set; }
        public static Color AccentEnd { get; private set; }
        public static Color NavHover { get; private set; }
        public static Color NavSelected { get; private set; }
        public static Color CardBorder { get; private set; }
        public static Color FocusOuter { get; private set; }
        public static Color FocusGap { get; private set; }

        // ---- Windows 11 Settings-inspired Fluent material tokens -----------
        // Names are retained for compatibility with the themed controls and
        // preview harness. The material is now opaque and neutral: a quiet
        // Mica-like canvas, solid layer cards, thin dividers and one accent.
        public static Color BackdropTop { get; private set; }
        public static Color BackdropMid { get; private set; }
        public static Color BackdropBottom { get; private set; }
        public static Color BackdropGlowA { get; private set; }
        public static Color BackdropGlowB { get; private set; }
        public static Color BackdropGlowC { get; private set; }
        public static Color GlassTop { get; private set; }
        public static Color GlassBottom { get; private set; }
        public static Color GlassBorder { get; private set; }
        public static Color GlassSoftTop { get; private set; }
        public static Color GlassSoftBottom { get; private set; }
        public static Color GlassSoftBorder { get; private set; }
        public static Color GlassRaisedTop { get; private set; }
        public static Color GlassRaisedBottom { get; private set; }
        public static Color GlassRaisedBorder { get; private set; }
        public static Color GlassInsetTop { get; private set; }
        public static Color GlassInsetBottom { get; private set; }
        public static Color GlassInsetBorder { get; private set; }
        public static Color InsetBlueTop { get; private set; }
        public static Color InsetBlueBottom { get; private set; }
        public static Color InsetBlueBorder { get; private set; }
        public static Color InsetVioletTop { get; private set; }
        public static Color InsetVioletBottom { get; private set; }
        public static Color InsetVioletBorder { get; private set; }
        public static Color GlassHighlight { get; private set; }
        public static Color GlassShadow { get; private set; }
        public static Color GlassHover { get; private set; }
        public static Color GlassPressed { get; private set; }

        static Palette()
        {
            ApplyTheme(false, DefaultAccent);
        }

        internal static void ApplyTheme(bool dark, Color systemAccent)
        {
            IsDark = dark;
            Color raw = systemAccent;

            if (!dark)
            {
                // Windows 11 Settings-inspired light theme: quiet neutral Mica,
                // solid white cards, thin warm-grey strokes, one system accent.
                Bg = Color.FromArgb(243, 243, 243);
                BgTop = Color.FromArgb(243, 243, 243);
                BgBottom = Color.FromArgb(243, 243, 243);
                Surface = Color.FromArgb(255, 255, 255);
                SurfaceSoft = Color.FromArgb(252, 252, 252);
                SurfaceAlt = Color.FromArgb(246, 246, 246);
                InputBg = Color.FromArgb(255, 255, 255);
                Border = Color.FromArgb(230, 230, 230);
                BorderStrong = Color.FromArgb(209, 209, 209);
                CardBorder = Color.FromArgb(229, 229, 229);
                RaisedBorder = Color.FromArgb(229, 229, 229);
                Ink = Color.FromArgb(26, 26, 26);
                InkSoft = Color.FromArgb(51, 51, 51);
                Muted = Color.FromArgb(93, 93, 93);
                Subtle = Color.FromArgb(126, 126, 126);
                Hover = Color.FromArgb(235, 235, 235);
                NavHover = Color.FromArgb(235, 235, 235);
                NavSelected = Color.FromArgb(255, 255, 255);
                AvatarBg = Color.FromArgb(240, 240, 240);
                Warn = Color.FromArgb(157, 93, 0);
                WarnSoft = Color.FromArgb(255, 244, 206);
                WarnLine = Color.FromArgb(240, 213, 140);
                Error = Color.FromArgb(196, 43, 28);
                ErrorSoft = Color.FromArgb(253, 231, 233);
                ErrorLine = Color.FromArgb(240, 174, 174);
                DangerFill = Color.FromArgb(196, 43, 28);
                DangerHover = Color.FromArgb(160, 34, 22);
                DangerPressed = Color.FromArgb(128, 26, 17);
                OnDanger = Color.White;
                ScrollTrack = Color.FromArgb(232, 232, 232);
                ScrollThumb = Color.FromArgb(174, 174, 174);
                ShadowSoft = Color.FromArgb(10, 0, 0, 0);
                ShadowStrong = Color.FromArgb(14, 0, 0, 0);
                FocusOuter = Color.FromArgb(26, 26, 26);
                FocusGap = Color.FromArgb(255, 255, 255);

                BackdropTop = Bg;
                BackdropMid = Bg;
                BackdropBottom = Bg;
                BackdropGlowA = Color.FromArgb(0, 255, 255, 255);
                BackdropGlowB = Color.FromArgb(0, 255, 255, 255);
                BackdropGlowC = Color.FromArgb(0, 255, 255, 255);
                GlassTop = Surface;
                GlassBottom = Surface;
                GlassBorder = CardBorder;
                GlassSoftTop = SurfaceAlt;
                GlassSoftBottom = SurfaceAlt;
                GlassSoftBorder = Border;
                GlassRaisedTop = Surface;
                GlassRaisedBottom = Surface;
                GlassRaisedBorder = CardBorder;
                GlassInsetTop = SurfaceAlt;
                GlassInsetBottom = SurfaceAlt;
                GlassInsetBorder = Border;
                GlassHighlight = Color.FromArgb(0, 255, 255, 255);
                GlassShadow = Color.FromArgb(0, 0, 0, 0);
                GlassHover = Hover;
                GlassPressed = Color.FromArgb(224, 224, 224);
            }
            else
            {
                // Windows 11 Settings-inspired dark theme: charcoal Mica,
                // elevated charcoal cards and a lifted readable system accent.
                Bg = Color.FromArgb(32, 32, 32);
                BgTop = Color.FromArgb(32, 32, 32);
                BgBottom = Color.FromArgb(32, 32, 32);
                Surface = Color.FromArgb(43, 43, 43);
                SurfaceSoft = Color.FromArgb(47, 47, 47);
                SurfaceAlt = Color.FromArgb(50, 50, 50);
                InputBg = Color.FromArgb(45, 45, 45);
                Border = Color.FromArgb(58, 58, 58);
                BorderStrong = Color.FromArgb(90, 90, 90);
                CardBorder = Color.FromArgb(58, 58, 58);
                RaisedBorder = Color.FromArgb(58, 58, 58);
                Ink = Color.FromArgb(255, 255, 255);
                InkSoft = Color.FromArgb(230, 230, 230);
                Muted = Color.FromArgb(197, 197, 197);
                Subtle = Color.FromArgb(154, 154, 154);
                Hover = Color.FromArgb(52, 52, 52);
                NavHover = Color.FromArgb(52, 52, 52);
                NavSelected = Color.FromArgb(55, 55, 55);
                AvatarBg = Color.FromArgb(56, 56, 56);
                Warn = Color.FromArgb(255, 216, 102);
                WarnSoft = Color.FromArgb(66, 54, 30);
                WarnLine = Color.FromArgb(125, 104, 56);
                Error = Color.FromArgb(255, 153, 164);
                ErrorSoft = Color.FromArgb(75, 42, 48);
                ErrorLine = Color.FromArgb(130, 70, 80);
                DangerFill = Color.FromArgb(214, 64, 74);
                DangerHover = Color.FromArgb(188, 50, 62);
                DangerPressed = Color.FromArgb(150, 40, 50);
                OnDanger = Color.White;
                ScrollTrack = Color.FromArgb(50, 50, 50);
                ScrollThumb = Color.FromArgb(122, 122, 122);
                ShadowSoft = Color.FromArgb(20, 0, 0, 0);
                ShadowStrong = Color.FromArgb(28, 0, 0, 0);
                FocusOuter = Color.FromArgb(255, 255, 255);
                FocusGap = Color.FromArgb(32, 32, 32);

                BackdropTop = Bg;
                BackdropMid = Bg;
                BackdropBottom = Bg;
                BackdropGlowA = Color.FromArgb(0, 255, 255, 255);
                BackdropGlowB = Color.FromArgb(0, 255, 255, 255);
                BackdropGlowC = Color.FromArgb(0, 255, 255, 255);
                GlassTop = Surface;
                GlassBottom = Surface;
                GlassBorder = CardBorder;
                GlassSoftTop = SurfaceAlt;
                GlassSoftBottom = SurfaceAlt;
                GlassSoftBorder = Border;
                GlassRaisedTop = Surface;
                GlassRaisedBottom = Surface;
                GlassRaisedBorder = CardBorder;
                GlassInsetTop = SurfaceAlt;
                GlassInsetBottom = SurfaceAlt;
                GlassInsetBorder = Border;
                GlassHighlight = Color.FromArgb(0, 255, 255, 255);
                GlassShadow = Color.FromArgb(0, 0, 0, 0);
                GlassHover = Hover;
                GlassPressed = Color.FromArgb(64, 64, 64);
            }

            Color onAccent = ColorMath.Contrast(raw, Color.White) >= ColorMath.Contrast(raw, Color.Black) ? Color.White : Color.Black;
            Color fill = raw;
            if (dark)
            {
                // Lift very dark accents until they remain visible on a dark surface,
                // while keeping button text readable.
                for (int i = 0; i < 16 && ColorMath.Contrast(fill, Surface) < 2.1 && ColorMath.Contrast(fill, onAccent) >= 4.5; i++)
                    fill = ColorMath.Mix(fill, Color.White, 0.07f);
                if (ColorMath.Contrast(fill, onAccent) < 4.5)
                {
                    onAccent = Color.White;
                    for (int i = 0; i < 20 && ColorMath.Contrast(fill, onAccent) < 4.5; i++)
                        fill = ColorMath.Mix(fill, Color.Black, 0.08f);
                }
            }
            else
            {
                // Pale accents still need a visible fill boundary on white.
                for (int i = 0; i < 16 && ColorMath.Contrast(fill, Surface) < 1.75; i++)
                    fill = ColorMath.Mix(fill, Color.Black, 0.07f);
            }
            OnBrand = onAccent;
            Brand = fill;
            BrandHover = onAccent == Color.White ? ColorMath.Mix(fill, Color.Black, 0.12f) : ColorMath.Mix(fill, Color.White, 0.12f);
            BrandPressed = onAccent == Color.White ? ColorMath.Mix(fill, Color.Black, 0.22f) : ColorMath.Mix(fill, Color.Black, 0.12f);
            Color ink = ColorMath.EnsureContrast(dark ? ColorMath.Mix(raw, Color.White, 0.46f) : raw, Surface, 4.5, dark ? Color.White : Color.Black);
            BrandDark = ink;
            BrandBright = ColorMath.Mix(raw, Color.White, dark ? 0.36f : 0.20f);
            BrandSoft = dark ? ColorMath.Mix(raw, Surface, 0.78f) : ColorMath.Mix(raw, Color.White, 0.88f);
            BrandSoftHover = dark ? ColorMath.Mix(raw, Surface, 0.69f) : ColorMath.Mix(raw, Color.White, 0.81f);
            BrandLine = dark ? ColorMath.Mix(raw, Surface, 0.38f) : ColorMath.Mix(raw, Color.White, 0.58f);
            Selection = NavSelected;
            SelectionHover = NavHover;
            AccentStart = BrandBright;
            AccentEnd = Brand;
            // Route structure uses the same single accent as controls. The
            // target/landing tint is an accessible derivative, not a second hue.
            Violet = dark ? ColorMath.Mix(raw, Color.White, 0.22f) : raw;
            VioletDark = BrandDark;
            VioletSoft = BrandSoft;
            VioletLine = BrandLine;
            InsetBlueTop = BrandSoft;
            InsetBlueBottom = BrandSoft;
            InsetBlueBorder = BrandLine;
            InsetVioletTop = BrandSoft;
            InsetVioletBottom = BrandSoft;
            InsetVioletBorder = BrandLine;
            TreeCanvas = Surface;
            TreeLineStrong = dark ? ColorMath.Mix(raw, Color.White, 0.22f) : raw;
            TreeLine = ColorMath.Mix(TreeLineStrong, Surface, dark ? 0.38f : 0.28f);
            TreeCanvasBorder = Border;
            TreeCardBorder = CardBorder;
        }
    }

    /// <summary>
    /// Reads Windows' app theme and DWM accent color, hooks system preference
    /// notifications and updates every open form live.
    /// </summary>
    public static class ThemeManager
    {
        private static bool initialized;
        private static bool hooksInstalled;
        private static bool hasOverride;
        public static bool IsDark { get; private set; }
        public static Color SystemAccent { get; private set; }
        public static bool HasOverride { get { return hasOverride; } }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            InstallHooks();
            if (!hasOverride) LoadFromSystem(true);
        }

        public static void RefreshFromSystem()
        {
            if (hasOverride) return;
            LoadFromSystem(false);
        }

        /// <summary>Used by the preview harness and tests to force deterministic themes.</summary>
        public static void ApplyPreviewTheme(bool dark, Color accent)
        {
            initialized = true;
            hasOverride = true;
            IsDark = dark;
            SystemAccent = accent;
            Palette.ApplyTheme(dark, accent);
            RefreshOpenForms();
        }

        public static void UseSystemTheme()
        {
            hasOverride = false;
            initialized = true;
            InstallHooks();
            LoadFromSystem(true);
        }

        private static void LoadFromSystem(bool force)
        {
            bool dark = ReadSystemDark();
            Color accent = ReadSystemAccent();
            if (!force && dark == IsDark && accent.ToArgb() == SystemAccent.ToArgb()) return;
            IsDark = dark;
            SystemAccent = accent;
            Palette.ApplyTheme(dark, accent);
            RefreshOpenForms();
        }

        private static void RefreshOpenForms()
        {
            List<Form> forms = new List<Form>();
            try
            {
                foreach (Form form in Application.OpenForms) forms.Add(form);
            }
            catch { }
            for (int i = 0; i < forms.Count; i++)
            {
                ThemedForm themed = forms[i] as ThemedForm;
                if (themed != null && !themed.IsDisposed) themed.RefreshTheme();
            }
        }

        private static bool ReadSystemDark()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", null);
                if (value is int) return ((int)value) == 0;
            }
            catch { }
            return false;
        }

        private static Color ReadSystemAccent()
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

        private static void InstallHooks()
        {
            if (hooksInstalled) return;
            hooksInstalled = true;
            try
            {
                SystemEvents.UserPreferenceChanged += delegate(object sender, UserPreferenceChangedEventArgs e)
                {
                    if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color ||
                        e.Category == UserPreferenceCategory.Desktop || e.Category == UserPreferenceCategory.VisualStyle)
                        RefreshFromSystem();
                };
                SystemEvents.DisplaySettingsChanged += delegate { RefreshFromSystem(); };
            }
            catch { }
        }

        internal static void OnFormCreated(Form form)
        {
            EnsureInitialized();
            Win11Chrome.ApplyNow(form);
        }

        internal static void OnFormDisposed(Form form)
        {
            Win11Chrome.Release(form);
        }
    }

    public static class UiFonts
    {
        // Windows 11 Settings-like hierarchy: one generous page heading,
        // compact card titles and 13px body copy. Native WinForms dialogs use
        // the slightly smaller PageTitle so they remain comfortable at 650px.
        public static readonly Font Title = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Display = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font PageTitle = new Font("Microsoft YaHei UI", 18f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Hero = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H2 = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H3 = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Body = new Font("Microsoft YaHei UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font BodyBold = new Font("Microsoft YaHei UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Small = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font SmallBold = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Tiny = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font TinyBold = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Mono = new Font("Consolas", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font MonoBold = new Font("Consolas", 9.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Number = new Font("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Chip = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Input = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font TreeTitle = new Font("Microsoft YaHei UI", 11.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font TreeNode = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
    }

    public static class Draw
    {
        [ThreadStatic]
        private static RectangleF? activeClip;

        public const TextFormatFlags Single = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags SingleCenter = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags SingleRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags Wrap = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        public const TextFormatFlags WrapCenter = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        public const TextFormatFlags PathLine = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags SinglePlain = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        /// <summary>Legacy flat wash kept for any caller that wants an opaque base.</summary>
        public static void Backdrop(Graphics g, RectangleF bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new RectangleF(bounds.X, bounds.Y, Math.Max(1f, bounds.Width), Math.Max(1f, bounds.Height)),
                Palette.BgTop, Palette.BgBottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(brush, bounds);
            }
        }

        /// <summary>
        /// Quiet neutral Settings-style canvas. The legacy name is kept as a
        /// compatibility entry point for themed forms; no wallpaper, system
        /// bitmap, acrylic blur or synthetic highlights are used.
        /// </summary>
        public static void AcrylicBackdrop(Graphics g, RectangleF bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (SolidBrush canvas = new SolidBrush(Palette.Bg))
                g.FillRectangle(canvas, bounds);
        }

        private static void RadialGlow(Graphics g, RectangleF ellipse, Color center)
        {
            if (ellipse.Width <= 1f || ellipse.Height <= 1f || center.A <= 0) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(ellipse);
                using (PathGradientBrush glow = new PathGradientBrush(path))
                {
                    glow.CenterColor = center;
                    Color edge = Color.FromArgb(0, center.R, center.G, center.B);
                    Color[] surround = new Color[path.PointCount];
                    for (int i = 0; i < surround.Length; i++) surround[i] = edge;
                    glow.SurroundColors = surround;
                    glow.CenterPoint = new PointF(ellipse.X + ellipse.Width * 0.5f, ellipse.Y + ellipse.Height * 0.5f);
                    glow.FocusScales = new PointF(0.12f, 0.12f);
                    g.FillPath(glow, path);
                }
            }
        }

        /// <summary>Flat, border-defined surface (kept as a shared drawing primitive).</summary>
        public static void Glass(Graphics g, RectangleF rect, float radius, Color top, Color bottom, Color border, bool shadow)
        {
            if (rect.Width <= 0f || rect.Height <= 0f) return;
            FillRound(g, rect, radius, top);
            if (border.A > 0) StrokeRound(g, rect, radius, border, 1f);
        }

        /// <summary>Solid layer card used for grouped content and dialogs.</summary>
        public static void GlassPanel(Graphics g, RectangleF rect, float radius)
        {
            Card(g, rect, radius, Palette.Surface, Palette.CardBorder);
        }

        /// <summary>Quiet secondary surface for group headers and tabs.</summary>
        public static void GlassSoft(Graphics g, RectangleF rect, float radius)
        {
            Card(g, rect, radius, Palette.SurfaceAlt, Palette.Border);
        }

        /// <summary>Raised white/charcoal card for route nodes and leaf rows.</summary>
        public static void GlassRaised(Graphics g, RectangleF rect, float radius)
        {
            Card(g, rect, radius, Palette.Surface, Palette.CardBorder);
        }

        /// <summary>Small neutral inset for path fields and nested rows.</summary>
        public static void GlassInset(Graphics g, RectangleF rect, float radius)
        {
            Card(g, rect, radius, Palette.SurfaceAlt, Palette.Border);
        }

        /// <summary>Subtle accent-tinted inset reserved for landing/active information.</summary>
        public static void GlassAccentInset(Graphics g, RectangleF rect, float radius, bool violet)
        {
            Color fill = violet ? Palette.BrandSoft : Palette.BrandSoft;
            Color border = violet ? Palette.BrandLine : Palette.BrandLine;
            Card(g, rect, radius, fill, border);
        }

        public static int LineHeight(Font font)
        {
            int raw = TextRenderer.MeasureText("Ag", font, new Size(1000, 1000),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            return Math.Max(12, (int)Math.Ceiling(raw / Ui.DpiScale));
        }

        public static int TextWidth(string text, Font font)
        {
            if (String.IsNullOrEmpty(text)) return 0;
            int raw = TextRenderer.MeasureText(text, font, new Size(100000, 1000),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            return (int)Math.Ceiling(raw / Ui.DpiScale);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void FillGradientRound(Graphics g, RectangleF rect, float radius, Color from, Color to, float angle)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            using (GraphicsPath path = RoundRect(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, from, to, angle))
            {
                g.FillPath(brush, path);
            }
        }

        public static void StrokeRound(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Inset;
                g.DrawPath(pen, path);
            }
        }

        /// <summary>
        /// Two-tone focus indicator for custom-painted controls. It is only
        /// drawn for keyboard focus, so mouse hover keeps its lighter Fluent
        /// state while Tab users can always see where Enter/Space will act.
        /// </summary>
        public static void FocusRing(Graphics g, RectangleF rect, float radius)
        {
            if (rect.Width <= 0f || rect.Height <= 0f) return;
            RectangleF outer = RectangleF.Inflate(rect, 2.5f, 2.5f);
            StrokeRound(g, outer, radius + 2.5f, Palette.FocusOuter, 2f);
            StrokeRound(g, RectangleF.Inflate(rect, 0.75f, 0.75f), radius + 0.75f, Palette.FocusGap, 1f);
        }

        /// <summary>Settings-style page card: radius 8, solid fill, hairline border.</summary>
        public static void SurfaceCard(Graphics g, RectangleF rect, float radius)
        {
            Card(g, rect, radius, Palette.Surface, Palette.CardBorder);
        }

        public static void Card(Graphics g, RectangleF rect, float radius, Color fill, Color border)
        {
            FillRound(g, rect, radius, fill);
            StrokeRound(g, rect, radius, border, 1f);
        }

        /// <summary>A layered surface with the faint, soft elevation Win11 cards use.</summary>
        public static void ElevatedCard(Graphics g, RectangleF rect, float radius, Color fill, Color border)
        {
            FillRound(g, new RectangleF(rect.X, rect.Y + 3f, rect.Width, rect.Height), radius, Palette.ShadowSoft);
            FillRound(g, new RectangleF(rect.X, rect.Y + 1.5f, rect.Width, rect.Height), radius, Palette.ShadowStrong);
            Card(g, rect, radius, fill, border);
        }

        public static Size Measure(string text, Font font, int width, TextFormatFlags flags)
        {
            if (text == null) text = "";
            Size raw = TextRenderer.MeasureText(text, font, new Size(Math.Max(1, Ui.S(width)), Int32.MaxValue), flags);
            return new Size((int)Math.Ceiling(raw.Width / Ui.DpiScale), (int)Math.Ceiling(raw.Height / Ui.DpiScale));
        }

        public static int WrappedHeight(Graphics g, string text, Font font, int width)
        {
            if (String.IsNullOrEmpty(text)) return 0;
            return Measure(text, font, width, Wrap).Height;
        }

        public static void Label(Graphics g, string text, Font font, RectangleF rect, Color color, TextFormatFlags flags)
        {
            RectangleF visible = rect;
            if (activeClip.HasValue)
            {
                visible = RectangleF.Intersect(rect, activeClip.Value);
                if (visible.Width <= 0.5f || visible.Height <= 0.5f) return;
            }
            TextRenderer.DrawText(g, text ?? "", font, Ui.DeviceRect(visible), color, flags);
        }

        /// <summary>
        /// TextRenderer draws through GDI and ignores a GDI+ clip, so labels
        /// are intersected with this rectangle while a scrolling/list region is
        /// being painted. Shapes still use the GDI+ clip for rounded corners.
        /// </summary>
        public static RectangleF? PushLabelClip(RectangleF clip)
        {
            RectangleF? previous = activeClip;
            activeClip = previous.HasValue ? RectangleF.Intersect(previous.Value, clip) : clip;
            return previous;
        }

        public static void PopLabelClip(RectangleF? previous)
        {
            activeClip = previous;
        }

        public static void DrawChip(Graphics g, string text, ref float x, float y, Color fill, Color border, Color textColor)
        {
            int textWidth = TextWidth(text, UiFonts.Chip);
            float width = textWidth + 16f;
            RectangleF rect = new RectangleF(x, y, width, 22f);
            FillRound(g, rect, 4f, fill);
            if (!border.IsEmpty) StrokeRound(g, rect, 4f, border, 1f);
            Label(g, text, UiFonts.Chip, new RectangleF(x + 8f, y, width - 16f, 22f), textColor, Single);
            x += width + 6f;
        }

        public static void DrawBrandMark(Graphics g, RectangleF rect)
        {
            float radius = rect.Width * 0.23f;
            using (GraphicsPath shape = RoundRect(rect, radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, Palette.BrandBright, Palette.Brand, 55f))
            {
                g.FillPath(brush, shape);
            }
            float x = rect.X, y = rect.Y, w = rect.Width;
            // A white branching glyph: one root on the left, two paths to the right.
            using (Pen branch = new Pen(Palette.OnBrand, Math.Max(2f, w * 0.078f)))
            {
                branch.StartCap = LineCap.Round;
                branch.EndCap = LineCap.Round;
                using (GraphicsPath top = new GraphicsPath())
                using (GraphicsPath bottom = new GraphicsPath())
                {
                    top.AddBezier(x + w * 0.28f, y + w * 0.5f,
                                  x + w * 0.5f, y + w * 0.5f,
                                  x + w * 0.5f, y + w * 0.285f,
                                  x + w * 0.71f, y + w * 0.285f);
                    bottom.AddBezier(x + w * 0.28f, y + w * 0.5f,
                                     x + w * 0.5f, y + w * 0.5f,
                                     x + w * 0.5f, y + w * 0.715f,
                                     x + w * 0.71f, y + w * 0.715f);
                    g.DrawPath(branch, top);
                    g.DrawPath(branch, bottom);
                }
            }
            using (SolidBrush white = new SolidBrush(Palette.OnBrand))
            {
                float r = w * 0.085f;
                g.FillEllipse(white, x + w * 0.28f - r, y + w * 0.5f - r, r * 2f, r * 2f);
                float leaf = w * 0.072f;
                g.FillEllipse(white, x + w * 0.72f - leaf, y + w * 0.285f - leaf, leaf * 2f, leaf * 2f);
                g.FillEllipse(white, x + w * 0.72f - leaf, y + w * 0.715f - leaf, leaf * 2f, leaf * 2f);
            }
        }

        public static void IconBranch(Graphics g, RectangleF r, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                g.DrawLine(pen, x + w * 0.22f, y + h * 0.5f, x + w * 0.45f, y + h * 0.5f);
                g.DrawLine(pen, x + w * 0.45f, y + h * 0.24f, x + w * 0.45f, y + h * 0.76f);
                g.DrawLine(pen, x + w * 0.45f, y + h * 0.24f, x + w * 0.76f, y + h * 0.24f);
                g.DrawLine(pen, x + w * 0.45f, y + h * 0.76f, x + w * 0.76f, y + h * 0.76f);
            }
            using (SolidBrush b = new SolidBrush(color))
            {
                float d = Math.Max(3.2f, width * 2.6f);
                g.FillEllipse(b, r.X + r.Width * 0.22f - d / 2f, r.Y + r.Height * 0.5f - d / 2f, d, d);
                g.FillEllipse(b, r.X + r.Width * 0.76f - d / 2f, r.Y + r.Height * 0.24f - d / 2f, d, d);
                g.FillEllipse(b, r.X + r.Width * 0.76f - d / 2f, r.Y + r.Height * 0.76f - d / 2f, d, d);
            }
        }

        public static void IconWarning(Graphics g, RectangleF r, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(x + w * 0.5f, y + h * 0.12f),
                    new PointF(x + w * 0.95f, y + h * 0.86f),
                    new PointF(x + w * 0.05f, y + h * 0.86f),
                    new PointF(x + w * 0.5f, y + h * 0.12f)
                });
                g.DrawLine(pen, x + w * 0.5f, y + h * 0.39f, x + w * 0.5f, y + h * 0.6f);
                using (SolidBrush b = new SolidBrush(color)) g.FillEllipse(b, x + w * 0.5f - 1.1f, y + h * 0.7f - 1.1f, 2.2f, 2.2f);
            }
        }

        public static void IconSearch(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float d = r.Width * 0.62f;
                g.DrawEllipse(pen, r.X + r.Width * 0.08f, r.Y + r.Height * 0.08f, d, d);
                g.DrawLine(pen, r.X + r.Width * 0.63f, r.Y + r.Height * 0.63f, r.X + r.Width * 0.93f, r.Y + r.Height * 0.93f);
            }
        }

        public static void IconClose(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, r.X + r.Width * 0.2f, r.Y + r.Height * 0.2f, r.X + r.Width * 0.8f, r.Y + r.Height * 0.8f);
                g.DrawLine(pen, r.X + r.Width * 0.8f, r.Y + r.Height * 0.2f, r.X + r.Width * 0.2f, r.Y + r.Height * 0.8f);
            }
        }

        public static void IconPlus(Graphics g, RectangleF r, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, r.X + r.Width * 0.5f, r.Y + r.Height * 0.18f, r.X + r.Width * 0.5f, r.Y + r.Height * 0.82f);
                g.DrawLine(pen, r.X + r.Width * 0.18f, r.Y + r.Height * 0.5f, r.X + r.Width * 0.82f, r.Y + r.Height * 0.5f);
            }
        }

        public static void IconPencil(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                PointF[] pts = new PointF[]
                {
                    new PointF(r.X + r.Width * 0.19f, r.Y + r.Height * 0.79f),
                    new PointF(r.X + r.Width * 0.25f, r.Y + r.Height * 0.57f),
                    new PointF(r.X + r.Width * 0.68f, r.Y + r.Height * 0.15f),
                    new PointF(r.X + r.Width * 0.86f, r.Y + r.Height * 0.34f),
                    new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.76f),
                    new PointF(r.X + r.Width * 0.19f, r.Y + r.Height * 0.79f)
                };
                g.DrawLines(pen, pts);
                g.DrawLine(pen, r.X + r.Width * 0.6f, r.Y + r.Height * 0.24f, r.X + r.Width * 0.77f, r.Y + r.Height * 0.42f);
            }
        }

        public static void IconFolder(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                PointF[] pts = new PointF[]
                {
                    new PointF(x + w * 0.1f, y + h * 0.83f),
                    new PointF(x + w * 0.1f, y + h * 0.26f),
                    new PointF(x + w * 0.42f, y + h * 0.26f),
                    new PointF(x + w * 0.53f, y + h * 0.42f),
                    new PointF(x + w * 0.9f, y + h * 0.42f),
                    new PointF(x + w * 0.9f, y + h * 0.83f),
                    new PointF(x + w * 0.1f, y + h * 0.83f)
                };
                g.DrawLines(pen, pts);
            }
        }

        public static void IconTarget(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width * 0.5f, cy = r.Y + r.Height * 0.5f;
                float rr = r.Width * 0.24f;
                g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2f, rr * 2f);
                using (SolidBrush brush = new SolidBrush(color))
                    g.FillEllipse(brush, cx - 2.1f, cy - 2.1f, 4.2f, 4.2f);
            }
        }

        public static void IconCheck(Graphics g, RectangleF r, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(r.X + r.Width * 0.16f, r.Y + r.Height * 0.54f),
                    new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.78f),
                    new PointF(r.X + r.Width * 0.85f, r.Y + r.Height * 0.25f)
                });
            }
        }

        public static void IconChevron(Graphics g, RectangleF r, Color color, bool right)
        {
            using (Pen pen = new Pen(color, 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (right)
                {
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(r.X + r.Width * 0.36f, r.Y + r.Height * 0.23f),
                        new PointF(r.X + r.Width * 0.64f, r.Y + r.Height * 0.5f),
                        new PointF(r.X + r.Width * 0.36f, r.Y + r.Height * 0.77f)
                    });
                }
                else
                {
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(r.X + r.Width * 0.64f, r.Y + r.Height * 0.23f),
                        new PointF(r.X + r.Width * 0.36f, r.Y + r.Height * 0.5f),
                        new PointF(r.X + r.Width * 0.64f, r.Y + r.Height * 0.77f)
                    });
                }
            }
        }

        public static void IconChevronDown(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.36f),
                    new PointF(r.X + r.Width * 0.5f, r.Y + r.Height * 0.64f),
                    new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.36f)
                });
            }
        }

        public static void IconInfo(Graphics g, RectangleF r, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width * 0.5f, cy = r.Y + r.Height * 0.5f;
                g.DrawEllipse(pen, r.X + r.Width * 0.12f, r.Y + r.Height * 0.12f, r.Width * 0.76f, r.Height * 0.76f);
                g.DrawLine(pen, cx, r.Y + r.Height * 0.45f, cx, r.Y + r.Height * 0.7f);
                using (SolidBrush b = new SolidBrush(color)) g.FillEllipse(b, cx - 1f, r.Y + r.Height * 0.29f, 2f, 2f);
            }
        }

        public static void IconTrash(Graphics g, RectangleF r, Color color)
        {
            using (Pen pen = new Pen(color, 1.45f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                g.DrawLine(pen, x + w * 0.17f, y + h * 0.28f, x + w * 0.83f, y + h * 0.28f);
                g.DrawLine(pen, x + w * 0.4f, y + h * 0.17f, x + w * 0.6f, y + h * 0.17f);
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(x + w * 0.27f, y + h * 0.28f),
                    new PointF(x + w * 0.32f, y + h * 0.84f),
                    new PointF(x + w * 0.68f, y + h * 0.84f),
                    new PointF(x + w * 0.73f, y + h * 0.28f)
                });
                g.DrawLine(pen, x + w * 0.43f, y + h * 0.44f, x + w * 0.45f, y + h * 0.68f);
                g.DrawLine(pen, x + w * 0.58f, y + h * 0.44f, x + w * 0.56f, y + h * 0.68f);
            }
        }

        public static string Initial(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return "?";
            string trimmed = name.Trim();
            return trimmed.Substring(0, 1).ToUpperInvariant();
        }

        private static Color FromHsl(double h, double s, double l)
        {
            h = ((h % 360d) + 360d) % 360d / 360d;
            s = Math.Max(0d, Math.Min(1d, s));
            l = Math.Max(0d, Math.Min(1d, l));
            if (s <= 0d) { int g = (int)Math.Round(l * 255d); return Color.FromArgb(g, g, g); }
            double q = l < 0.5d ? l * (1d + s) : l + s - l * s;
            double p = 2d * l - q;
            return Color.FromArgb(
                (int)Math.Round(HueToRgb(p, q, h + 1d / 3d) * 255d),
                (int)Math.Round(HueToRgb(p, q, h) * 255d),
                (int)Math.Round(HueToRgb(p, q, h - 1d / 3d) * 255d));
        }

        private static double HueToRgb(double p, double q, double t)
        {
            if (t < 0d) t += 1d;
            if (t > 1d) t -= 1d;
            if (t < 1d / 6d) return p + (q - p) * 6d * t;
            if (t < 0.5d) return q;
            if (t < 2d / 3d) return p + (q - p) * (2d / 3d - t) * 6d;
            return p;
        }

        /// <summary>
        /// Colourful rounded desktop-icon tile for an application. The hue is
        /// derived deterministically from the name so every app keeps its own
        /// colour across runs, like desktop shortcuts arranged in a grid.
        /// </summary>
        public static void AppGlyph(Graphics g, RectangleF rect, string name, Font font)
        {
            if (rect.Width <= 0f || rect.Height <= 0f) return;
            string key = name ?? "";
            uint hash = 2166136261u;
            for (int i = 0; i < key.Length; i++)
            {
                hash ^= key[i];
                hash *= 16777619u;
            }
            int hue = (int)((hash >> 3) % 360u);
            bool dark = Palette.IsDark;
            Color baseColor = FromHsl(hue, dark ? 0.62d : 0.58d, dark ? 0.48d : 0.46d);
            for (int i = 0; i < 16 && ColorMath.Contrast(baseColor, Color.White) < 4.4; i++)
                baseColor = ColorMath.Mix(baseColor, Color.Black, 0.08f);
            Color top = ColorMath.Mix(baseColor, Color.White, dark ? 0.16f : 0.12f);
            Color bottom = ColorMath.Mix(baseColor, Color.Black, 0.12f);
            float radius = rect.Width * 0.28f;
            FillGradientRound(g, rect, radius, top, bottom, 90f);
            StrokeRound(g, new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), radius,
                Color.FromArgb(dark ? 52 : 46, 255, 255, 255), 1f);
            Label(g, Initial(name), font, new RectangleF(rect.X, rect.Y - 0.5f, rect.Width, rect.Height), Color.White, SingleCenter);
        }
    }

    public class HitTarget
    {
        public string Key;
        public RectangleF Rect;
        public Action Action;
        public HitTarget(string key, RectangleF rect, Action action)
        {
            Key = key;
            Rect = rect;
            Action = action;
        }
    }

    /// <summary>Small reusable hit-region list for custom drawn screens.</summary>
    public class HitMap
    {
        private readonly System.Collections.Generic.List<HitTarget> targets = new System.Collections.Generic.List<HitTarget>();

        public void Clear() { targets.Clear(); }

        public void Add(string key, RectangleF rect, Action action)
        {
            targets.Add(new HitTarget(key, rect, action));
        }

        public HitTarget Find(PointF point)
        {
            PointF logical = new PointF(point.X / Ui.DpiScale, point.Y / Ui.DpiScale);
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                if (targets[i].Rect.Contains(logical)) return targets[i];
            }
            return null;
        }

        public HitTarget FindByKey(string key)
        {
            if (String.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].Key == key && targets[i].Action != null) return targets[i];
            return null;
        }

        public List<string> Keys()
        {
            List<string> keys = new List<string>();
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].Action != null && !keys.Contains(targets[i].Key)) keys.Add(targets[i].Key);
            return keys;
        }

        public bool Invoke(string key)
        {
            HitTarget target = FindByKey(key);
            if (target == null) return false;
            target.Action();
            return true;
        }

        public RectangleF? RectForKey(string key)
        {
            HitTarget target = FindByKey(key);
            return target == null ? (RectangleF?)null : target.Rect;
        }

        public void DrawFocus(Graphics g, string key)
        {
            RectangleF? rect = RectForKey(key);
            if (!rect.HasValue) return;
            Draw.FocusRing(g, rect.Value, 5f);
        }
    }

    /// <summary>Base form that keeps native title bars and painted surfaces in sync with the system theme.</summary>
    public class ThemedForm : Form
    {
        public ThemedForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            ThemeManager.EnsureInitialized();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win11Chrome.ApplyNow(this);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x001A || m.Msg == 0x0320 || m.Msg == 0x031E)
                ThemeManager.RefreshFromSystem();
            base.WndProc(ref m);
        }

        public void RefreshTheme()
        {
            Win11Chrome.ApplyNow(this);
            OnThemeChanged();
            Invalidate(true);
        }

        protected virtual void OnThemeChanged()
        {
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ThemeManager.OnFormDisposed(this);
            base.Dispose(disposing);
        }
    }

    /// <summary>Windows 11 chrome: rounded corners, immersive dark title bar and caption colors.</summary>
    public static class Win11Chrome
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        private static int ColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        public static void ApplyNow(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                IntPtr hwnd = form.Handle;
                int preference = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref preference, sizeof(int));
                int dark = ThemeManager.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
                int caption = ColorRef(Palette.BgTop);
                int text = ColorRef(Palette.Ink);
                int border = ColorRef(Palette.Border);
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
                DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));
            }
            catch { }
        }

        internal static void Release(Form form) { }

        public static void ApplyControlTheme(Control control)
        {
            if (control == null || !control.IsHandleCreated) return;
            try
            {
                string theme;
                if (control is ComboBox) theme = ThemeManager.IsDark ? "DarkMode_CFD" : "CFD";
                else theme = ThemeManager.IsDark ? "DarkMode_Explorer" : "Explorer";
                SetWindowTheme(control.Handle, theme, null);
                control.Invalidate();
            }
            catch { }
        }
    }

    /// <summary>
    /// Rounded Fluent input frame around a real WinForms TextBox or ComboBox.
    /// The child keeps its native behaviour and accessible name for tests and
    /// assistive tools; only the chrome is drawn by this host panel.
    /// </summary>
    public class FluentInputHost : Panel
    {
        private readonly Control child;

        public FluentInputHost(Control child)
        {
            this.child = child;
            DoubleBuffered = true;
            TabStop = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Controls.Add(child);
            RefreshTheme();
            child.GotFocus += delegate { Invalidate(); };
            child.LostFocus += delegate
            {
                try { BeginInvoke((Action)Invalidate); }
                catch { Invalidate(); }
            };
            child.TextChanged += delegate { Invalidate(); };
        }

        public void RefreshTheme()
        {
            BackColor = Palette.Surface;
            TextBox text = child as TextBox;
            if (text != null)
            {
                text.BackColor = Palette.InputBg;
                text.ForeColor = Palette.Ink;
            }
            ComboBox combo = child as ComboBox;
            if (combo != null)
            {
                combo.BackColor = Palette.InputBg;
                combo.ForeColor = Palette.Ink;
            }
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutChild();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChild();
            Invalidate();
        }

        private void LayoutChild()
        {
            if (child == null) return;
            TextBox text = child as TextBox;
            if (text != null)
            {
                if (text.Multiline)
                {
                    int insetX = Ui.S(10), insetY = Ui.S(7);
                    text.SetBounds(insetX, insetY, Math.Max(Ui.S(20), ClientSize.Width - insetX * 2), Math.Max(Ui.S(16), ClientSize.Height - insetY * 2));
                }
                else
                {
                    int insetX = Ui.S(10);
                    int preferred = Math.Max(Ui.S(16), text.PreferredHeight);
                    text.SetBounds(insetX, Math.Max(Ui.S(2), (ClientSize.Height - preferred) / 2), Math.Max(Ui.S(20), ClientSize.Width - insetX * 2), preferred);
                }
                return;
            }
            ComboBox combo = child as ComboBox;
            if (combo != null)
            {
                int insetX = Ui.S(8);
                combo.SetBounds(insetX, Math.Max(Ui.S(1), (ClientSize.Height - combo.Height) / 2), Math.Max(Ui.S(20), ClientSize.Width - insetX * 2), combo.Height);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Palette.Surface);
            g.ScaleTransform(Ui.DpiScale, Ui.DpiScale);
            float w = ClientSize.Width / Ui.DpiScale;
            float h = ClientSize.Height / Ui.DpiScale;
            RectangleF rect = new RectangleF(0.75f, 0.75f, w - 1.5f, h - 1.5f);
            bool focused = ContainsFocus;
            // Settings-style control chrome: 4px corners, a quiet full outline,
            // and the accent applied as a strong focus underline.
            Draw.FillRound(g, rect, 4f, Palette.InputBg);
            Draw.StrokeRound(g, rect, 4f, focused ? Palette.Brand : Palette.BorderStrong, focused ? 1.5f : 1f);
            if (focused)
                Draw.FillRound(g, new RectangleF(7f, h - 3.2f, Math.Max(4f, w - 14f), 2.6f), 1.3f, Palette.Brand);
        }
    }
}
