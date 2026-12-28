using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ZplLabelLite
{
    /// <summary>统一的颜色、字体与圆角绘制工具。</summary>
    internal static class Theme
    {
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentDark = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentPressed = Color.FromArgb(23, 64, 180);
        public static readonly Color AccentSoft = Color.FromArgb(239, 245, 255);
        public static readonly Color AccentSoft2 = Color.FromArgb(220, 234, 254);

        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color SubtleText = Color.FromArgb(51, 65, 85);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color LightMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color Border = Color.FromArgb(203, 213, 225);

        public static readonly Color SoftBorder = Color.FromArgb(229, 235, 243);
        public static readonly Color InputBorder = Color.FromArgb(220, 227, 238);

        public static readonly Color ListBg = Color.FromArgb(247, 249, 252);
        public static readonly Color Surface = Color.White;
        public static readonly Color ThumbBg = Color.FromArgb(241, 245, 249);
        public static readonly Color ThumbBorder = Color.FromArgb(226, 232, 240);

        public static readonly Color Success = Color.FromArgb(22, 163, 74);
        public static readonly Color Error = Color.FromArgb(220, 38, 38);
        public static readonly Color Warn = Color.FromArgb(217, 119, 6);
        public static readonly Color ErrorSoft = Color.FromArgb(254, 242, 242);
        public static readonly Color ErrorBorder = Color.FromArgb(254, 202, 202);

        public static readonly Font Ui75 = MakeFont(7.5f, FontStyle.Regular);
        public static readonly Font Ui8 = MakeFont(8f, FontStyle.Regular);
        public static readonly Font Ui85 = MakeFont(8.5f, FontStyle.Regular);
        public static readonly Font Ui9 = MakeFont(9f, FontStyle.Regular);
        public static readonly Font Ui10 = MakeFont(10f, FontStyle.Regular);
        public static readonly Font Ui105 = MakeFont(10.5f, FontStyle.Regular);
        public static readonly Font Bold85 = MakeFont(8.5f, FontStyle.Bold);
        public static readonly Font Bold9 = MakeFont(9f, FontStyle.Bold);
        public static readonly Font Bold10 = MakeFont(10f, FontStyle.Bold);
        public static readonly Font Bold115 = MakeFont(11.5f, FontStyle.Bold);

        /// <summary>
        /// 输入框专用字体：优先选字形在行高内垂直居中的中文字体。
        /// 雅黑的行高偏大、字面偏下，选中时文字会贴着高亮底边。
        /// </summary>
        public static readonly Font Input105 = MakeInputFont(10.5f);

        private static Font MakeInputFont(float size)
        {
            string[] candidates = new string[]
            {
                "等线",
                "DengXian",
                "黑体",
                "SimHei",
                "Segoe UI",
                "Microsoft JhengHei UI"
            };

            string family = null;
            try
            {
                FontFamily[] installed = FontFamily.Families;
                for (int c = 0; c < candidates.Length && family == null; c++)
                {
                    for (int i = 0; i < installed.Length; i++)
                    {
                        if (string.Equals(installed[i].Name, candidates[c], StringComparison.OrdinalIgnoreCase))
                        {
                            family = installed[i].Name;
                            break;
                        }
                    }
                }
            }
            catch
            {
                // 忽略字体枚举失败
            }

            if (family == null)
            {
                family = LabelRenderer.UiFontFamily;
            }

            try
            {
                return new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch
            {
                return new Font(FontFamily.GenericSansSerif, size, FontStyle.Regular, GraphicsUnit.Point);
            }
        }

        private static Font MakeFont(float size, FontStyle style)
        {
            try
            {
                return new Font(LabelRenderer.UiFontFamily, size, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
            }
        }

        public static GraphicsPath Round(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2f;
            if (diameter > rect.Width)
            {
                diameter = rect.Width;
            }
            if (diameter > rect.Height)
            {
                diameter = rect.Height;
            }
            if (diameter <= 0f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180f, 90f);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270f, 90f);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Color color)
        {
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return;
            }
            using (GraphicsPath path = Round(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRound(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return;
            }
            RectangleF inner = new RectangleF(
                rect.X + width / 2f,
                rect.Y + width / 2f,
                Math.Max(0f, rect.Width - width),
                Math.Max(0f, rect.Height - width));
            using (GraphicsPath path = Round(inner, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>圆角按钮，支持主按钮 / 次要按钮 / 图标按钮。</summary>
    internal sealed class RoundedButton : Control
    {
        public Color SurfaceColor = Color.White;
        public Color NormalBack = Color.White;
        public Color HoverBack = Color.FromArgb(246, 249, 254);
        public Color PressedBack = Color.FromArgb(237, 243, 252);
        public Color DisabledBack = Color.FromArgb(244, 246, 250);

        public Color NormalFore = Theme.Text;
        public Color HoverFore = Theme.Text;
        public Color DisabledFore = Color.FromArgb(170, 180, 194);

        public Color BorderColor = Theme.SoftBorder;
        public bool ShowBorder = true;
        public float BorderWidth = 1f;
        public float Radius = 8f;
        public bool ShowFocusCue = true;

        private bool hover;
        private bool pressed;

        public RoundedButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            BackColor = Color.White;
            Font = Theme.Ui9;
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(80, 30);
        }

        public void MakePrimary()
        {
            NormalBack = Theme.Accent;
            HoverBack = Theme.AccentDark;
            PressedBack = Theme.AccentPressed;
            DisabledBack = Color.FromArgb(190, 201, 216);
            NormalFore = Color.White;
            HoverFore = Color.White;
            DisabledFore = Color.FromArgb(247, 249, 252);
            ShowBorder = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);

            Color back = !Enabled
                ? DisabledBack
                : pressed
                    ? PressedBack
                    : hover ? HoverBack : NormalBack;
            Color fore = !Enabled
                ? DisabledFore
                : hover ? HoverFore : NormalFore;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, rect, Radius, back);
            if (ShowBorder)
            {
                Theme.DrawRound(g, rect, Radius, BorderColor, BorderWidth);
            }

            Rectangle textRect = new Rectangle(3, 0, Width - 6, Height);
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                textRect,
                fore,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine);

            if (Focused && ShowFocusCue && Enabled)
            {
                using (Pen pen = new Pen(Color.FromArgb(150, fore), 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    Rectangle focusRect = new Rectangle(4, 4, Width - 9, Height - 9);
                    g.DrawRectangle(pen, focusRect);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                pressed = true;
                Invalidate();
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                pressed = false;
                Invalidate();
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyUp(e);
        }
    }

    /// <summary>圆角白卡片，当前编辑项用主色描边。</summary>
    internal sealed class CardPanel : Panel
    {
        public Color SurfaceColor = Theme.ListBg;
        public bool Active;

        public CardPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(SurfaceColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, new RectangleF(rect.X, rect.Y + 1f, rect.Width, rect.Height), 8f, Color.FromArgb(12, 15, 23, 42));
            Theme.FillRound(g, rect, 8f, Color.White);
            Theme.DrawRound(g, rect, 8f, Active ? Theme.Accent : Theme.SoftBorder, Active ? 1.5f : 1f);
        }
    }

    /// <summary>三选一的分段控件，用来替代下拉框切换文字样式。</summary>
    internal sealed class SegmentControl : Control
    {
        public Color SurfaceColor = Color.White;
        public string[] Items = new string[0];

        private int selectedIndex;
        private int hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentControl()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            BackColor = Color.White;
            Font = Theme.Ui8;
            Cursor = Cursors.Hand;
            Size = new Size(138, 24);
            TabStop = false;
        }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int next = value;
                if (next < 0)
                {
                    next = 0;
                }
                if (Items.Length > 0 && next >= Items.Length)
                {
                    next = Items.Length - 1;
                }
                if (next == selectedIndex)
                {
                    return;
                }
                selectedIndex = next;
                Invalidate();
                if (SelectedIndexChanged != null)
                {
                    SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        private int SegmentWidth
        {
            get { return Items.Length == 0 ? Width : (Width - 4) / Items.Length; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);

            RectangleF track = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, track, 6f, Theme.ThumbBg);

            if (Items.Length == 0)
            {
                return;
            }

            int segWidth = SegmentWidth;
            for (int i = 0; i < Items.Length; i++)
            {
                RectangleF seg = new RectangleF(2f + i * segWidth, 2f, segWidth, Height - 4f);
                if (i == selectedIndex)
                {
                    Theme.FillRound(g, seg, 5f, Color.White);
                    Theme.DrawRound(g, seg, 5f, Theme.ThumbBorder, 1f);
                    TextRenderer.DrawText(
                        g,
                        Items[i],
                        Theme.Bold85,
                        Rectangle.Round(seg),
                        Theme.Accent,
                        TextFormatFlags.HorizontalCenter |
                        TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPadding |
                        TextFormatFlags.NoPrefix);
                }
                else
                {
                    Color fore = i == hoverIndex ? Theme.SubtleText : Theme.Muted;
                    TextRenderer.DrawText(
                        g,
                        Items[i],
                        Theme.Ui8,
                        Rectangle.Round(seg),
                        fore,
                        TextFormatFlags.HorizontalCenter |
                        TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPadding |
                        TextFormatFlags.NoPrefix);
                }
            }

            if (Focused)
            {
                Theme.DrawRound(g, new RectangleF(2f, 2f, Width - 4f, Height - 4f), 5f, Theme.Accent, 1f);
            }
        }

        private int HitTest(int x)
        {
            if (Items.Length == 0)
            {
                return -1;
            }
            int segWidth = SegmentWidth;
            if (segWidth <= 0)
            {
                return -1;
            }
            int index = (x - 2) / segWidth;
            if (index < 0)
            {
                index = 0;
            }
            if (index >= Items.Length)
            {
                index = Items.Length - 1;
            }
            return index;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int index = HitTest(e.X);
            if (index != hoverIndex)
            {
                hoverIndex = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                SelectedIndex = HitTest(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left)
            {
                SelectedIndex = selectedIndex - 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                SelectedIndex = selectedIndex + 1;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>小号圆角标签，用于计数、类型等提示。</summary>
    internal sealed class PillLabel : Control
    {
        public Color SurfaceColor = Color.White;
        public Color FillColor = Color.FromArgb(238, 242, 247);
        public Color TextColor = Theme.Muted;
        public Color BorderColor = Color.Transparent;
        public int PadX = 10;

        public PillLabel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.White;
            Font = Theme.Ui8;
            Size = new Size(44, 22);
        }

        public void Fit()
        {
            Width = TextRenderer.MeasureText(Text, Font).Width + PadX * 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, rect, Height / 2f, FillColor);
            if (BorderColor.A > 0)
            {
                Theme.DrawRound(g, rect, Height / 2f, BorderColor, 1f);
            }
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height),
                TextColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }
    }

    /// <summary>带状态圆点的状态文字。</summary>
    internal sealed class StatusView : Control
    {
        public Color DotColor = Theme.LightMuted;

        public StatusView()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.White;
            Font = Theme.Ui85;
            ForeColor = Theme.Muted;
            Height = 20;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            using (SolidBrush brush = new SolidBrush(DotColor))
            {
                g.FillEllipse(brush, 2, (Height - 6) / 2, 6, 6);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(16, 0, Width - 16, Height),
                ForeColor,
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine);
        }
    }

    /// <summary>紧凑的“标签 + 数值 + 加减”步进控件，用于字号、条码宽度等。</summary>
    internal sealed class Stepper : Control
    {
        public Color SurfaceColor = Color.White;
        public string LabelText = "";
        public string Suffix = "";
        public double Minimum;
        public double Maximum = 100;
        public double Step = 1;
        public int Decimals;

        private const int ZoneWidth = 19;

        private double value;
        private int hoverZone = -1;
        private Timer repeatTimer;
        private int repeatZone = -1;

        public event EventHandler ValueChanged;

        public Stepper()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.White;
            Font = Theme.Ui8;
            Size = new Size(90, 24);
            Cursor = Cursors.Hand;
            TabStop = false;

            repeatTimer = new Timer();
            repeatTimer.Interval = 90;
            repeatTimer.Tick += delegate
            {
                repeatTimer.Interval = 90;
                Adjust(repeatZone);
            };
        }

        public double Value
        {
            get { return value; }
            set { SetValue(value, true); }
        }

        public void SetValue(double v, bool raise)
        {
            if (v < Minimum)
            {
                v = Minimum;
            }
            if (v > Maximum)
            {
                v = Maximum;
            }
            if (Math.Abs(v - value) < 0.0001)
            {
                return;
            }
            value = v;
            Invalidate();
            if (raise && ValueChanged != null)
            {
                ValueChanged(this, EventArgs.Empty);
            }
        }

        public void SetValueSilent(double v)
        {
            SetValue(v, false);
        }

        private string FormattedValue()
        {
            string format = Decimals <= 0 ? "0" : Decimals == 1 ? "0.#" : "0.##";
            return value.ToString(format);
        }

        private int ZoneAt(int x)
        {
            if (x < ZoneWidth)
            {
                return 0;
            }
            if (x > Width - ZoneWidth)
            {
                return 1;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurfaceColor);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, rect, 6f, Color.FromArgb(248, 250, 253));
            Theme.DrawRound(g, rect, 6f, Color.FromArgb(228, 234, 243), 1f);

            bool canMinus = value > Minimum;
            bool canPlus = value < Maximum;

            if (hoverZone == 0 && canMinus)
            {
                Theme.FillRound(g, new RectangleF(1f, 1f, ZoneWidth - 1f, Height - 2f), 5f, Theme.AccentSoft);
            }
            if (hoverZone == 1 && canPlus)
            {
                Theme.FillRound(g, new RectangleF(Width - ZoneWidth, 1f, ZoneWidth - 1f, Height - 2f), 5f, Theme.AccentSoft);
            }

            Color minusColor = canMinus ? Theme.Muted : Color.FromArgb(201, 210, 222);
            Color plusColor = canPlus ? Theme.Muted : Color.FromArgb(201, 210, 222);

            TextRenderer.DrawText(
                g,
                "−",
                Theme.Ui10,
                new Rectangle(0, 0, ZoneWidth, Height),
                minusColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(
                g,
                "+",
                Theme.Ui10,
                new Rectangle(Width - ZoneWidth, 0, ZoneWidth, Height),
                plusColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);

            string text = LabelText.Length > 0
                ? LabelText + " " + FormattedValue() + Suffix
                : FormattedValue() + Suffix;
            TextRenderer.DrawText(
                g,
                text,
                Theme.Ui8,
                new Rectangle(ZoneWidth, 0, Width - ZoneWidth * 2, Height),
                Theme.SubtleText,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine);
        }

        private void Adjust(int zone)
        {
            if (zone < 0)
            {
                return;
            }
            SetValue(value + (zone == 1 ? Step : -Step), true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int zone = ZoneAt(e.X);
            if (zone != hoverZone)
            {
                hoverZone = zone;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverZone = -1;
            StopRepeat();
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int zone = ZoneAt(e.X);
                if (zone >= 0)
                {
                    hoverZone = zone;
                    Adjust(zone);
                    repeatZone = zone;
                    repeatTimer.Interval = 380;
                    repeatTimer.Start();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            StopRepeat();
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            StopRepeat();
            base.OnMouseCaptureChanged(e);
        }

        private void StopRepeat()
        {
            repeatZone = -1;
            if (repeatTimer != null)
            {
                repeatTimer.Stop();
                repeatTimer.Interval = 90;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && repeatTimer != null)
            {
                repeatTimer.Dispose();
                repeatTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
