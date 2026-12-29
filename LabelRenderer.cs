using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;

namespace ZplLabelLite
{
    internal enum LabelItemKind
    {
        Text = 0,
        Barcode = 1,
        Qr = 2
    }

    internal enum LabelAlign
    {
        Left = 0,
        Center = 1,
        Right = 2
    }

    internal sealed class LabelItem
    {
        public LabelItemKind Kind;
        public string Text;
        public string Caption; // 说明文本（可选，显示在二维码/条码下方）
        public bool CaptionBold; // 说明文本加粗
        public bool ShowBarcodeContent; // 条码下方是否显示原始内容
        public bool SizeLocked; // 手动锁定尺寸，不参与自动缩放
        internal string QrCacheText;
        internal int QrCacheRequested;
        internal int QrCacheActual;

        // 自由排版位置与尺寸（标签点阵坐标）
        public int X;
        public int Y;
        public int TextWidth;
        public bool AutoWidth; // 文字宽度自动贴合内容
        public int BarcodeWidth; // 0 = 自动

        // 文字
        private float fontSize;
        private float preferredFontSize;
        private int barcodeHeight;
        private int preferredBarcodeHeight;
        private float barcodeTextSize;
        private float preferredBarcodeTextSize;
        private int qrSize;
        private int preferredQrSize;
        private float captionSize;
        private float preferredCaptionSize;

        /// <summary>当前字号（自动布局可能缩小）；赋值会同时记录用户期望字号。</summary>
        public float FontSize
        {
            get { return fontSize; }
            set { fontSize = value; preferredFontSize = value; }
        }
        public bool Bold;
        public LabelAlign Align;

        // 条码
        public int BarcodeHeight
        {
            get { return barcodeHeight; }
            set { barcodeHeight = value; preferredBarcodeHeight = value; }
        }
        public float BarcodeTextSize
        {
            get { return barcodeTextSize; }
            set { barcodeTextSize = value; preferredBarcodeTextSize = value; }
        }

        // 二维码
        public int QrSize
        {
            get { return qrSize; }
            set { qrSize = value; preferredQrSize = value; }
        }
        public float CaptionSize
        {
            get { return captionSize; }
            set { captionSize = value; preferredCaptionSize = value; }
        }

        internal float PreferredFontSize { get { return preferredFontSize; } }
        internal int PreferredBarcodeHeight { get { return preferredBarcodeHeight; } }
        internal float PreferredBarcodeTextSize { get { return preferredBarcodeTextSize; } }
        internal int PreferredQrSize { get { return preferredQrSize; } }
        internal float PreferredCaptionSize { get { return preferredCaptionSize; } }

        internal void RestorePreferredSize()
        {
            fontSize = preferredFontSize;
            barcodeHeight = preferredBarcodeHeight;
            barcodeTextSize = preferredBarcodeTextSize;
            qrSize = preferredQrSize;
            captionSize = preferredCaptionSize;
        }

        internal void SetLayoutFontSize(float value)
        {
            fontSize = value;
        }

        internal void SetLayoutBarcodeHeight(int value)
        {
            barcodeHeight = value;
        }

        internal void SetLayoutBarcodeTextSize(float value)
        {
            barcodeTextSize = value;
        }

        internal void SetLayoutQrSize(int value)
        {
            qrSize = value;
        }

        internal void SetLayoutCaptionSize(float value)
        {
            captionSize = value;
        }

        public void LockSize()
        {
            preferredFontSize = fontSize;
            preferredBarcodeHeight = barcodeHeight;
            preferredBarcodeTextSize = barcodeTextSize;
            preferredQrSize = qrSize;
            preferredCaptionSize = captionSize;
            SizeLocked = true;
        }

        internal void SetPreferredSize(float font, int barHeight, float barText, int qr, float caption)
        {
            preferredFontSize = font;
            preferredBarcodeHeight = barHeight;
            preferredBarcodeTextSize = barText;
            preferredQrSize = qr;
            preferredCaptionSize = caption;
        }

        public void UnlockSize()
        {
            SizeLocked = false;
            preferredCaptionSize = 9f;
            if (Kind == LabelItemKind.Text)
            {
                preferredFontSize = 9f;
            }
            else if (Kind == LabelItemKind.Barcode)
            {
                preferredBarcodeHeight = 58;
                preferredBarcodeTextSize = 7f;
            }
            else if (Kind == LabelItemKind.Qr)
            {
                preferredQrSize = 180;
            }
        }

        public LabelItem()
        {
            Kind = LabelItemKind.Text;
            Text = "";
            Caption = "";
            CaptionBold = false;
            ShowBarcodeContent = true;
            X = 18;
            Y = 16;
            TextWidth = 495;
            AutoWidth = true;
            BarcodeWidth = 0;
            FontSize = 9f;
            Bold = false;
            Align = LabelAlign.Center;
            BarcodeHeight = 58;
            BarcodeTextSize = 7f;
            QrSize = 180;
            CaptionSize = 9f;
        }

        public LabelItem(LabelItemKind kind, string text)
            : this()
        {
            Kind = kind;
            Text = text ?? "";
        }
    }

