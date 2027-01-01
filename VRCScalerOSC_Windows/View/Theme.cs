using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VRCScalerOSC_Windows
{
    /// <summary>Colours of the Windows version, see Docs/UI_SPEC.md.</summary>
    internal static class Theme
    {
        // In high contrast mode the user's system colours must be kept.
        private static bool HighContrast => SystemInformation.HighContrast;

        public static bool IsDark { get; private set; }
        public static bool IsSystemDark => Application.SystemColorMode == SystemColorMode.Dark;

        public static Color Window => Pick(0xF3F3F3, 0x202020, SystemColors.Control);
        public static Color Card => Pick(0xFFFFFF, 0x2B2B2B, SystemColors.Control);
        public static Color Border => Pick(0xD1D1D1, 0x4A4A4A, SystemColors.ControlText);
        public static Color Track => Pick(0xE5E5E5, 0x454545, SystemColors.Control);
        public static Color Accent => Pick(0x0067C0, 0x60CDFF, SystemColors.Highlight);
        public static Color OnAccent => Pick(0xFFFFFF, 0x000000, SystemColors.HighlightText);
        public static Color Danger => Pick(0xC42B1C, 0xFF9EB8, SystemColors.ControlText);
        public static Color SecondaryText => Pick(0x5F5F5F, 0xBDBDBD, SystemColors.ControlText);
        // Not SystemColors.Window: a text box keeps its old brush when it is given the same system colour again.
        public static Color Field => Pick(0xFFFFFF, 0x323232, SystemColors.Window);
        public static Color InvalidField => Pick(0xFFB6C1, 0x6B2B2B, SystemColors.Window);

        private static Color Pick(int light, int dark, Color highContrast)
            => HighContrast ? highContrast : Rgb(light, dark);

        private static Color Rgb(int light, int dark)
            => Color.FromArgb(255, Color.FromArgb(IsDark ? dark : light));

        /// <summary>Selects the colours. For a window that is already open, call <see cref="UpdateWindow"/> after it.</summary>
        public static void SetDark(bool dark)
        {
            IsDark = dark;
            Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
        }
        /// <summary>
        /// Changes the title bar and the input fields of an open window, which WinForms only colours when it creates them.
        /// Creating them again would lose their text and the bindings of hidden controls.
        /// </summary>
        public static void UpdateWindow(Form form)
        {
            const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
            int dark = IsDark ? 1 : 0;
            _ = DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            UpdateFields(form);
            form.Invalidate(true);
        }

        private static void UpdateFields(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                // A control without a handle gets the right colours when it is created.
                if (control.IsHandleCreated && control is ComboBox or TextBox or CheckBox)
                {
                    _ = SetWindowTheme(control.Handle, !IsDark ? null : control is CheckBox ? "DarkMode_Explorer" : "DarkMode_CFD", null);
                    ComboBoxInfo info = new() { Size = Marshal.SizeOf<ComboBoxInfo>() };
                    if (control is ComboBox && GetComboBoxInfo(control.Handle, ref info))
                    {
                        _ = SetWindowTheme(info.List, IsDark ? "DarkMode_Explorer" : null, null);
                    }
                }
                UpdateFields(control);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboBoxInfo
        {
            public int Size;
            public Rectangle Item, Button;
            public int ButtonState;
            public IntPtr Combo, Edit, List;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string? application, string? idList);
        [DllImport("user32.dll")]
        private static extern bool GetComboBoxInfo(IntPtr window, ref ComboBoxInfo info);

        /// <summary>The same picture with black and white exchanged.</summary>
        public static Bitmap Invert(Image image)
        {
            Bitmap result = new(image.Width, image.Height);
            using Graphics g = Graphics.FromImage(result);
            using ImageAttributes attributes = new();
            attributes.SetColorMatrix(new ColorMatrix([[-1, 0, 0, 0, 0], [0, -1, 0, 0, 0], [0, 0, -1, 0, 0], [0, 0, 0, 1, 0], [1, 1, 1, 0, 1]]));
            g.DrawImage(image, new Rectangle(Point.Empty, image.Size), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
            return result;
        }

        /// <summary>Gives all buttons below the control the normal style.</summary>
        public static void StyleButtons(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Button button) StyleButton(button);
                else StyleButtons(control);
            }
        }

        private static void StyleButton(Button button)
        {
            if (HighContrast) return;
            // A button keeps the painter of the mode it was first shown in, until another style has been used.
            button.FlatStyle = FlatStyle.Standard;
            _ = button.GetPreferredSize(Size.Empty);
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Rgb(0xFBFBFB, 0x373737);
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.MouseOverBackColor = Rgb(0xE5F1FB, 0x454545);
            button.FlatAppearance.MouseDownBackColor = Rgb(0xCCE4F7, 0x2F4A63);
        }

        public static void StylePrimary(Button button)
        {
            if (HighContrast) return;
            button.BackColor = Accent;
            button.ForeColor = OnAccent;
            button.FlatAppearance.BorderColor = Accent;
            button.FlatAppearance.MouseOverBackColor = Rgb(0x1F7ACC, 0x85D9FF);
            button.FlatAppearance.MouseDownBackColor = Rgb(0x00539C, 0x46A9D8);
        }
    }

    /// <summary>A group box drawn as a flat card with its title inside.</summary>
    public class CardBox : GroupBox
    {
        [DefaultValue(true)]
        public bool ShowBorder { get; set; } = true;

        public CardBox()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        public override Rectangle DisplayRectangle
        {
            get
            {
                int title = Text.Length == 0 ? 0 : Font.Height + 2;
                return new Rectangle(Padding.Left, Padding.Top + title,
                    Math.Max(0, Width - Padding.Horizontal), Math.Max(0, Height - Padding.Vertical - title));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            if (ShowBorder)
            {
                using Pen pen = new(Theme.Border);
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            if (Text.Length > 0)
            {
                using Font bold = new(Font, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, Text, bold, new Point(Padding.Left, Padding.Top), ForeColor, TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>A thin flat progress bar, 0 to 100.</summary>
    public class FlatProgressBar : Control
    {
        private int _value;

        public FlatProgressBar()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = false;
            AccessibleRole = AccessibleRole.ProgressBar;
        }

        [DefaultValue(0)]
        public int Value
        {
            get => _value;
            set
            {
                value = Math.Clamp(value, 0, 100);
                if (_value == value) return;
                _value = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using SolidBrush track = new(Theme.Track);
            using SolidBrush bar = new(Theme.Accent);
            e.Graphics.FillRectangle(track, ClientRectangle);
            e.Graphics.FillRectangle(bar, 0, 0, Width * _value / 100, Height);
        }
    }

    /// <summary>A button that shows the mode it switches to: a moon while light, a sun while dark.</summary>
    public class ThemeButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            SmoothingMode smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Math.Min(Width, Height) * 0.28f;
            float x = (Width - 1) / 2f;
            float y = (Height - 1) / 2f;
            using SolidBrush brush = new(Enabled ? ForeColor : SystemColors.GrayText);
            if (!Theme.IsDark)
            {
                // A disc with a second disc cut out at the upper right.
                const float axis = -45f, tip = 54.7f, innerTip = 84.6f;
                float innerR = r * 0.82f;
                float offset = r * 0.5f * MathF.Sqrt(0.5f);
                using GraphicsPath moon = new();
                moon.AddArc(x - r, y - r, 2 * r, 2 * r, axis + tip, 360 - 2 * tip);
                moon.AddArc(x + offset - innerR, y - offset - innerR, 2 * innerR, 2 * innerR, axis - innerTip, 2 * innerTip - 360);
                moon.CloseFigure();
                g.FillPath(brush, moon);
            }
            else
            {
                float core = r * 0.5f;
                g.FillEllipse(brush, x - core, y - core, 2 * core, 2 * core);
                using Pen pen = new(brush.Color, r * 0.16f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                for (int i = 0; i < 8; i++)
                {
                    (float sin, float cos) = MathF.SinCos(i * MathF.PI / 4);
                    g.DrawLine(pen, x + cos * r * 0.75f, y + sin * r * 0.75f, x + cos * r, y + sin * r);
                }
            }
            g.SmoothingMode = smoothing;
        }
    }

    /// <summary>A button with the usual sign for languages, readable whatever language is shown.</summary>
    public class LanguageButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Drawn on a 24 x 24 grid, the same lines as in the Linux version.
            float scale = Math.Min(Width, Height) * 0.68f / 24;
            g.TranslateTransform((Width - 1) / 2f - 12 * scale, (Height - 1) / 2f - 12 * scale);
            g.ScaleTransform(scale, scale);
            using Pen pen = new(Enabled ? ForeColor : SystemColors.GrayText, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLine(pen, 8, 2.5f, 8, 5.5f);
            g.DrawLine(pen, 2, 5.5f, 14, 5.5f);
            g.DrawBezier(pen, 11.2f, 5.5f, 10.2f, 9.5f, 7, 12.8f, 2.8f, 14.8f);
            g.DrawBezier(pen, 4.8f, 5.5f, 5.8f, 9, 8.2f, 11.8f, 10.8f, 13.6f);
            g.DrawLines(pen, [new PointF(12, 21.5f), new PointF(16.8f, 10), new PointF(21.6f, 21.5f)]);
            g.DrawLine(pen, 13.7f, 17.6f, 19.9f, 17.6f);
            g.Restore(state);
        }
    }
}
