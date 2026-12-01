using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Bubblecast
{
    // ───────────────────────── Bubblecast design system (Windows) ─────────────────────────
    // One place for every color, spacing step, control height, radius and text size used by the
    // receiver's Settings window and by Setup (this file is compiled into both executables).
    // The Mac app mirrors these values in macos/Sources/App/DesignTokens.swift; keep them in step.
    //
    // Sizes are logical 96-DPI pixels. Values assigned to Margin, Padding, Size and Height are
    // scaled by the form's AutoScaleMode.Dpi; values used while painting or measuring go through
    // UiPaint.Px. High Contrast falls back to system colors.

    public enum StatusTone { Neutral, Success, Warning, Destructive }

    internal enum UiRole { None, Page, Chrome, Surface, Body, Muted }

    internal enum ThemeChoice { System, Light, Dark }

    internal interface IThemed
    {
        /// <summary>Applies the palette and returns the background its children sit on.</summary>
        Color ApplyPalette(RelayPalette palette, Color inherited);
    }

    /// <summary>Spacing scale. Nothing in between these steps.</summary>
    internal static class UiSpace
    {
        public const int S4 = 4, S8 = 8, S12 = 12, S16 = 16, S20 = 20, S24 = 24, S32 = 32;
    }

    /// <summary>Control heights and fixed glyph sizes.</summary>
    internal static class UiSize
    {
        /// <summary>Standard control: page-level buttons, text fields and the buttons beside them.</summary>
        public const int Control = 34;
        /// <summary>Compact control: buttons inside settings rows, switches, badges.</summary>
        public const int Compact = 28;
        public const int Icon = 16;
        public const int Logo = 32;
    }

    internal static class UiRadius
    {
        public const float Control = 6f, Card = 8f, Sheet = 10f, Pill = 999f;
    }

    /// <summary>Type scale in pixels. 11 px is only for minor metadata.</summary>
    internal static class UiType
    {
        public const float Body = 14f, Secondary = 12f, Minimum = 11f, Section = 16f;
        public const string MonoFamily = "Consolas";

        /// <summary>
        /// Segoe UI Variable (Windows 11), whose "Text" cut is drawn for small UI sizes and matches modern
        /// Windows apps; Segoe UI where it isn't installed (Windows 10).
        /// </summary>
        public static readonly string Family = Installed("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        public static readonly string StrongFamily = Installed("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";

        private static bool Installed(string family)
        {
            try
            {
                using (InstalledFontCollection fonts = new InstalledFontCollection())
                    foreach (FontFamily installed in fonts.Families)
                        if (String.Equals(installed.Name, family, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }
    }

    /// <summary>The fonts of one window, created at the current DPI from the type scale.</summary>
    internal sealed class UiFonts : IDisposable
    {
        public readonly Font Body, BodyStrong, Secondary, SecondaryStrong, Section, Mono;

        public UiFonts()
        {
            Body = Make(UiType.Family, UiType.Body);
            BodyStrong = Make(UiType.StrongFamily, UiType.Body);
            Secondary = Make(UiType.Family, UiType.Secondary);
            SecondaryStrong = Make(UiType.StrongFamily, UiType.Secondary);
            Section = Make(UiType.StrongFamily, UiType.Section);
            // A 64-character fingerprint must fit beside its Copy button, so code values use the secondary size.
            Mono = Make(UiType.MonoFamily, UiType.Secondary);
        }

        private static Font Make(string family, float pixels)
        {
            return new Font(family, pixels * UiPaint.Scale, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public void Dispose()
        {
            foreach (Font font in new[] { Body, BodyStrong, Secondary, SecondaryStrong, Section, Mono }) font.Dispose();
        }
    }

    /// <summary>
    /// Color tokens. Depth comes from surface steps: Page → Chrome → Panel → PanelRaised → PanelSoft,
    /// with hairline borders. One teal accent marks focus, selection and the primary action.
    /// </summary>
    internal sealed class RelayPalette
    {
        public bool IsDark;
        public bool IsHighContrast;
        public Color Page, Chrome, Panel, PanelRaised, PanelSoft, Field, Border, ControlBorder, Foreground, MutedForeground;
        public Color Accent, AccentInk, AccentSoft, DestructiveInk;
        public Color Success, SuccessSoft, SuccessBorder, Warning, WarningSoft, WarningBorder, Destructive, DestructiveSoft, DestructiveBorder;

        public bool UseDarkChrome { get { return IsDark && !IsHighContrast; } }

        public static RelayPalette Current()
        {
            if (SystemInformation.HighContrast) return HighContrast();
            switch (ThemePreference.Load())
            {
                case ThemeChoice.Light: return Light();
                case ThemeChoice.Dark: return Dark();
                default: return IsSystemDarkTheme() ? Dark() : Light();
            }
        }

        // Values from the DESIGN.md section 4 token table (bg, chrome, panel, panel-raised, panel-soft, field, border,
        // border-interactive, text, muted, accent, accent-soft, accent-ink, success, warning, danger).
        // Status tints and borders are mixed from those colors so they stay in step with the table.
        public static RelayPalette Light()
        {
            return WithToneTints(new RelayPalette
            {
                Page = Hex(0xF3F3F6), Chrome = Hex(0xEBEBF0), Panel = Hex(0xFFFFFF), PanelRaised = Hex(0xF2F2F5), PanelSoft = Hex(0xE5E5EB),
                Field = Hex(0xFFFFFF), Border = Hex(0xDADAE1), ControlBorder = Hex(0x84848F), Foreground = Hex(0x17171B), MutedForeground = Hex(0x595965),
                Accent = Hex(0x0B7487), AccentInk = Hex(0xFFFFFF), AccentSoft = Hex(0xDCF1F5), DestructiveInk = Hex(0xFFFFFF),
                Success = Hex(0x1D7340), Warning = Hex(0x8A5A00), Destructive = Hex(0xB3261E)
            });
        }

        public static RelayPalette Dark()
        {
            return WithToneTints(new RelayPalette
            {
                IsDark = true,
                Page = Hex(0x111113), Chrome = Hex(0x171719), Panel = Hex(0x1A1A1D), PanelRaised = Hex(0x252529), PanelSoft = Hex(0x2E2E33),
                Field = Hex(0x141416), Border = Hex(0x333338), ControlBorder = Hex(0x72727A), Foreground = Hex(0xF5F5F6), MutedForeground = Hex(0xB0B0B9),
                Accent = Hex(0x55C9DC), AccentInk = Hex(0x071B21), AccentSoft = Hex(0x173B46), DestructiveInk = Hex(0x2A0A0C),
                Success = Hex(0x91D8AD), Warning = Hex(0xF5CA76), Destructive = Hex(0xFFA5AC)
            });
        }

        private static RelayPalette WithToneTints(RelayPalette palette)
        {
            float soft = palette.IsDark ? 0.86f : 0.9f;
            float edge = palette.IsDark ? 0.6f : 0.65f;
            palette.SuccessSoft = UiPaint.Blend(palette.Success, palette.Panel, soft);
            palette.SuccessBorder = UiPaint.Blend(palette.Success, palette.Panel, edge);
            palette.WarningSoft = UiPaint.Blend(palette.Warning, palette.Panel, soft);
            palette.WarningBorder = UiPaint.Blend(palette.Warning, palette.Panel, edge);
            palette.DestructiveSoft = UiPaint.Blend(palette.Destructive, palette.Panel, soft);
            palette.DestructiveBorder = UiPaint.Blend(palette.Destructive, palette.Panel, edge);
            return palette;
        }

        public static RelayPalette HighContrast()
        {
            Color window = SystemColors.Window;
            Color text = SystemColors.WindowText;
            return new RelayPalette
            {
                IsHighContrast = true,
                Page = window, Chrome = window, Panel = window, PanelRaised = window, PanelSoft = window, Field = window,
                Border = text, ControlBorder = text, Foreground = text, MutedForeground = text,
                Accent = SystemColors.Highlight, AccentInk = SystemColors.HighlightText, AccentSoft = window, DestructiveInk = SystemColors.HighlightText,
                Success = text, SuccessSoft = window, SuccessBorder = text,
                Warning = text, WarningSoft = window, WarningBorder = text,
                Destructive = text, DestructiveSoft = window, DestructiveBorder = text
            };
        }

        public Color ToneForeground(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Success: return Success;
                case StatusTone.Warning: return Warning;
                case StatusTone.Destructive: return Destructive;
                default: return MutedForeground;
            }
        }

        public Color ToneSoft(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Success: return SuccessSoft;
                case StatusTone.Warning: return WarningSoft;
                case StatusTone.Destructive: return DestructiveSoft;
                default: return PanelSoft;
            }
        }

        public Color ToneBorder(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Success: return SuccessBorder;
                case StatusTone.Warning: return WarningBorder;
                case StatusTone.Destructive: return DestructiveBorder;
                default: return Border;
            }
        }

        internal static bool IsSystemDarkTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key != null && Convert.ToInt32(key.GetValue("AppsUseLightTheme", 1)) == 0;
            }
            catch { return false; }
        }

        private static Color Hex(int rgb)
        {
            return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }

    /// <summary>The System / Light / Dark appearance choice, stored per Windows account. Display only.</summary>
    internal static class ThemePreference
    {
        private const string KeyPath = @"Software\Bubblecast";
        private const string ValueName = "Appearance";

        public static ThemeChoice Load()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    string value = key == null ? null : key.GetValue(ValueName) as string;
                    if (String.Equals(value, "light", StringComparison.OrdinalIgnoreCase)) return ThemeChoice.Light;
                    if (String.Equals(value, "dark", StringComparison.OrdinalIgnoreCase)) return ThemeChoice.Dark;
                }
            }
            catch (Exception) { }
            return ThemeChoice.System;
        }

        public static void Save(ThemeChoice choice)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                key.SetValue(ValueName, choice.ToString().ToLowerInvariant());
        }
    }

    internal static class UiPaint
    {
        private static float _scale;

        /// <summary>System DPI scale; the app manifest declares system DPI awareness.</summary>
        public static float Scale
        {
            get
            {
                if (_scale <= 0f)
                {
                    try
                    {
                        using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) _scale = graphics.DpiX / 96f;
                    }
                    catch { _scale = 1f; }
                }
                return _scale;
            }
        }

        public static int Px(float value) { return (int)Math.Round(value * Scale); }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 1f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>The control's whole client area, for <see cref="FillShape"/> and <see cref="FillRing"/>.</summary>
        public static RectangleF StrokeBounds(Control control)
        {
            return new RectangleF(0f, 0f, control.Width, control.Height);
        }

        /// <summary>
        /// Anti-aliasing with pixel centers on half pixels, so whole-pixel bounds land exactly on pixel edges.
        /// Borders are drawn as filled rings rather than 1 px pen strokes, which GDI+ renders unevenly on small corners.
        /// </summary>
        public static void Smooth(Graphics graphics)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
        }

        public static void FillShape(Graphics graphics, RectangleF bounds, float radius, Color color)
        {
            using (GraphicsPath path = RoundedRect(bounds, radius))
            using (SolidBrush brush = new SolidBrush(color))
                graphics.FillPath(brush, path);
        }

        /// <summary>A border of the given width just inside the bounds, drawn as a filled ring.</summary>
        public static void FillRing(Graphics graphics, RectangleF bounds, float radius, float width, Color color)
        {
            if (width <= 0f) return;
            using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
            using (GraphicsPath outer = RoundedRect(bounds, radius))
            using (GraphicsPath inner = RoundedRect(RectangleF.Inflate(bounds, -width, -width), Math.Max(0f, radius - width)))
            using (SolidBrush brush = new SolidBrush(color))
            {
                path.AddPath(outer, false);
                path.AddPath(inner, false);
                graphics.FillPath(brush, path);
            }
        }

        /// <summary>A rounded panel: fill plus a 1 px (device pixel, at least) border.</summary>
        public static void FillBordered(Graphics graphics, RectangleF bounds, float radius, Color fill, Color border)
        {
            FillShape(graphics, bounds, radius, fill);
            if (border != Color.Empty) FillRing(graphics, bounds, radius, Math.Max(1f, (float)Math.Floor(Scale)), border);
        }

        public static Color Blend(Color from, Color to, float amount)
        {
            return Color.FromArgb(
                (int)Math.Round(from.R + (to.R - from.R) * amount),
                (int)Math.Round(from.G + (to.G - from.G) * amount),
                (int)Math.Round(from.B + (to.B - from.B) * amount));
        }

        public static Color OuterBackground(Control control)
        {
            return control.Parent != null ? control.Parent.BackColor : control.BackColor;
        }

        public static void FillOuter(Graphics graphics, Control control)
        {
            using (SolidBrush brush = new SolidBrush(OuterBackground(control)))
                graphics.FillRectangle(brush, control.ClientRectangle);
        }

        /// <summary>
        /// Keyboard focus: a 2 px accent ring drawn inside the control's own bounds, so it is never
        /// clipped by a parent and never overlaps a neighbor.
        /// </summary>
        public static void DrawFocusRing(Graphics graphics, RectangleF bounds, float radius, RelayPalette palette)
        {
            FillRing(graphics, bounds, radius, (float)Math.Round(2f * Scale), palette.Accent);
        }
    }

    internal static class NativeTheme
    {
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmBorderColor = 34;
        private const int DwmCaptionColor = 35;
        private const int DwmTextColor = 36;
        private const int DwmColorDefault = unchecked((int)0xFFFFFFFF);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        /// <summary>
        /// Matches the title bar and scroll bars to the app theme: dark mode, plus (Windows 11) the
        /// title bar in the Chrome color so it joins the header. Older Windows builds ignore what they don't support.
        /// </summary>
        public static void Apply(Form form, RelayPalette palette)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
            bool dark = palette.UseDarkChrome;
            try
            {
                int value = dark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, DwmUseImmersiveDarkMode, ref value, sizeof(int));
                int caption = palette.IsHighContrast ? DwmColorDefault : ColorRef(palette.Chrome);
                int text = palette.IsHighContrast ? DwmColorDefault : ColorRef(palette.Foreground);
                int border = palette.IsHighContrast ? DwmColorDefault : ColorRef(palette.Border);
                DwmSetWindowAttribute(form.Handle, DwmCaptionColor, ref caption, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DwmTextColor, ref text, sizeof(int));
                DwmSetWindowAttribute(form.Handle, DwmBorderColor, ref border, sizeof(int));
            }
            catch (Exception) { }
            ApplyScrollBars(form, dark);
        }

        private static int ColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        /// <summary>
        /// Themes a scrollable control's scroll bars as soon as Windows creates its handle, and again
        /// whenever WinForms recreates it (for example after a ScrollBars change), so no scroll bar
        /// ever appears in the light style first or misses the theme because it was created late.
        /// </summary>
        public static void FollowAppTheme(Control control)
        {
            control.HandleCreated += delegate { ThemeScrollBars(control, RelayPalette.Current().UseDarkChrome); };
            if (control.IsHandleCreated) ThemeScrollBars(control, RelayPalette.Current().UseDarkChrome);
        }

        private static void ThemeScrollBars(Control control, bool dark)
        {
            try { SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : "Explorer", null); }
            catch (Exception) { }
        }

        private static void ApplyScrollBars(Control parent, bool dark)
        {
            foreach (Control child in parent.Controls)
            {
                Panel panel = child as Panel;
                TextBox textBox = child as TextBox;
                if (child.IsHandleCreated && ((panel != null && panel.AutoScroll) || (textBox != null && textBox.Multiline)))
                    ThemeScrollBars(child, dark);
                ApplyScrollBars(child, dark);
            }
        }
    }

    internal sealed class Hairline : Control, IThemed
    {
        public Hairline()
        {
            Height = 1;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            BackColor = palette.Border;
            return palette.Border;
        }
    }

    /// <summary>A single-column layout on a rounded, bordered panel. A non-neutral tone turns it into a notice.</summary>
    internal sealed class CardPanel : TableLayoutPanel, IThemed
    {
        private RelayPalette _palette;
        private StatusTone _tone;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            GrowStyle = TableLayoutPanelGrowStyle.AddRows;
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            // Rows end with a 12 px gap, so the bottom inset makes 16 px of breathing room overall.
            Padding = new Padding(UiSpace.S20, UiSpace.S16, UiSpace.S20, UiSpace.S4);
            Margin = new Padding(0, 0, 0, UiSpace.S16);
        }

        public StatusTone Tone
        {
            get { return _tone; }
            set { _tone = value; if (_palette != null) ApplyPalette(_palette, UiPaint.OuterBackground(this)); }
        }

        private Color Fill { get { return _palette == null ? SystemColors.Window : _tone == StatusTone.Neutral ? _palette.Panel : _palette.ToneSoft(_tone); } }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = Fill;
            Invalidate();
            return Fill;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            if (_palette == null) return;
            UiPaint.Smooth(e.Graphics);
            UiPaint.FillBordered(e.Graphics, UiPaint.StrokeBounds(this), UiRadius.Card * UiPaint.Scale, Fill, _palette.ToneBorder(_tone));
        }
    }

    /// <summary>Hosts a borderless TextBox inside a rounded 34 px input frame with an accent focus ring.</summary>
    internal sealed class FieldHost : Panel, IThemed
    {
        private readonly TextBox _box;
        private int _lines;
        private RelayPalette _palette;
        private bool _dimmed;
        private bool _error;

        public FieldHost(TextBox box, int lines)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            _box = box;
            _lines = Math.Max(1, lines);
            PreferredWidth = 80;
            box.BorderStyle = BorderStyle.None;
            Controls.Add(box);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            Margin = Padding.Empty;
            Cursor = Cursors.IBeam;
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            box.EnabledChanged += delegate { UpdateBoxColors(); Invalidate(); };
            box.FontChanged += delegate { PerformLayout(); };
            box.TextChanged += delegate { SetError(false); };
            Click += delegate { if (_box.CanFocus && !_dimmed) _box.Focus(); };
        }

        public int PreferredWidth { get; set; }

        /// <summary>
        /// Shows the field as unavailable without disabling the TextBox: Windows paints a disabled edit
        /// control in fixed system colors (a white box in dark mode), so a dimmed field is read-only,
        /// out of the tab order, and drawn in muted colors instead.
        /// </summary>
        public bool Dimmed
        {
            get { return _dimmed; }
            set
            {
                if (_dimmed == value) return;
                _dimmed = value;
                _box.ReadOnly = value;
                _box.TabStop = !value;
                Cursor = value ? Cursors.Default : Cursors.IBeam;
                UpdateBoxColors();
                Invalidate();
            }
        }

        /// <summary>Marks the field invalid with a red outline until its text changes.</summary>
        public void SetError(bool error)
        {
            if (_error == error) return;
            _error = error;
            Invalidate();
        }

        /// <summary>Visible text lines; changing it resizes the field and re-lays out its parent.</summary>
        public int VisibleLines
        {
            get { return _lines; }
            set
            {
                int lines = Math.Max(1, value);
                if (lines == _lines) return;
                _lines = lines;
                Height = GetPreferredSize(Size.Empty).Height;
                if (Parent != null) Parent.PerformLayout();
            }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int height = _lines == 1 && !_box.Multiline
                ? UiPaint.Px(UiSize.Control)
                : Math.Max(UiPaint.Px(UiSize.Control), _box.Font.Height * _lines + UiPaint.Px(UiSpace.S8) * 2 + 2);
            return new Size(UiPaint.Px(PreferredWidth), height);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int horizontal = UiPaint.Px(UiSpace.S12);
            int width = Math.Max(1, Width - horizontal * 2);
            if (_box.Multiline)
            {
                int vertical = UiPaint.Px(UiSpace.S8);
                _box.SetBounds(horizontal, vertical, width, Math.Max(1, Height - vertical * 2));
            }
            else
            {
                _box.Width = width;
                _box.Location = new Point(horizontal, Math.Max(0, (Height - _box.Height) / 2));
            }
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            UpdateBoxColors();
            Invalidate();
            return FieldBackground;
        }

        private Color FieldBackground
        {
            get
            {
                if (_palette == null) return SystemColors.Window;
                return _box.ReadOnly || !_box.Enabled ? _palette.PanelRaised : _palette.Field;
            }
        }

        private void UpdateBoxColors()
        {
            if (_palette == null) return;
            _box.BackColor = FieldBackground;
            _box.ForeColor = _dimmed ? _palette.MutedForeground : _palette.Foreground;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            if (_palette == null) return;
            UiPaint.Smooth(e.Graphics);
            RectangleF bounds = UiPaint.StrokeBounds(this);
            float radius = UiRadius.Control * UiPaint.Scale;
            bool focused = _box.Focused && !_dimmed;
            Color border = _error ? _palette.Destructive : _dimmed ? _palette.Border : _palette.ControlBorder;
            UiPaint.FillBordered(e.Graphics, bounds, radius, FieldBackground, border);
            if (_error) UiPaint.FillRing(e.Graphics, bounds, radius, (float)Math.Round(2f * UiPaint.Scale), _palette.Destructive);
            else if (focused) UiPaint.DrawFocusRing(e.Graphics, bounds, radius, _palette);
        }
    }

    internal enum ButtonKind { Primary, Secondary, Destructive }

    /// <summary>A 16 px line icon drawn before a button's text, in the text color.</summary>
    internal enum ButtonGlyph { None, Check, Download }

    /// <summary>
    /// A button at one of the two control heights. Standard (34 px) for page actions and buttons beside a
    /// field; compact (28 px) inside settings rows. Same-role buttons share a minimum width so a group lines up.
    /// </summary>
    internal sealed class RelayButton : Button, IThemed
    {
        private readonly ButtonKind _kind;
        private readonly bool _compact;
        private ButtonGlyph _glyph;
        private RelayPalette _palette;
        private bool _hover;
        private bool _pressed;

        public RelayButton(string text, ButtonKind kind) : this(text, kind, false) { }

        public RelayButton(string text, ButtonKind kind, bool compact)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _kind = kind;
            _compact = compact;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = Padding.Empty;
        }

        public ButtonGlyph Glyph
        {
            get { return _glyph; }
            set { _glyph = value; if (Parent != null) Parent.PerformLayout(); Invalidate(); }
        }

        private int GlyphSpace { get { return _glyph == ButtonGlyph.None ? 0 : UiPaint.Px(UiSize.Icon + UiSpace.S8); } }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            text.Width += GlyphSpace;
            int padding = UiPaint.Px(_compact ? UiSpace.S12 : UiSpace.S16) * 2;
            int minimum = UiPaint.Px(_compact ? 64 : 80);
            return new Size(Math.Max(minimum, text.Width + padding), UiPaint.Px(_compact ? UiSize.Compact : UiSize.Control));
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (Parent != null) Parent.PerformLayout();
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            ForeColor = _kind == ButtonKind.Primary ? palette.Panel : _kind == ButtonKind.Destructive ? palette.DestructiveInk : palette.Foreground;
            Invalidate();
            return inherited;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics graphics = pevent.Graphics;
            UiPaint.FillOuter(graphics, this);
            RelayPalette palette = _palette ?? RelayPalette.Light();
            Color outer = UiPaint.OuterBackground(this);
            Color fill;
            Color text;
            Color border = Color.Empty;
            switch (_kind)
            {
                case ButtonKind.Primary:
                case ButtonKind.Destructive:
                    // Primary is neutral: the text color as the fill (near-white in dark, near-black in light),
                    // with the panel color for its label. Teal stays for focus, switches and selection.
                    Color solid = _kind == ButtonKind.Primary ? (palette.IsHighContrast ? palette.Accent : palette.Foreground) : palette.Destructive;
                    fill = _pressed ? UiPaint.Blend(solid, palette.Panel, 0.22f) : _hover ? UiPaint.Blend(solid, palette.Panel, 0.12f) : solid;
                    text = _kind == ButtonKind.Primary ? (palette.IsHighContrast ? palette.AccentInk : palette.Panel) : palette.DestructiveInk;
                    if (palette.IsHighContrast) border = palette.Border;
                    break;
                default:
                    fill = _pressed ? palette.PanelSoft : _hover ? palette.PanelRaised : palette.Panel;
                    text = palette.Foreground;
                    border = palette.ControlBorder;
                    break;
            }
            if (!Enabled)
            {
                fill = UiPaint.Blend(fill, outer, 0.5f);
                text = UiPaint.Blend(text, outer, 0.5f);
                if (border != Color.Empty) border = UiPaint.Blend(border, outer, 0.5f);
            }

            UiPaint.Smooth(graphics);
            RectangleF bounds = UiPaint.StrokeBounds(this);
            float radius = UiRadius.Control * UiPaint.Scale;
            UiPaint.FillBordered(graphics, bounds, radius, fill, border);
            if (Focused && ShowFocusCues)
            {
                if (_kind == ButtonKind.Secondary) UiPaint.DrawFocusRing(graphics, bounds, radius, palette);
                else
                {
                    // On a solid fill, an ink-colored ring 2 px inside the edge.
                    float inset = (float)Math.Round(2f * UiPaint.Scale);
                    UiPaint.FillRing(graphics, RectangleF.Inflate(bounds, -inset, -inset), radius - inset, Math.Max(1f, (float)Math.Round(1.5f * UiPaint.Scale)), text);
                }
            }
            if (_glyph == ButtonGlyph.None)
            {
                TextRenderer.DrawText(graphics, Text, Font, ClientRectangle, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }
            // Icon and text centered together as one group.
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int textWidth = TextRenderer.MeasureText(graphics, Text, Font, Size.Empty, flags).Width;
            int left = Math.Max(0, (Width - textWidth - GlyphSpace) / 2);
            DrawGlyph(graphics, new RectangleF(left, (Height - UiSize.Icon * UiPaint.Scale) / 2f, UiSize.Icon * UiPaint.Scale, UiSize.Icon * UiPaint.Scale), text);
            TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left + GlyphSpace, 0, Width - left - GlyphSpace, Height), text, flags);
        }

        private void DrawGlyph(Graphics graphics, RectangleF box, Color color)
        {
            float s = box.Width / 16f;
            using (Pen pen = new Pen(color, Math.Max(1.5f, 1.75f * UiPaint.Scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (_glyph == ButtonGlyph.Check)
                    graphics.DrawLines(pen, new[] { new PointF(box.X + 3f * s, box.Y + 8.5f * s), new PointF(box.X + 6.5f * s, box.Y + 12f * s), new PointF(box.X + 13f * s, box.Y + 4.5f * s) });
                else if (_glyph == ButtonGlyph.Download)
                {
                    graphics.DrawLine(pen, box.X + 8f * s, box.Y + 2.5f * s, box.X + 8f * s, box.Y + 10f * s);
                    graphics.DrawLines(pen, new[] { new PointF(box.X + 4.5f * s, box.Y + 6.5f * s), new PointF(box.X + 8f * s, box.Y + 10f * s), new PointF(box.X + 11.5f * s, box.Y + 6.5f * s) });
                    graphics.DrawLine(pen, box.X + 3f * s, box.Y + 13.5f * s, box.X + 13f * s, box.Y + 13.5f * s);
                }
            }
        }
    }

    /// <summary>A CheckBox drawn as a 36 × 20 switch in a 28 px row. Keyboard, accessibility, and Checked semantics are unchanged.</summary>
    internal sealed class RelaySwitch : CheckBox, IThemed
    {
        private RelayPalette _palette;
        private bool _hover;

        public RelaySwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Text = "";
            Size = new Size(44, UiSize.Compact);
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            Invalidate();
            return inherited;
        }

        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs eventargs) { _hover = true; Invalidate(); base.OnMouseEnter(eventargs); }
        protected override void OnMouseLeave(EventArgs eventargs) { _hover = false; Invalidate(); base.OnMouseLeave(eventargs); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics graphics = pevent.Graphics;
            UiPaint.FillOuter(graphics, this);
            RelayPalette palette = _palette ?? RelayPalette.Light();
            Color outer = UiPaint.OuterBackground(this);
            float scale = UiPaint.Scale;
            // Whole-pixel track so its edges are as crisp as the other controls.
            float trackWidth = (float)Math.Round(Math.Min(36f * scale, Width - 6f * scale));
            float trackHeight = (float)Math.Round(trackWidth * 20f / 36f);
            RectangleF track = new RectangleF((float)Math.Floor((Width - trackWidth) / 2f), (float)Math.Floor((Height - trackHeight) / 2f), trackWidth, trackHeight);
            Color trackColor = Checked
                ? (_hover ? UiPaint.Blend(palette.Accent, palette.IsDark ? Color.Black : Color.White, 0.12f) : palette.Accent)
                : (_hover ? UiPaint.Blend(palette.ControlBorder, palette.Foreground, 0.2f) : palette.ControlBorder);
            Color knobColor = Checked ? palette.AccentInk : palette.Panel;
            if (!Enabled)
            {
                trackColor = UiPaint.Blend(trackColor, outer, 0.55f);
                knobColor = UiPaint.Blend(knobColor, outer, 0.3f);
            }
            UiPaint.Smooth(graphics);
            UiPaint.FillBordered(graphics, track, trackHeight / 2f, trackColor, palette.IsHighContrast ? palette.Border : Color.Empty);
            float gap = (float)Math.Round(3f * scale);
            float knob = trackHeight - gap * 2f;
            float knobX = Checked ? track.Right - gap - knob : track.X + gap;
            using (SolidBrush brush = new SolidBrush(knobColor))
                graphics.FillEllipse(brush, knobX, track.Y + gap, knob, knob);
            if (Focused && ShowFocusCues)
            {
                float outset = (float)Math.Round(3f * scale);
                UiPaint.FillRing(graphics, RectangleF.Inflate(track, outset, outset), trackHeight / 2f + outset, Math.Max(1f, (float)Math.Round(1.5f * scale)), palette.Accent);
            }
        }
    }

    /// <summary>
    /// A segmented control (shadcn "tabs" list): a 34 px soft track holding one button per page, with the
    /// selected one in an accent tint. Each segment is a real Button, so keyboard and screen readers work as
    /// usual; Left and Right move between segments.
    /// </summary>
    internal sealed class SegmentedControl : TableLayoutPanel, IThemed
    {
        private readonly List<SegmentButton> _segments = new List<SegmentButton>();
        private RelayPalette _palette;
        private int _selectedIndex;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl(Font font, params string[] labels)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            RowCount = 1;
            ColumnCount = labels.Length;
            Padding = new Padding(UiSpace.S4);
            Margin = Padding.Empty;
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int index = 0; index < labels.Length; index++)
            {
                ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                SegmentButton segment = new SegmentButton(this, index) { Text = labels[index], Font = font, Margin = new Padding(index == 0 ? 0 : UiSpace.S4, 0, 0, 0) };
                segment.Selected = index == 0;
                _segments.Add(segment);
                Controls.Add(segment, index, 0);
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value < 0 || value >= _segments.Count || value == _selectedIndex) return;
                _selectedIndex = value;
                for (int index = 0; index < _segments.Count; index++) _segments[index].Selected = index == value;
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = palette.Panel;
            Invalidate();
            return palette.Panel;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            if (_palette == null) return;
            UiPaint.Smooth(e.Graphics);
            UiPaint.FillBordered(e.Graphics, UiPaint.StrokeBounds(this), UiRadius.Card * UiPaint.Scale, _palette.Panel, _palette.Border);
        }

        private void MoveSelection(int from, int delta)
        {
            int target = Math.Max(0, Math.Min(_segments.Count - 1, from + delta));
            SelectedIndex = target;
            _segments[target].Focus();
        }

        private sealed class SegmentButton : Button, IThemed
        {
            private readonly SegmentedControl _owner;
            private readonly int _index;
            private RelayPalette _palette;
            private bool _selected;
            private bool _hover;
            private Font _strongFont;

            /// <summary>The selected label is semibold; sizing uses the wider of the two so selecting never shifts the layout.</summary>
            private Font StrongFont { get { return _strongFont ?? (_strongFont = new Font(UiType.StrongFamily, Font.Size, Font.Style, Font.Unit)); } }

            protected override void OnFontChanged(EventArgs e) { if (_strongFont != null) { _strongFont.Dispose(); _strongFont = null; } base.OnFontChanged(e); }

            protected override void Dispose(bool disposing) { if (disposing && _strongFont != null) _strongFont.Dispose(); base.Dispose(disposing); }

            public SegmentButton(SegmentedControl owner, int index)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _owner = owner;
                _index = index;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseVisualStyleBackColor = false;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                AccessibleRole = AccessibleRole.PageTab;
            }

            public bool Selected
            {
                get { return _selected; }
                set
                {
                    _selected = value;
                    AccessibleDescription = value ? "Selected" : null;
                    Invalidate();
                }
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                int textWidth = Math.Max(TextRenderer.MeasureText(Text, Font, Size.Empty, flags).Width, TextRenderer.MeasureText(Text, StrongFont, Size.Empty, flags).Width);
                // The track adds 4 px on each side, so the whole control is the standard 34 px.
                return new Size(Math.Max(UiPaint.Px(64), textWidth + UiPaint.Px(UiSpace.S16) * 2), UiPaint.Px(UiSize.Control - UiSpace.S8));
            }

            public Color ApplyPalette(RelayPalette palette, Color inherited)
            {
                _palette = palette;
                BackColor = inherited;
                Invalidate();
                return inherited;
            }

            protected override void OnClick(EventArgs e) { _owner.SelectedIndex = _index; base.OnClick(e); }
            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override bool IsInputKey(Keys keyData)
            {
                return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
                {
                    _owner.MoveSelection(_index, e.KeyCode == Keys.Left ? -1 : 1);
                    e.Handled = true;
                    return;
                }
                base.OnKeyDown(e);
            }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                Graphics graphics = pevent.Graphics;
                UiPaint.FillOuter(graphics, this);
                RelayPalette palette = _palette ?? RelayPalette.Light();
                UiPaint.Smooth(graphics);
                RectangleF bounds = UiPaint.StrokeBounds(this);
                float radius = UiRadius.Control * UiPaint.Scale;
                // Selected: a neutral fill (panel-soft) with no border of its own; hover: a lighter step (panel-raised).
                // Segments sit 4 px apart, so a hovered segment never touches the selected one.
                if (_selected)
                    UiPaint.FillBordered(graphics, bounds, radius, palette.IsHighContrast ? palette.Panel : palette.PanelSoft, palette.IsHighContrast ? palette.Accent : Color.Empty);
                else if (_hover)
                    UiPaint.FillShape(graphics, bounds, radius, palette.PanelRaised);
                if (Focused && ShowFocusCues) UiPaint.DrawFocusRing(graphics, bounds, radius, palette);
                Color text = _selected || _hover ? palette.Foreground : palette.MutedForeground;
                TextRenderer.DrawText(graphics, Text, _selected ? StrongFont : Font, ClientRectangle, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>A 28 px pill badge with a status dot, used for the live pairing state. The text always names the state.</summary>
    internal sealed class BadgeLabel : Label, IThemed
    {
        private RelayPalette _palette;
        private StatusTone _tone;

        public BadgeLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = true;
            UseMnemonic = false;
        }

        public StatusTone Tone
        {
            get { return _tone; }
            set { _tone = value; Invalidate(); }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return new Size(text.Width + UiPaint.Px(UiSpace.S12 + UiSpace.S8 + UiSpace.S8 + UiSpace.S12), UiPaint.Px(UiSize.Compact));
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            ForeColor = palette.Foreground;
            Invalidate();
            return inherited;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            RelayPalette palette = _palette ?? RelayPalette.Light();
            UiPaint.Smooth(e.Graphics);
            RectangleF bounds = UiPaint.StrokeBounds(this);
            UiPaint.FillBordered(e.Graphics, bounds, bounds.Height / 2f, palette.ToneSoft(_tone), palette.ToneBorder(_tone));
            float dot = (float)Math.Round(UiSpace.S8 * UiPaint.Scale);
            using (SolidBrush dotBrush = new SolidBrush(palette.ToneForeground(_tone)))
                e.Graphics.FillEllipse(dotBrush, UiPaint.Px(UiSpace.S12), (float)Math.Floor((Height - dot) / 2f), dot, dot);
            int textLeft = UiPaint.Px(UiSpace.S12 + UiSpace.S8 + UiSpace.S8);
            Rectangle textBounds = new Rectangle(textLeft, 0, Math.Max(1, Width - textLeft - UiPaint.Px(UiSpace.S12)), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textBounds,
                _tone == StatusTone.Neutral ? palette.Foreground : palette.ToneForeground(_tone),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Status text with a leading tone dot. The text names the state; long text wraps rather than being cut off.</summary>
    internal sealed class DotLabel : Label, IThemed
    {
        private RelayPalette _palette;
        private StatusTone _tone;

        public DotLabel()
        {
            AutoSize = false;
            AutoEllipsis = false;
            UseMnemonic = false;
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(UiSpace.S16, 0, 0, 0);
            Margin = Padding.Empty;
        }

        public StatusTone Tone
        {
            get { return _tone; }
            set { _tone = value; UpdateColors(); Invalidate(); }
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            UpdateColors();
            Invalidate();
            return inherited;
        }

        private void UpdateColors()
        {
            if (_palette == null) return;
            ForeColor = _tone == StatusTone.Destructive || _tone == StatusTone.Warning ? _palette.ToneForeground(_tone) : _palette.Foreground;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RelayPalette palette = _palette ?? RelayPalette.Light();
            UiPaint.Smooth(e.Graphics);
            float dot = (float)Math.Round(UiSpace.S8 * UiPaint.Scale);
            using (SolidBrush brush = new SolidBrush(palette.ToneForeground(_tone)))
                e.Graphics.FillEllipse(brush, 0, (Height - dot) / 2f, dot, dot);
        }
    }

    /// <summary>A full-width disclosure header that expands or collapses a section.</summary>
    internal sealed class DisclosureButton : Button, IThemed
    {
        private readonly string _subtitle;
        private readonly Font _titleFont;
        private readonly Font _subtitleFont;
        private RelayPalette _palette;
        private bool _expanded;
        private bool _hover;

        public DisclosureButton(string title, string subtitle, Font titleFont, Font subtitleFont)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = title;
            AccessibleName = title;
            _subtitle = subtitle;
            _titleFont = titleFont;
            _subtitleFont = subtitleFont;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            Margin = Padding.Empty;
            UpdateAccessibility();
        }

        public bool Expanded
        {
            get { return _expanded; }
            set { _expanded = value; UpdateAccessibility(); Invalidate(); }
        }

        private void UpdateAccessibility()
        {
            AccessibleDescription = (_expanded ? "Expanded. " : "Collapsed. ") + _subtitle;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            return new Size(UiPaint.Px(120), _titleFont.Height + _subtitleFont.Height + UiPaint.Px(UiSpace.S4 + UiSpace.S12 * 2));
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            ForeColor = palette.Foreground;
            Invalidate();
            return inherited;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics graphics = pevent.Graphics;
            UiPaint.FillOuter(graphics, this);
            RelayPalette palette = _palette ?? RelayPalette.Light();
            UiPaint.Smooth(graphics);
            RectangleF bounds = UiPaint.StrokeBounds(this);
            float radius = UiRadius.Control * UiPaint.Scale;
            if (_hover) UiPaint.FillShape(graphics, bounds, radius, palette.PanelRaised);
            if (Focused && ShowFocusCues)
                UiPaint.DrawFocusRing(graphics, bounds, radius, palette);

            int padding = UiPaint.Px(UiSpace.S12);
            int chevronSpace = UiPaint.Px(UiSpace.S32);
            int textHeight = _titleFont.Height + _subtitleFont.Height + UiPaint.Px(UiSpace.S4);
            int top = (Height - textHeight) / 2;
            int textWidth = Math.Max(1, Width - padding - chevronSpace);
            TextRenderer.DrawText(graphics, Text, _titleFont, new Rectangle(padding, top, textWidth, _titleFont.Height), palette.Foreground,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(graphics, _subtitle, _subtitleFont, new Rectangle(padding, top + _titleFont.Height + UiPaint.Px(UiSpace.S4), textWidth, _subtitleFont.Height), palette.MutedForeground,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            float size = 4f * UiPaint.Scale;
            float centerX = Width - padding - size;
            float centerY = Height / 2f;
            PointF[] chevron = _expanded
                ? new PointF[] { new PointF(centerX - size, centerY - size / 2f), new PointF(centerX, centerY + size / 2f), new PointF(centerX + size, centerY - size / 2f) }
                : new PointF[] { new PointF(centerX - size / 2f, centerY - size), new PointF(centerX + size / 2f, centerY), new PointF(centerX - size / 2f, centerY + size) };
            using (Pen pen = new Pen(palette.MutedForeground, 1.6f * UiPaint.Scale))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                graphics.DrawLines(pen, chevron);
            }
        }
    }

    /// <summary>
    /// Bubblecast icon and brand mark embedded by build.cmd. Icons load at native frame sizes and the
    /// header mark is downscaled from 256 px with high-quality resampling, so neither is ever upscaled.
    /// </summary>
    internal static class BrandAssets
    {
        public static Icon AppIcon(Size size)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bubblecast.AppIcon.ico"))
                    return stream == null ? null : (size.IsEmpty ? new Icon(stream) : new Icon(stream, size));
            }
            catch (Exception) { return null; }
        }

        public static Image Mark(int pixels)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bubblecast.BrandMark.png"))
                {
                    if (stream == null) return null;
                    using (Bitmap source = new Bitmap(stream))
                    {
                        Bitmap result = new Bitmap(pixels, pixels);
                        using (Graphics graphics = Graphics.FromImage(result))
                        {
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.SmoothingMode = SmoothingMode.AntiAlias;
                            graphics.DrawImage(source, 0, 0, pixels, pixels);
                        }
                        return result;
                    }
                }
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>A thin rounded progress bar (0-100) in the accent color.</summary>
    internal sealed class ProgressLine : Control, IThemed
    {
        private RelayPalette _palette;
        private int _value;

        public ProgressLine()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            TabStop = false;
            AccessibleRole = AccessibleRole.ProgressBar;
            Height = UiSpace.S4;
        }

        public int Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(0, Math.Min(100, value));
                AccessibleDescription = _value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
                Invalidate();
            }
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            Invalidate();
            return inherited;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            if (_palette == null) return;
            UiPaint.Smooth(e.Graphics);
            RectangleF track = new RectangleF(0f, 0f, Width, Height);
            using (GraphicsPath path = UiPaint.RoundedRect(track, track.Height / 2f))
            using (SolidBrush brush = new SolidBrush(_palette.PanelSoft))
                e.Graphics.FillPath(brush, path);
            float fillWidth = track.Width * _value / 100f;
            if (fillWidth <= 0f) return;
            RectangleF fill = new RectangleF(track.X, track.Y, Math.Max(track.Height, fillWidth), track.Height);
            using (GraphicsPath path = UiPaint.RoundedRect(fill, track.Height / 2f))
            using (SolidBrush brush = new SolidBrush(_palette.Accent))
                e.Graphics.FillPath(brush, path);
        }
    }

    /// <summary>
    /// A vertical scrolling area with a slim, rounded overlay scroll bar in the app's colors, used instead of
    /// the native Windows scroll bar. The bar sits over the content's right padding, so it never covers a
    /// control. It scrolls with the mouse wheel anywhere over the area, by dragging the thumb, by clicking the
    /// track, and it brings a control into view when keyboard focus moves to it. Content wider than
    /// <see cref="MaxContentWidth"/> is centered.
    /// </summary>
    internal sealed class SlimScrollPanel : Panel, IThemed
    {
        private readonly SlimScrollBar _bar;
        private readonly WheelFilter _wheel;
        private readonly HashSet<Control> _tracked = new HashSet<Control>();
        private Control _content;
        private int _offset;
        private bool _sizing;

        public SlimScrollPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScroll = false;
            Tag = UiRole.Page;
            _bar = new SlimScrollBar(this) { Visible = false };
            Controls.Add(_bar);
            _wheel = new WheelFilter(this);
            HandleCreated += delegate { Application.AddMessageFilter(_wheel); };
            HandleDestroyed += delegate { Application.RemoveMessageFilter(_wheel); };
        }

        /// <summary>Widest the content may be, in logical pixels (0 for no limit).</summary>
        public int MaxContentWidth { get; set; }

        public Control Content
        {
            get { return _content; }
            set
            {
                if (_content != null) Controls.Remove(_content);
                _content = value;
                if (value == null) return;
                value.Dock = DockStyle.None;
                value.AutoSize = false;
                value.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                Controls.Add(value);
                _bar.BringToFront();
                value.Layout += delegate { if (!_sizing) BeginInvokeArrange(); };
                Track(value);
                Arrange();
            }
        }

        public int Offset
        {
            get { return _offset; }
            set
            {
                int clamped = Math.Max(0, Math.Min(MaxOffset, value));
                if (clamped == _offset) return;
                _offset = clamped;
                if (_content != null) _content.Top = -_offset;
                _bar.Invalidate();
            }
        }

        internal int MaxOffset { get { return _content == null ? 0 : Math.Max(0, _content.Height - ClientSize.Height); } }
        internal int ViewportHeight { get { return ClientSize.Height; } }
        internal int ContentHeight { get { return _content == null ? 0 : _content.Height; } }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            BackColor = palette.Page;
            return palette.Page;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            Arrange();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Arrange();
        }

        private void BeginInvokeArrange()
        {
            if (IsHandleCreated) BeginInvoke((MethodInvoker)Arrange);
            else Arrange();
        }

        /// <summary>Sizes the content to the viewport width and its own preferred height, then places the bar.</summary>
        public void Arrange()
        {
            if (_content == null || _sizing) return;
            _sizing = true;
            try
            {
                int limit = MaxContentWidth > 0 ? UiPaint.Px(MaxContentWidth) : int.MaxValue;
                int width = Math.Max(1, Math.Min(ClientSize.Width, limit));
                int left = (ClientSize.Width - width) / 2;
                int height = _content.GetPreferredSize(new Size(width, 0)).Height;
                _content.SetBounds(left, -_offset, width, height);
                // The preferred-size estimate can run tall; trim to where the laid-out rows actually end.
                int used = 0;
                foreach (Control child in _content.Controls)
                    if (child.Visible) used = Math.Max(used, child.Bottom + child.Margin.Bottom);
                if (used > 0)
                {
                    height = used + _content.Padding.Bottom;
                    _content.Height = height;
                }
                int barWidth = UiPaint.Px(UiSpace.S12);
                _bar.SetBounds(ClientSize.Width - barWidth - UiPaint.Px(UiSpace.S4), 0, barWidth, ClientSize.Height);
                _bar.Visible = height > ClientSize.Height;
                _offset = Math.Max(0, Math.Min(MaxOffset, _offset));
                _content.Top = -_offset;
                _bar.Invalidate();
            }
            finally { _sizing = false; }
        }

        /// <summary>Scrolls just enough to show a control inside the content.</summary>
        public void EnsureVisible(Control control)
        {
            if (_content == null || !IsHandleCreated || !control.IsHandleCreated) return;
            Rectangle bounds = RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
            int margin = UiPaint.Px(UiSpace.S16);
            if (bounds.Top < margin) Offset = _offset + bounds.Top - margin;
            else if (bounds.Bottom > ClientSize.Height - margin) Offset = _offset + Math.Min(bounds.Top - margin, bounds.Bottom - ClientSize.Height + margin);
        }

        private void Track(Control control)
        {
            if (!_tracked.Add(control)) return;
            control.GotFocus += delegate { EnsureVisible(control); };
            control.ControlAdded += delegate(object sender, ControlEventArgs args) { Track(args.Control); };
            foreach (Control child in control.Controls) Track(child);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Application.RemoveMessageFilter(_wheel);
            base.Dispose(disposing);
        }

        /// <summary>Routes the mouse wheel over this area to it, unless a child that scrolls on its own is under the pointer.</summary>
        private sealed class WheelFilter : IMessageFilter
        {
            private const int WmMouseWheel = 0x020A;
            private readonly SlimScrollPanel _owner;

            public WheelFilter(SlimScrollPanel owner) { _owner = owner; }

            [DllImport("user32.dll")]
            private static extern IntPtr WindowFromPoint(Point point);

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WmMouseWheel || !_owner.Visible || _owner.IsDisposed || _owner.MaxOffset == 0) return false;
                Point screen = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                Control target = Control.FromChildHandle(WindowFromPoint(screen));
                bool inside = false;
                for (Control walk = target; walk != null; walk = walk.Parent)
                {
                    TextBox box = walk as TextBox;
                    if (box != null && box.Multiline && box.ScrollBars != ScrollBars.None) return false;
                    if (walk == _owner) { inside = true; break; }
                }
                if (!inside) return false;
                int delta = unchecked((short)((long)m.WParam >> 16));
                _owner.Offset -= delta * UiPaint.Px(UiSpace.S32 + UiSpace.S16) / 120;
                return true;
            }
        }
    }

    /// <summary>The slim scroll bar of <see cref="SlimScrollPanel"/>: a 6 px pill that widens to 8 px on hover or drag.</summary>
    internal sealed class SlimScrollBar : Control, IThemed
    {
        private readonly SlimScrollPanel _owner;
        private RelayPalette _palette;
        private bool _hover;
        private int _dragStart = -1;
        private int _dragOffset;

        public SlimScrollBar(SlimScrollPanel owner)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            _owner = owner;
            AccessibleRole = AccessibleRole.ScrollBar;
            AccessibleName = "Vertical scroll bar";
        }

        public Color ApplyPalette(RelayPalette palette, Color inherited)
        {
            _palette = palette;
            BackColor = inherited;
            Invalidate();
            return inherited;
        }

        private RectangleF Thumb()
        {
            int content = Math.Max(1, _owner.ContentHeight);
            float track = Height - UiPaint.Px(UiSpace.S8);
            float length = Math.Max(UiPaint.Px(UiSpace.S32), track * _owner.ViewportHeight / content);
            float travel = Math.Max(0f, track - length);
            float top = UiPaint.Px(UiSpace.S4) + (_owner.MaxOffset == 0 ? 0f : travel * _owner.Offset / _owner.MaxOffset);
            float width = (_hover || _dragStart >= 0 ? UiSpace.S8 : 6f) * UiPaint.Scale;
            return new RectangleF((Width - width) / 2f, top, width, length);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            RectangleF thumb = Thumb();
            if (e.Y >= thumb.Top && e.Y <= thumb.Bottom)
            {
                _dragStart = e.Y;
                _dragOffset = _owner.Offset;
                Capture = true;
            }
            else _owner.Offset += (e.Y < thumb.Top ? -1 : 1) * Math.Max(1, _owner.ViewportHeight - UiPaint.Px(UiSpace.S32));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragStart < 0) return;
            RectangleF thumb = Thumb();
            float travel = Height - UiPaint.Px(UiSpace.S8) - thumb.Height;
            if (travel <= 0) return;
            _owner.Offset = _dragOffset + (int)Math.Round((e.Y - _dragStart) * _owner.MaxOffset / travel);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragStart = -1;
            Capture = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPaint.FillOuter(e.Graphics, this);
            if (_palette == null) return;
            UiPaint.Smooth(e.Graphics);
            RectangleF thumb = Thumb();
            Color color = _hover || _dragStart >= 0 ? _palette.MutedForeground : _palette.ControlBorder;
            using (GraphicsPath path = UiPaint.RoundedRect(thumb, thumb.Width / 2f))
            using (SolidBrush brush = new SolidBrush(color))
                e.Graphics.FillPath(brush, path);
        }
    }

    /// <summary>
    /// In-window feedback: a toast in the bottom-right corner above the footer. Dialogs are for decisions;
    /// this is for "copied", "saved" and recoverable errors. Click it to dismiss; hovering keeps it open.
    /// </summary>
    internal static class UiToast
    {
        private const string ToastName = "BubblecastToast";

        public static void Show(Form form, string message, StatusTone tone)
        {
            if (form == null || form.IsDisposed) return;
            ToastControl toast = null;
            foreach (Control control in form.Controls)
                if (control.Name == ToastName) toast = control as ToastControl;
            if (toast == null)
            {
                toast = new ToastControl { Name = ToastName };
                form.Controls.Add(toast);
                form.Resize += delegate { toast.Reposition(); };
            }
            toast.Present(message, tone, RelayPalette.Current());
        }

        private sealed class ToastControl : Control
        {
            private readonly Timer _timer = new Timer();
            private RelayPalette _palette;
            private StatusTone _tone;
            private Font _font;

            public ToastControl()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
                TabStop = false;
                Visible = false;
                AccessibleRole = AccessibleRole.Alert;
                Cursor = Cursors.Hand;
                _timer.Tick += delegate { _timer.Stop(); Visible = false; };
                Click += delegate { _timer.Stop(); Visible = false; };
                MouseEnter += delegate { _timer.Stop(); };
                MouseLeave += delegate { if (Visible) { _timer.Stop(); _timer.Start(); } };
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { _timer.Dispose(); if (_font != null) _font.Dispose(); }
                base.Dispose(disposing);
            }

            public void Present(string message, StatusTone tone, RelayPalette palette)
            {
                if (_font == null) _font = new Font(UiType.Family, UiType.Body * UiPaint.Scale, FontStyle.Regular, GraphicsUnit.Pixel);
                _palette = palette;
                _tone = tone;
                Text = message;
                AccessibleName = message;
                int maxText = UiPaint.Px(320);
                Size text = TextRenderer.MeasureText(message, _font, new Size(maxText, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                Size = new Size(text.Width + UiPaint.Px(UiSpace.S16 + UiSize.Icon + UiSpace.S12 + UiSpace.S16),
                    Math.Max(UiPaint.Px(UiSize.Control + UiSpace.S8), text.Height + UiPaint.Px(UiSpace.S12) * 2));
                using (GraphicsPath path = UiPaint.RoundedRect(new RectangleF(0, 0, Width, Height), UiRadius.Card * UiPaint.Scale)) Region = new Region(path);
                Reposition();
                Visible = true;
                BringToFront();
                Invalidate();
                _timer.Stop();
                _timer.Interval = tone == StatusTone.Destructive || tone == StatusTone.Warning ? 7000 : 4000;
                _timer.Start();
            }

            public void Reposition()
            {
                Form form = FindForm();
                if (form == null) return;
                int bottom = form.ClientSize.Height;
                foreach (Control control in form.Controls)
                    if (control.Dock == DockStyle.Bottom && control.Visible) bottom = Math.Min(bottom, control.Top);
                Location = new Point(form.ClientSize.Width - Width - UiPaint.Px(UiSpace.S24), bottom - Height - UiPaint.Px(UiSpace.S16));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (_palette == null) return;
                Graphics graphics = e.Graphics;
                UiPaint.Smooth(graphics);
                Color fill = _palette.Panel;
                Color border = _tone == StatusTone.Neutral || _tone == StatusTone.Success ? _palette.ControlBorder : _palette.ToneBorder(_tone);
                graphics.Clear(fill);
                UiPaint.FillRing(graphics, new RectangleF(0f, 0f, Width, Height), UiRadius.Card * UiPaint.Scale, Math.Max(1f, (float)Math.Floor(UiPaint.Scale)), border);
                // Tone icon: a filled circle with a check, an exclamation mark, or an "i".
                float icon = UiSize.Icon * UiPaint.Scale;
                float left = UiSpace.S16 * UiPaint.Scale;
                float top = (Height - icon) / 2f;
                Color toneColor = _tone == StatusTone.Neutral ? _palette.Accent : _palette.ToneForeground(_tone);
                using (SolidBrush brush = new SolidBrush(toneColor)) graphics.FillEllipse(brush, left, top, icon, icon);
                using (Pen glyph = new Pen(_palette.Panel, 1.6f * UiPaint.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float s = icon / 16f;
                    if (_tone == StatusTone.Success)
                        graphics.DrawLines(glyph, new[] { new PointF(left + 4.5f * s, top + 8.3f * s), new PointF(left + 7f * s, top + 10.6f * s), new PointF(left + 11.5f * s, top + 5.6f * s) });
                    else if (_tone == StatusTone.Neutral)
                    {
                        graphics.DrawLine(glyph, left + 8f * s, top + 7.2f * s, left + 8f * s, top + 11.5f * s);
                        graphics.DrawLine(glyph, left + 8f * s, top + 4.6f * s, left + 8f * s, top + 4.7f * s);
                    }
                    else
                    {
                        graphics.DrawLine(glyph, left + 8f * s, top + 4.3f * s, left + 8f * s, top + 8.8f * s);
                        graphics.DrawLine(glyph, left + 8f * s, top + 11.4f * s, left + 8f * s, top + 11.5f * s);
                    }
                }
                int textLeft = UiPaint.Px(UiSpace.S16 + UiSize.Icon + UiSpace.S12);
                Rectangle textBounds = new Rectangle(textLeft, 0, Width - textLeft - UiPaint.Px(UiSpace.S16), Height);
                TextRenderer.DrawText(graphics, Text, _font, textBounds, _palette.Foreground,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>
    /// A styled, centered decision dialog in the app's palette, used instead of the native message box.
    /// Laid out directly in device pixels (no auto-scaling), so it is created ready to show at any DPI.
    /// </summary>
    internal static class RelayDialog
    {
        /// <summary>Asks a yes/no question. Returns true only for the confirm button. Escape and the close box cancel.</summary>
        public static bool Confirm(IWin32Window owner, string title, string message, string confirm, string cancel, bool destructive)
        {
            using (Form dialog = Create(owner, title, message, confirm, cancel, destructive))
                return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        /// <summary>Shows a notice that needs acknowledging, for when no Bubblecast window is open to hold a toast.</summary>
        public static void Inform(IWin32Window owner, string title, string message)
        {
            using (Form dialog = Create(owner, title, message, "OK", null, false))
                dialog.ShowDialog(owner);
        }

        internal static Form Create(IWin32Window owner, string title, string message, string confirm, string cancel, bool destructive)
        {
            RelayPalette palette = RelayPalette.Current();
            UiFonts fonts = new UiFonts();
            Form dialog = new Form
            {
                Text = "Bubblecast",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowIcon = false,
                ShowInTaskbar = owner == null,
                StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
                AutoScaleMode = AutoScaleMode.None,
                Font = fonts.Body,
                KeyPreview = true
            };
            dialog.Disposed += delegate { fonts.Dispose(); };

            int pad = UiPaint.Px(UiSpace.S24);
            int textWidth = UiPaint.Px(400);
            TableLayoutPanel root = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(pad, pad, pad, pad),
                Margin = Padding.Empty,
                Tag = UiRole.Surface,
                Location = Point.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label heading = new Label { Text = title, AutoSize = true, MaximumSize = new Size(textWidth, 0), Font = fonts.Section, UseMnemonic = false, Margin = new Padding(0, 0, 0, UiPaint.Px(UiSpace.S8)), Tag = UiRole.Body };
            Label body = new Label { Text = message, AutoSize = true, MaximumSize = new Size(textWidth, 0), MinimumSize = new Size(textWidth, 0), Font = fonts.Body, UseMnemonic = false, Margin = new Padding(0, 0, 0, UiPaint.Px(UiSpace.S24)), Tag = UiRole.Muted };
            root.Controls.Add(heading, 0, 0);
            root.Controls.Add(body, 0, 1);

            FlowLayoutPanel buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Dock = DockStyle.Fill, WrapContents = false };
            RelayButton ok = new RelayButton(confirm, destructive ? ButtonKind.Destructive : ButtonKind.Primary) { Font = fonts.Body, DialogResult = DialogResult.OK, Margin = Padding.Empty };
            buttons.Controls.Add(ok);
            RelayButton no = null;
            if (cancel != null)
            {
                no = new RelayButton(cancel, ButtonKind.Secondary) { Font = fonts.Body, DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, UiPaint.Px(UiSpace.S8), 0) };
                buttons.Controls.Add(no);
            }
            root.Controls.Add(buttons, 0, 2);
            dialog.Controls.Add(root);
            dialog.AcceptButton = ok;
            dialog.CancelButton = no ?? ok;
            dialog.ClientSize = root.GetPreferredSize(Size.Empty);
            dialog.BackColor = palette.Panel;
            UiLayout.ApplyPalette(root, palette, palette.Panel);
            dialog.HandleCreated += delegate { NativeTheme.Apply(dialog, palette); };
            // A risky choice starts on the safe button.
            dialog.Shown += delegate { (destructive && no != null ? (Control)no : ok).Focus(); };
            return dialog;
        }
    }

    /// <summary>Layout helpers shared by the Settings window and Setup.</summary>
    internal static class UiLayout
    {
        internal static void ApplyTheme(Form form, RelayPalette palette)
        {
            form.SuspendLayout();
            form.BackColor = palette.Page;
            form.ForeColor = palette.Foreground;
            foreach (Control child in form.Controls)
                ApplyPalette(child, palette, palette.Page);
            form.ResumeLayout(true);
            if (form.IsHandleCreated)
                NativeTheme.Apply(form, palette);
            form.Invalidate(true);
        }

        internal static void ApplyPalette(Control control, RelayPalette palette, Color inherited)
        {
            Color childBackground;
            IThemed themed = control as IThemed;
            if (themed != null)
                childBackground = themed.ApplyPalette(palette, inherited);
            else
            {
                UiRole role = control.Tag is UiRole ? (UiRole)control.Tag : UiRole.None;
                childBackground = role == UiRole.Page ? palette.Page : role == UiRole.Chrome ? palette.Chrome : role == UiRole.Surface ? palette.Panel : inherited;
                control.BackColor = childBackground;
                control.ForeColor = role == UiRole.Muted ? palette.MutedForeground : palette.Foreground;
            }
            foreach (Control child in control.Controls)
                ApplyPalette(child, palette, childBackground);
        }

        internal static TableLayoutPanel NewStack()
        {
            TableLayoutPanel stack = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            return stack;
        }

        internal static void AddRow(TableLayoutPanel table, Control control)
        {
            int row = table.RowStyles.Count;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowCount = row + 1;
            table.Controls.Add(control, 0, row);
        }

        internal static Label MakeText(string text, UiRole role, Font font, Padding margin)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = font,
                Tag = role,
                UseMnemonic = false,
                Margin = margin,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
        }

        /// <summary>A field label: body-size, strong, 8 px above its field.</summary>
        internal static void AddLabel(TableLayoutPanel table, string text, UiFonts fonts)
        {
            AddRow(table, MakeText(text, UiRole.Body, fonts.BodyStrong, new Padding(0, 0, 0, UiSpace.S8)));
        }

        /// <summary>Help under a field: secondary size, 4 px below the field and 12 px before the next row.</summary>
        internal static Label AddHelp(TableLayoutPanel table, string text, UiFonts fonts)
        {
            Label help = MakeText(text, UiRole.Muted, fonts.Secondary, new Padding(0, UiSpace.S4, 0, UiSpace.S12));
            AddRow(table, help);
            return help;
        }

        internal static void AddSeparator(TableLayoutPanel table)
        {
            AddRow(table, new Hairline { Margin = new Padding(0, 0, 0, UiSpace.S12) });
        }

        internal static CardPanel NewCard(string title, string description, UiFonts fonts)
        {
            CardPanel card = new CardPanel();
            AddRow(card, MakeText(title, UiRole.Body, fonts.Section, new Padding(0, 0, 0, UiSpace.S4)));
            AddRow(card, MakeText(description, UiRole.Muted, fonts.Secondary, new Padding(0, 0, 0, UiSpace.S16)));
            return card;
        }

        /// <summary>A field that fills the row, with standard-height buttons beside it.</summary>
        internal static TableLayoutPanel InlineRow(Control fill, params Control[] trailing)
        {
            TableLayoutPanel row = new TableLayoutPanel
            {
                ColumnCount = 1 + trailing.Length,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fill.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            fill.Margin = Padding.Empty;
            row.Controls.Add(fill, 0, 0);
            for (int index = 0; index < trailing.Length; index++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                trailing[index].Anchor = AnchorStyles.None;
                trailing[index].Margin = new Padding(UiSpace.S8, 0, 0, 0);
                row.Controls.Add(trailing[index], index + 1, 0);
            }
            return row;
        }

        /// <summary>
        /// Title over description on the left, a switch or compact button on the right. The text column
        /// keeps a minimum width and wraps, so a label is never squeezed out by its control at any DPI.
        /// </summary>
        internal static TableLayoutPanel ActionRow(string title, string description, Control action, UiFonts fonts)
        {
            TableLayoutPanel row = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, UiSpace.S12),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label titleLabel = MakeText(title, UiRole.Body, fonts.BodyStrong, new Padding(0, 0, 0, UiSpace.S4));
            Label descriptionLabel = MakeText(description, UiRole.Muted, fonts.Secondary, Padding.Empty);
            titleLabel.MinimumSize = new Size(140, 0);
            descriptionLabel.MinimumSize = new Size(140, 0);
            action.Anchor = AnchorStyles.Right;
            action.Margin = new Padding(UiSpace.S16, 0, 0, 0);
            row.Controls.Add(titleLabel, 0, 0);
            row.Controls.Add(descriptionLabel, 0, 1);
            row.Controls.Add(action, 1, 0);
            row.SetRowSpan(action, 2);
            CheckBox toggle = action as CheckBox;
            if (toggle != null)
            {
                if (String.IsNullOrEmpty(toggle.AccessibleName)) toggle.AccessibleName = title;
                toggle.AccessibleDescription = description;
                EventHandler flip = delegate
                {
                    if (!toggle.Enabled) return;
                    toggle.Checked = !toggle.Checked;
                    toggle.Focus();
                };
                titleLabel.Click += flip;
                descriptionLabel.Click += flip;
            }
            return row;
        }

        /// <summary>
        /// The window header shared by Settings and Setup: the Chrome-colored bar under the title bar with
        /// the brand mark, name and subtitle on the left and any trailing controls on the right.
        /// </summary>
        internal static Panel Header(UiFonts fonts, Image mark, string subtitle, params Control[] trailing)
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = UiSize.Logo + UiSpace.S16 * 2 + 1, Tag = UiRole.Chrome };
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 + trailing.Length, RowCount = 1, Padding = new Padding(UiSpace.S24, 0, UiSpace.S24, 0), Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            PictureBox logo = new PictureBox
            {
                Image = mark,
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(UiSize.Logo, UiSize.Logo),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, UiSpace.S12, 0),
                AccessibleRole = AccessibleRole.Graphic,
                AccessibleName = "Bubblecast"
            };
            TableLayoutPanel titleStack = NewStack();
            titleStack.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            AddRow(titleStack, MakeText("Bubblecast", UiRole.Body, fonts.Section, Padding.Empty));
            Label subtitleLabel = MakeText(subtitle, UiRole.Muted, fonts.Secondary, Padding.Empty);
            subtitleLabel.AutoEllipsis = true;
            AddRow(titleStack, subtitleLabel);
            layout.Controls.Add(logo, 0, 0);
            layout.Controls.Add(titleStack, 1, 0);
            for (int index = 0; index < trailing.Length; index++)
            {
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                trailing[index].Anchor = AnchorStyles.Right;
                trailing[index].Margin = new Padding(UiSpace.S12, 0, 0, 0);
                layout.Controls.Add(trailing[index], 2 + index, 0);
            }
            header.Controls.Add(layout);
            header.Controls.Add(new Hairline { Dock = DockStyle.Bottom });
            return header;
        }

        /// <summary>
        /// The window footer shared by Settings and Setup: a full-width Chrome bar with status on the left
        /// and standard-height actions side by side on the right (the primary action last).
        /// </summary>
        internal static Panel Footer(Control status, params Control[] actions)
        {
            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = UiSize.Control + UiSpace.S16 * 2 + 1, Tag = UiRole.Chrome };
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 + actions.Length, RowCount = 1, Padding = new Padding(UiSpace.S24, 0, UiSpace.S24, 0), Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            status.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            layout.Controls.Add(status, 0, 0);
            for (int index = 0; index < actions.Length; index++)
            {
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                actions[index].Anchor = AnchorStyles.Right;
                actions[index].Margin = new Padding(UiSpace.S8, 0, 0, 0);
                layout.Controls.Add(actions[index], 1 + index, 0);
            }
            footer.Controls.Add(layout);
            footer.Controls.Add(new Hairline { Dock = DockStyle.Top });
            return footer;
        }

        /// <summary>Re-applies the palette when Windows' theme, contrast or accent setting changes while the window is open.</summary>
        internal static void FollowSystemTheme(Form form, Action<RelayPalette> apply)
        {
            UserPreferenceChangedEventHandler changed = delegate(object sender, UserPreferenceChangedEventArgs args)
            {
                if (args.Category != UserPreferenceCategory.General && args.Category != UserPreferenceCategory.Color &&
                    args.Category != UserPreferenceCategory.Accessibility && args.Category != UserPreferenceCategory.VisualStyle)
                    return;
                if (form.IsDisposed || !form.IsHandleCreated) return;
                form.BeginInvoke((MethodInvoker)delegate { if (!form.IsDisposed) apply(RelayPalette.Current()); });
            };
            SystemEvents.UserPreferenceChanged += changed;
            form.FormClosed += delegate { SystemEvents.UserPreferenceChanged -= changed; };
        }
    }
}