    internal sealed class LabelContent
    {
        public List<LabelItem> Items = new List<LabelItem>();
    }

    internal sealed class LabelResult
    {
        public Bitmap Preview;
        public byte[] Packed;
        public int RowBytes;
        public int Width;
        public int Height;
        public string Error;
        public int BarcodeModule;
        public int BarcodeDots;
        public int BarcodeCount;
        public int QrCount;
    }

    /// <summary>
    /// 按每个元素的自由坐标排版并绘制为 300dpi 的 1bit 点阵，
    /// 预览与 ZPL 输出使用同一份像素。
    /// </summary>
    internal static class LabelRenderer
    {
        public const int Dpi = 300;
        public const int WidthDots = 531;
        public const int HeightDots = 354;

        public const int MarginX = 18;
        public const int ContentWidth = 495;
        public const int TopY = 16;
        public const int BottomLimit = 338; // 354 - 16

        public const int TextSizeMin = 3;
        public const int TextSizeMax = 72;
        public const int BarcodeHeightMin = 20;
        public const int BarcodeHeightMax = 120;
        public const int BarcodeTextMin = 5;
        public const int BarcodeTextMax = 12;
        public const int QrSizeMin = 80;
        public const int QrSizeMax = 260;
        public const int CaptionSizeMin = 5;
        public const int CaptionSizeMax = 24;
        public const int QrCaptionGap = 2;

        private static readonly Bitmap ProbeBitmap = new Bitmap(1, 1);
        private static readonly Graphics ProbeGraphics = Graphics.FromImage(ProbeBitmap);

        private static readonly StringFormat MeasureFormat = CreateMeasureFormat();

        private static readonly string UiFamily;
        private static readonly string MonoFamily;

        static LabelRenderer()
        {
            UiFamily = PickFont(
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "微软雅黑",
                "PingFang SC",
                "Noto Sans CJK SC",
                "WenQuanYi Micro Hei",
                "SimHei",
                "Arial");
            MonoFamily = PickFont(
                "Consolas",
                "Cascadia Mono",
                "DejaVu Sans Mono",
                "Courier New");
        }

        public static string UiFontFamily
        {
            get { return UiFamily; }
        }

        public static string MonoFontFamily
        {
            get { return MonoFamily; }
        }

        private static StringFormat CreateMeasureFormat()
        {
            StringFormat format = new StringFormat(StringFormatFlags.NoWrap);
            format.Trimming = StringTrimming.None;
            return format;
        }

        private static string PickFont(params string[] candidates)
        {
            try
            {
                FontFamily[] installed = FontFamily.Families;
                for (int c = 0; c < candidates.Length; c++)
                {
                    for (int i = 0; i < installed.Length; i++)
                    {
                        if (string.Equals(installed[i].Name, candidates[c], StringComparison.OrdinalIgnoreCase))
                        {
                            return installed[i].Name;
                        }
                    }
                }
            }
            catch
            {
                // 忽略字体枚举失败，使用后备字体
            }
            return FontFamily.GenericSansSerif.Name;
        }

        private static float Pixels(float points)
        {
            return points * Dpi / 72f;
        }

        public static LabelResult Render(LabelContent content)
        {
            LabelResult result = new LabelResult();
            result.Width = WidthDots;
            result.Height = HeightDots;

            List<LabelItem> items = content != null && content.Items != null
                ? content.Items
                : new List<LabelItem>();

            using (Bitmap canvas = new Bitmap(WidthDots, HeightDots, PixelFormat.Format24bppRgb))
            {
                canvas.SetResolution(Dpi, Dpi);
                using (Graphics g = Graphics.FromImage(canvas))
                using (SolidBrush brush = new SolidBrush(Color.Black))
                using (StringFormat left = new StringFormat())
                using (StringFormat center = new StringFormat())
                using (StringFormat right = new StringFormat())
                {
                    g.Clear(Color.White);
                    g.SmoothingMode = SmoothingMode.None;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.CompositingQuality = CompositingQuality.HighQuality;

                    left.Alignment = StringAlignment.Near;
                    left.LineAlignment = StringAlignment.Near;
                    left.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    left.Trimming = StringTrimming.None;

                    center.Alignment = StringAlignment.Center;
                    center.LineAlignment = StringAlignment.Near;
                    center.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    center.Trimming = StringTrimming.None;

                    right.Alignment = StringAlignment.Far;
                    right.LineAlignment = StringAlignment.Near;
                    right.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    right.Trimming = StringTrimming.None;

                    for (int i = 0; i < items.Count; i++)
                    {
                        LabelItem item = items[i];
                        if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                        {
                            continue;
                        }

                        if (item.Kind == LabelItemKind.Barcode)
                        {
                            DrawBarcode(g, item, result, center);
                        }
                        else if (item.Kind == LabelItemKind.Qr)
                        {
                            DrawQr(g, item, result, center);
                        }
                        else
                        {
                            DrawTextItem(g, item, brush, left, center, right);
                        }
                    }
                }

                result.Packed = Pack(canvas, out result.RowBytes);
                result.Preview = CreatePreview(result.Packed, result.RowBytes);
            }

            return result;
        }

        private static void DrawTextItem(
            Graphics g,
            LabelItem item,
            Brush brush,
            StringFormat left,
            StringFormat center,
            StringFormat right)
        {
            using (Font font = CreateTextFont(item))
            {
                int lineHeight = TextLineHeight(font);
                int width = ClampTextWidth(item);
                StringFormat format = FormatFor(item.Align, left, center, right);
                GraphicsState clipState = g.Save();
                g.SetClip(new RectangleF(item.X, item.Y, width, lineHeight + 4), CombineMode.Intersect);
                DrawText(
                    g,
                    SingleLineText(item.Text),
                    font,
                    brush,
                    new RectangleF(item.X, item.Y, width, lineHeight + 4),
                    format);
                g.Restore(clipState);
            }
        }

        private static void DrawBarcode(Graphics g, LabelItem item, LabelResult result, StringFormat center)
        {
            float textSize = ClampBarcodeText(item.BarcodeTextSize);
            using (Font hrtFont = new Font(MonoFamily, Pixels(textSize), FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font captionFont = CreateCaptionFont(item))
            using (SolidBrush brush = new SolidBrush(Color.Black))
            {
                int hrtHeight = (int)Math.Ceiling(hrtFont.Size);
                int captionHeight = (int)Math.Ceiling(captionFont.Size);
                int barHeight = ClampBarcodeHeight(item.BarcodeHeight);

                Code128Result encoded = Code128.Encode(item.Text.Trim());
                if (encoded.Error != null)
                {
                    if (result.Error == null)
                    {
                        result.Error = encoded.Error;
                    }
                    return;
                }
                if (encoded.Modules <= 0)
                {
                    return;
                }

                int barWidth;
                int module = GetBarcodeModule(item, encoded.Modules, out barWidth);
                if (module < 1)
                {
                    if (result.Error == null)
                    {
                        result.Error = "条码内容过长，请缩短";
                    }
                    return;
                }

                int barX = item.X;
                int barY = item.Y;

                int x = barX;
                for (int i = 0; i < encoded.Runs.Length; i++)
                {
                    int run = encoded.Runs[i] * module;
                    if ((i % 2) == 0)
                    {
                        g.FillRectangle(brush, x, barY, run, barHeight);
                    }
                    x += run;
                }

                int textY = barY + barHeight + 4;
                if (item.ShowBarcodeContent)
                {
                    DrawText(
                        g,
                        item.Text.Trim(),
                        hrtFont,
                        brush,
                        new RectangleF(barX, textY, barWidth, hrtHeight + 2),
                        center);
                    textY += hrtHeight;
                    if (HasCaption(item))
                    {
                        textY += 2;
                    }
                }
                if (HasCaption(item))
                {
                    DrawText(
                        g,
                        item.Caption.Trim(),
                        captionFont,
                        brush,
                        new RectangleF(barX, textY, barWidth, captionHeight + 2),
                        center);
                }

                result.BarcodeCount++;
                if (result.BarcodeCount == 1)
                {
                    result.BarcodeModule = module;
                    result.BarcodeDots = barWidth;
                }
            }
        }

        private static void DrawQr(Graphics g, LabelItem item, LabelResult result, StringFormat center)
        {
            int requested = ClampQrSize(item.QrSize);
            QrCodeResult qr = QrCode.Encode(item.Text.Trim());
            if (qr.Error != null)
            {
                if (result.Error == null)
                {
                    result.Error = qr.Error;
                }
                return;
            }

            int totalModules = qr.Size + 8;
            int scale = requested / totalModules;
            if (scale < 2)
            {
                if (result.Error == null)
                {
                    result.Error = "二维码尺寸太小，请增大尺寸或缩短内容";
                }
                return;
            }

            int blockWidth = GetQrBlockWidth(item);
            int blockLeft = item.X;
            int qrLeft = blockLeft + (blockWidth - requested) / 2;
            int actual = totalModules * scale;
            int left = qrLeft + (requested - actual) / 2;
            int top = item.Y + (requested - actual) / 2;
            int quiet = 4 * scale;

            using (SolidBrush brush = new SolidBrush(Color.Black))
            {
                for (int r = 0; r < qr.Size; r++)
                {
                    for (int c = 0; c < qr.Size; c++)
                    {
                        if (qr.Modules[r, c])
                        {
                            g.FillRectangle(
                                brush,
                                left + quiet + c * scale,
                                top + quiet + r * scale,
                                scale,
                                scale);
                        }
                    }
                }

                string caption = (item.Caption ?? "").Trim();
                if (caption.Length > 0)
                {
                    using (Font captionFont = CreateCaptionFont(item))
                    {
                        List<string> lines = WrapText(g, caption, captionFont, blockWidth);
                        int lineHeight = TextLineHeight(captionFont);
                        int captionY = top + actual + QrCaptionGap;
                        for (int i = 0; i < lines.Count; i++)
                        {
                            DrawText(
                                g,
                                lines[i],
                                captionFont,
                                brush,
                                new RectangleF(blockLeft, captionY + i * lineHeight, blockWidth, lineHeight + 4),
                                center);
                        }
                    }
                }
            }

            result.QrCount++;
        }

        private static Font CreateTextFont(LabelItem item)
        {
            float size = ClampTextSize(item.FontSize);
            return new Font(
                UiFamily,
                Pixels(size),
                item.Bold ? FontStyle.Bold : FontStyle.Regular,
                GraphicsUnit.Pixel);
        }

        private static StringFormat FormatFor(LabelAlign align, StringFormat left, StringFormat center, StringFormat right)
        {
            if (align == LabelAlign.Center)
            {
                return center;
            }
            if (align == LabelAlign.Right)
            {
                return right;
            }
            return left;
        }

        public static int TextLineHeight(Font font)
        {
            return (int)Math.Ceiling(font.Size * 1.15f) + 2;
        }

        public static float ClampTextSize(float size)
        {
            if (size < TextSizeMin)
            {
                return TextSizeMin;
            }
            if (size > TextSizeMax)
            {
                return TextSizeMax;
            }
            return size;
        }

        public static int ClampBarcodeHeight(int height)
        {
            if (height < BarcodeHeightMin)
            {
                return BarcodeHeightMin;
            }
            if (height > BarcodeHeightMax)
            {
                return BarcodeHeightMax;
            }
            return height;
        }

        public static float ClampBarcodeText(float size)
        {
            if (size < BarcodeTextMin)
            {
                return BarcodeTextMin;
            }
            if (size > BarcodeTextMax)
            {
                return BarcodeTextMax;
            }
            return size;
        }

        public static int ClampQrSize(int size)
        {
            if (size < QrSizeMin)
            {
                return QrSizeMin;
            }
            if (size > QrSizeMax)
            {
                return QrSizeMax;
            }
            return size;
        }

        public static float ClampCaptionSize(float size)
        {
            if (size < CaptionSizeMin)
            {
                return CaptionSizeMin;
            }
            if (size > CaptionSizeMax)
            {
                return CaptionSizeMax;
            }
            return size;
        }

        private static bool HasCaption(LabelItem item)
        {
            return item != null && !string.IsNullOrEmpty((item.Caption ?? "").Trim());
        }

        private static Font CreateCaptionFont(LabelItem item)
        {
            float size = ClampCaptionSize(item.CaptionSize);
            return new Font(
                UiFamily,
                Pixels(size),
                item.CaptionBold ? FontStyle.Bold : FontStyle.Regular,
                GraphicsUnit.Pixel);
        }

        private static int GetQrRenderedSize(LabelItem item)
        {
            int requested = ClampQrSize(item.QrSize);
            string text = (item.Text ?? "").Trim();
            if (item.QrCacheText == text && item.QrCacheRequested == requested)
            {
                return item.QrCacheActual;
            }
            int actual = 0;
            QrCodeResult qr = QrCode.Encode(text);
            if (qr.Error == null)
            {
                int totalModules = qr.Size + 8;
                int scale = requested / totalModules;
                if (scale >= 2)
                {
                    actual = totalModules * scale;
                }
            }
            item.QrCacheText = text;
            item.QrCacheRequested = requested;
            item.QrCacheActual = actual;
            return actual;
        }

        public static int GetQrBlockWidth(LabelItem item)
        {
            int qrSize = ClampQrSize(item.QrSize);
            string caption = (item.Caption ?? "").Trim();
            if (caption.Length == 0)
            {
                return qrSize;
            }
            using (Font font = CreateCaptionFont(item))
            {
                float ink = MeasureWidth(ProbeGraphics, caption, font);
                int width = (int)Math.Ceiling(ink) + 6;
                if (width < qrSize)
                {
                    width = qrSize;
                }
                if (width > ContentWidth)
                {
                    width = ContentWidth;
                }
                return width;
            }
        }

        public static int GetQrBlockHeight(LabelItem item)
        {
            int qrSize = ClampQrSize(item.QrSize);
            string caption = (item.Caption ?? "").Trim();
            if (caption.Length == 0)
            {
                return qrSize;
            }
            int width = GetQrBlockWidth(item);
            int actual = GetQrRenderedSize(item);
            if (actual <= 0)
            {
                actual = qrSize;
            }
            using (Font font = CreateCaptionFont(item))
            {
                int lines = WrapText(ProbeGraphics, caption, font, width).Count;
                int qrTop = (qrSize - actual) / 2;
                return qrTop + actual + QrCaptionGap + lines * TextLineHeight(font);
            }
        }

        public static int ClampTextWidth(LabelItem item)
        {
            int max = WidthDots - item.X;
            if (max < 40)
            {
                max = 40;
            }
            int width = item.TextWidth;
            if (width < 40)
            {
                width = 40;
            }
            if (width > max)
            {
                width = max;
            }
            return width;
        }

        private static string SingleLineText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        private static int MeasureTextRawWidth(LabelItem item)
        {
            using (Font font = CreateTextFont(item))
            {
                float width = MeasureWidth(ProbeGraphics, SingleLineText(item.Text ?? ""), font);
                return (int)Math.Ceiling(width) + 6;
            }
        }

        /// <summary>测量文字实际占用宽度，用于把整行文本框收窄到内容宽度。</summary>
        public static int MeasureTextInkWidth(LabelItem item)
        {
            int result = MeasureTextRawWidth(item);
            if (result < 40)
            {
                result = 40;
            }
            if (result > ContentWidth)
            {
                result = ContentWidth;
            }
            return result;
        }

        /// <summary>单行文字内容超出最大宽度时自动缩小字号。</summary>
        public static void FitTextFontToWidth(LabelItem item, int maxWidth)
        {
            if (item == null || item.Kind != LabelItemKind.Text)
            {
                return;
            }
            if (string.IsNullOrEmpty((item.Text ?? "").Trim()))
            {
                return;
            }
            if (maxWidth < 40)
            {
                maxWidth = 40;
            }
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int width = MeasureTextRawWidth(item);
                if (width <= maxWidth)
                {
                    return;
                }
                float current = ClampTextSize(item.FontSize);
                if (current <= TextSizeMin + 0.001f)
                {
                    item.SetLayoutFontSize(TextSizeMin);
                    return;
                }
                float ratio = (maxWidth - 6f) / Math.Max(6f, (float)(width - 6));
                if (ratio < 0.05f)
                {
                    ratio = 0.05f;
                }
                float next = (float)Math.Floor(current * ratio * 10f) / 10f;
                if (next >= current)
                {
                    next = current - 0.1f;
                }
                if (next < TextSizeMin)
                {
                    next = TextSizeMin;
                }
                if (next > TextSizeMax)
                {
                    next = TextSizeMax;
                }
                item.SetLayoutFontSize(next);
            }
            if (MeasureTextRawWidth(item) > maxWidth)
            {
                item.SetLayoutFontSize(TextSizeMin);
            }
        }

        /// <summary>单行文字按当前内容测量并调整宽度/字号，使文本保持单行，保持对齐锚点。</summary>
        public static void FitTextWidth(LabelItem item)
        {
            if (item == null || item.Kind != LabelItemKind.Text)
            {
                return;
            }
            if (!item.AutoWidth)
            {
                FitTextFontToWidth(item, ClampTextWidth(item));
                return;
            }
            int oldWidth = item.TextWidth;
            FitTextFontToWidth(item, ContentWidth);
            int newWidth = MeasureTextInkWidth(item);
            if (newWidth == oldWidth)
            {
                return;
            }
            if (item.Align == LabelAlign.Center)
            {
                item.X += (oldWidth - newWidth) / 2;
            }
            else if (item.Align == LabelAlign.Right)
            {
                item.X += oldWidth - newWidth;
            }
            item.TextWidth = newWidth;
            int maxX = WidthDots - newWidth;
            if (maxX < 0)
            {
                maxX = 0;
            }
            if (item.X > maxX)
            {
                item.X = maxX;
            }
            if (item.X < 0)
            {
                item.X = 0;
            }
        }

        /// <summary>按内容宽度折行；中文可在任意字之间断开，西文优先在空格处断开。</summary>
        private static List<string> WrapText(Graphics g, string text, Font font, int maxWidth)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            string source = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            float limit = maxWidth - 6;

            int index = 0;
            while (index < source.Length)
            {
                while (index < source.Length && source[index] == ' ')
                {
                    index++;
                }
                if (index >= source.Length)
                {
                    break;
                }

                int end = FindLineEnd(g, source, index, font, limit);
                if (end <= index)
                {
                    end = index + 1;
                }

                string line = source.Substring(index, end - index).TrimEnd((char[])null);
                if (line.Length > 0)
                {
                    lines.Add(line);
                }
                index = end;
            }

            if (lines.Count == 0)
            {
                lines.Add("");
            }
            return lines;
        }

        private static int FindLineEnd(Graphics g, string text, int start, Font font, float maxWidth)
        {
            if (MeasureWidth(g, text.Substring(start), font) <= maxWidth)
            {
                return text.Length;
            }

            int low = 1;
            int high = text.Length - start;
            int best = 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (MeasureWidth(g, text.Substring(start, mid), font) <= maxWidth)
                {
                    best = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            int breakAt = start + best;
            int lastSpace = text.LastIndexOf(' ', breakAt - 1, best);
            if (lastSpace > start)
            {
                breakAt = lastSpace;
            }
            if (breakAt > start && breakAt < text.Length && char.IsLowSurrogate(text[breakAt]))
            {
                breakAt--;
            }
            return breakAt;
        }

        private static float MeasureWidth(Graphics g, string text, Font font)
        {
            if (text.Length == 0)
            {
                return 0f;
            }
            return g.MeasureString(text, font, new PointF(0f, 0f), MeasureFormat).Width;
        }

        private static int GetBarcodeModule(LabelItem item, int moduleCount, out int barWidth)
        {
            int target = item.BarcodeWidth;
            if (target <= 0)
            {
                target = ContentWidth;
            }
            if (target < 1)
            {
                target = ContentWidth;
            }

            int module = target / moduleCount;
            if (module < 1)
            {
                target = WidthDots;
                module = target / moduleCount;
            }
            barWidth = moduleCount * module;
            return module;
        }

        private static int BarcodeBlockHeight(LabelItem item)
        {
            int height = ClampBarcodeHeight(item.BarcodeHeight) + 4;
            if (item.ShowBarcodeContent)
            {
                height += GetBarcodeTextHeight(item);
            }
            if (HasCaption(item))
            {
                if (item.ShowBarcodeContent)
                {
                    height += 2;
                }
                height += GetBarcodeCaptionHeight(item);
            }
            return height;
        }

        public static int GetBarcodeTextHeight(LabelItem item)
        {
            return (int)Math.Ceiling(Pixels(ClampBarcodeText(item.BarcodeTextSize)));
        }

        public static int GetBarcodeCaptionHeight(LabelItem item)
        {
            using (Font font = CreateCaptionFont(item))
            {
                return (int)Math.Ceiling(font.Size);
            }
        }

        public static Rectangle GetItemBounds(LabelItem item)
        {
            if (item == null)
            {
                return Rectangle.Empty;
            }

            if (item.Kind == LabelItemKind.Qr)
            {
                return new Rectangle(item.X, item.Y, GetQrBlockWidth(item), GetQrBlockHeight(item));
            }

            if (item.Kind == LabelItemKind.Barcode)
            {
                Code128Result encoded = Code128.Encode((item.Text ?? "").Trim());
                int width = 0;
                if (encoded.Error == null && encoded.Modules > 0)
                {
                    int module;
                    module = GetBarcodeModule(item, encoded.Modules, out width);
                    if (module < 1)
                    {
                        width = 0;
                    }
                }
                return new Rectangle(item.X, item.Y, width, BarcodeBlockHeight(item));
            }

            using (Font font = CreateTextFont(item))
            {
                int width = ClampTextWidth(item);
                int height = string.IsNullOrEmpty((item.Text ?? "").Trim()) ? 0 : TextLineHeight(font);
                return new Rectangle(item.X, item.Y, width, height);
            }
        }

        /// <summary>自动排列：纵向堆叠并居中，文字按内容宽度贴合并按对齐方式定位，条码/二维码居中。
        /// 内容总高度超出标签时，先压缩间距，再按比例自动缩小字号、条码和二维码，直到放得下。</summary>
        public static bool Arrange(List<LabelItem> items, bool autoFit, float autoTextMax)
        {
            if (items == null || items.Count == 0)
            {
                return false;
            }

            int available = BottomLimit - TopY;
            int gap = 8;
            int count;
            int sum;
            bool overflow = false;

            if (autoFit)
            {
                ApplyAutoScale(items, 1f, autoTextMax);
                MeasureTotalHeight(items, gap, out count);
                if (count == 0)
                {
                    return false;
                }

                float upper = ComputeScaleUpper(items, autoTextMax);
                ApplyAutoScale(items, 0f, autoTextMax);
                int minSum = MeasureTotalHeight(items, gap, out count);
                if (minSum > available)
                {
                    gap = 2;
                    ApplyAutoScale(items, 0f, autoTextMax);
                    minSum = MeasureTotalHeight(items, gap, out count);
                    if (minSum > available)
                    {
                        overflow = true;
                        sum = minSum;
                    }
                    else
                    {
                        sum = FitMaxScale(items, gap, available, upper, autoTextMax);
                    }
                }
                else
                {
                    sum = FitMaxScale(items, gap, available, upper, autoTextMax);
                }
            }
            else
            {
                PrepareManualSizes(items);
                sum = MeasureTotalHeight(items, gap, out count);
                if (count == 0)
                {
                    return false;
                }
                if (sum > available)
                {
                    gap = 2;
                    sum = MeasureTotalHeight(items, gap, out count);
                }
                overflow = sum > available;
            }

            int[] heights = new int[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    continue;
                }
                heights[i] = ItemHeight(item);
            }

            int y = TopY + Math.Max(0, (available - sum) / 2);
            bool first = true;
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || heights[i] <= 0)
                {
                    continue;
                }

                if (item.Kind == LabelItemKind.Text)
                {
                    int width = ClampTextWidth(item);
                    if (item.Align == LabelAlign.Center)
                    {
                        item.X = MarginX + Math.Max(0, (ContentWidth - width) / 2);
                    }
                    else if (item.Align == LabelAlign.Right)
                    {
                        item.X = MarginX + Math.Max(0, ContentWidth - width);
                    }
                    else
                    {
                        item.X = MarginX;
                    }
                }
                else if (item.Kind == LabelItemKind.Barcode)
                {
                    item.BarcodeWidth = 0;
                    Code128Result encoded = Code128.Encode((item.Text ?? "").Trim());
                    int width = 0;
                    if (encoded.Error == null && encoded.Modules > 0)
                    {
                        int module;
                        module = GetBarcodeModule(item, encoded.Modules, out width);
                        if (module < 1)
                        {
                            width = 0;
                        }
                    }
                    item.X = MarginX + Math.Max(0, (ContentWidth - width) / 2);
                }
                else
                {
                    int qrSize = ClampQrSize(item.QrSize);
                    item.SetLayoutQrSize(qrSize);
                    int blockWidth = GetQrBlockWidth(item);
                    item.X = MarginX + Math.Max(0, (ContentWidth - blockWidth) / 2);
                }

                if (!first)
                {
                    y += gap;
                }
                first = false;
                item.Y = y;
                y += heights[i];
            }

            return overflow;
        }

        private static void PrepareManualSizes(List<LabelItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    continue;
                }
                if (item.Kind == LabelItemKind.Text)
                {
                    item.AutoWidth = true;
                    FitTextFontToWidth(item, ContentWidth);
                    item.TextWidth = MeasureTextInkWidth(item);
                }
            }
        }

        /// <summary>把各项恢复到用户期望尺寸后乘上 scale，并限制在各自允许的范围内；锁定项保持当前尺寸。</summary>
        private static void ApplyAutoScale(List<LabelItem> items, float scale, float autoTextMax)
        {
            if (autoTextMax < TextSizeMin)
            {
                autoTextMax = TextSizeMin;
            }
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null)
                {
                    continue;
                }
                item.RestorePreferredSize();
                if (!item.SizeLocked)
                {
                    if (item.Kind == LabelItemKind.Text)
                    {
                        float size = (float)Math.Round(item.PreferredFontSize * scale * 10f) / 10f;
                        if (size < TextSizeMin)
                        {
                            size = TextSizeMin;
                        }
                        if (size > autoTextMax)
                        {
                            size = autoTextMax;
                        }
                        item.SetLayoutFontSize(size);
                    }
                    else if (item.Kind == LabelItemKind.Barcode)
                    {
                        int height = (int)Math.Round(item.PreferredBarcodeHeight * (double)scale);
                        if (height < BarcodeHeightMin)
                        {
                            height = BarcodeHeightMin;
                        }
                        if (height > BarcodeHeightMax)
                        {
                            height = BarcodeHeightMax;
                        }
                        item.SetLayoutBarcodeHeight(height);

                        float textSize = (float)Math.Round(item.PreferredBarcodeTextSize * scale * 10f) / 10f;
                        if (textSize < BarcodeTextMin)
                        {
                            textSize = BarcodeTextMin;
                        }
                        if (textSize > BarcodeTextMax)
                        {
                            textSize = BarcodeTextMax;
                        }
                        item.SetLayoutBarcodeTextSize(textSize);
                    }
                    else
                    {
                        int size = (int)Math.Round(item.PreferredQrSize * (double)scale);
                        if (size < QrSizeMin)
                        {
                            size = QrSizeMin;
                        }
                        if (size > QrSizeMax)
                        {
                            size = QrSizeMax;
                        }
                        item.SetLayoutQrSize(size);
                    }

                    if (HasCaption(item))
                    {
                        float captionSize = (float)Math.Round(item.PreferredCaptionSize * scale * 10f) / 10f;
                        if (captionSize < CaptionSizeMin)
                        {
                            captionSize = CaptionSizeMin;
                        }
                        if (captionSize > CaptionSizeMax)
                        {
                            captionSize = CaptionSizeMax;
                        }
                        item.SetLayoutCaptionSize(captionSize);
                    }
                }
                if (item.Kind == LabelItemKind.Text && !string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    FitTextFontToWidth(item, ContentWidth);
                    item.AutoWidth = true;
                    item.TextWidth = MeasureTextInkWidth(item);
                }
            }
        }

        private static float ComputeScaleUpper(List<LabelItem> items, float autoTextMax)
        {
            if (autoTextMax < TextSizeMin)
            {
                autoTextMax = TextSizeMin;
            }
            float upper = 1f;
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()) || item.SizeLocked)
                {
                    continue;
                }
                float ratio;
                if (item.Kind == LabelItemKind.Text)
                {
                    ratio = autoTextMax / Math.Max(0.1f, item.PreferredFontSize);
                }
                else if (item.Kind == LabelItemKind.Barcode)
                {
                    ratio = BarcodeHeightMax / (float)Math.Max(1, item.PreferredBarcodeHeight);
                    float textRatio = BarcodeTextMax / Math.Max(0.1f, item.PreferredBarcodeTextSize);
                    if (textRatio > ratio)
                    {
                        ratio = textRatio;
                    }
                }
                else
                {
                    ratio = QrSizeMax / (float)Math.Max(1, item.PreferredQrSize);
                }
                if (HasCaption(item))
                {
                    float capRatio = CaptionSizeMax / Math.Max(0.1f, item.PreferredCaptionSize);
                    if (capRatio > ratio)
                    {
                        ratio = capRatio;
                    }
                }
                if (ratio > upper)
                {
                    upper = ratio;
                }
            }
            return upper;
        }

        /// <summary>在 [0, upper] 内二分查找能放下全部内容的最大缩放比例，使内容尽量占满标签。</summary>
        private static int FitMaxScale(List<LabelItem> items, int gap, int available, float upper, float autoTextMax)
        {
            int count;
            ApplyAutoScale(items, upper, autoTextMax);
            int maxSum = MeasureTotalHeight(items, gap, out count);
            if (maxSum <= available)
            {
                return maxSum;
            }
            float lo = 0f;
            float hi = upper;
            for (int step = 0; step < 28; step++)
            {
                float mid = (lo + hi) / 2f;
                ApplyAutoScale(items, mid, autoTextMax);
                int current = MeasureTotalHeight(items, gap, out count);
                if (current <= available)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }
            ApplyAutoScale(items, lo, autoTextMax);
            return MeasureTotalHeight(items, gap, out count);
        }

        private static int MeasureTotalHeight(List<LabelItem> items, int gap, out int count)
        {
            int sum = 0;
            count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    continue;
                }
                int height = ItemHeight(item);
                if (height <= 0)
                {
                    continue;
                }
                if (count > 0)
                {
                    sum += gap;
                }
                sum += height;
                count++;
            }
            return sum;
        }

        private static int ItemHeight(LabelItem item)
        {
            if (item.Kind == LabelItemKind.Qr)
            {
                return GetQrBlockHeight(item);
            }
            if (item.Kind == LabelItemKind.Barcode)
            {
                return BarcodeBlockHeight(item);
            }
            using (Font font = CreateTextFont(item))
            {
                return TextLineHeight(font);
            }
        }

        private static void DrawText(
            Graphics g,
            string text,
            Font font,
            Brush brush,
            RectangleF rect,
            StringFormat format)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            g.DrawString(text, font, brush, rect, format);
        }

        private static byte[] Pack(Bitmap source, out int rowBytes)
        {
            int width = source.Width;
            int height = source.Height;
            rowBytes = (width + 7) / 8;
            byte[] packed = new byte[rowBytes * height];

            BitmapData data = source.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                byte[] buffer = new byte[stride * height];
                Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);

                for (int y = 0; y < height; y++)
                {
                    int sourceRow = y * stride;
                    int targetRow = y * rowBytes;
                    for (int x = 0; x < width; x++)
                    {
                        int index = sourceRow + x * 3;
                        int blue = buffer[index];
                        int green = buffer[index + 1];
                        int red = buffer[index + 2];
                        int luminance = (red * 299 + green * 587 + blue * 114) / 1000;
                        if (luminance < 150)
                        {
                            packed[targetRow + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                        }
                    }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }

            return packed;
        }

        private static Bitmap CreatePreview(byte[] packed, int rowBytes)
        {
            Bitmap bitmap = new Bitmap(WidthDots, HeightDots, PixelFormat.Format1bppIndexed);
            bitmap.SetResolution(Dpi, Dpi);

            ColorPalette palette = bitmap.Palette;
            palette.Entries[0] = Color.White;
            palette.Entries[1] = Color.Black;
            bitmap.Palette = palette;

            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, WidthDots, HeightDots),
                ImageLockMode.WriteOnly,
                PixelFormat.Format1bppIndexed);
            try
            {
                int stride = data.Stride;
                for (int y = 0; y < HeightDots; y++)
                {
                    IntPtr target = IntPtr.Add(data.Scan0, y * stride);
                    Marshal.Copy(packed, y * rowBytes, target, rowBytes);
                    for (int x = rowBytes; x < stride; x++)
                    {
                        Marshal.WriteByte(target, x, 0);
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            return bitmap;
        }

        public static string BuildZpl(LabelResult result, int copies)
        {
            int total = result.RowBytes * result.Height;
            if (copies < 1)
            {
                copies = 1;
            }
            if (copies > 999)
            {
                copies = 999;
            }

            StringBuilder sb = new StringBuilder(total * 2 + 512);
            sb.Append("^XA\n");
            sb.Append("^PW").Append(result.Width).Append("\n");
            sb.Append("^LL").Append(result.Height).Append("\n");
            sb.Append("^MD15\n");
            sb.Append("^PR4\n");
            if (copies > 1)
            {
                sb.Append("^PQ").Append(copies).Append("\n");
            }
            sb.Append("^FO0,0^GFA,").Append(total).Append(',').Append(total).Append(',');
            sb.Append(result.RowBytes).Append(',');

            string hex = ToHex(result.Packed);
            const int perLine = 240;
            for (int i = 0; i < hex.Length; i += perLine)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }
                sb.Append(hex, i, Math.Min(perLine, hex.Length - i));
            }
            sb.Append("^FS\n");
            sb.Append("^XZ\n");
            return sb.ToString();
        }

        private static string ToHex(byte[] data)
        {
            const string digits = "0123456789ABCDEF";
            char[] chars = new char[data.Length * 2];
            for (int i = 0; i < data.Length; i++)
            {
                chars[i * 2] = digits[data[i] >> 4];
                chars[i * 2 + 1] = digits[data[i] & 0x0F];
            }
            return new string(chars);
        }
    }
}
