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
        Barcode = 1
    }

    internal enum LabelTextStyle
    {
        Large = 0,
        Normal = 1,
        Small = 2
    }

    internal sealed class LabelItem
    {
        public LabelItemKind Kind;
        public LabelTextStyle Style;
        public string Text;

        public LabelItem()
        {
            Kind = LabelItemKind.Text;
            Style = LabelTextStyle.Normal;
            Text = "";
        }

        public LabelItem(LabelItemKind kind, LabelTextStyle style, string text)
        {
            Kind = kind;
            Style = style;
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
    }

    /// <summary>
    /// 将标签内容自动排版并绘制为 300dpi 的 1bit 点阵，
    /// 预览与 ZPL 输出使用同一份像素。
    /// </summary>
    internal static class LabelRenderer
    {
        public const int Dpi = 300;
        public const int WidthDots = 531;
        public const int HeightDots = 354;

        private const int MarginX = 18;
        private const int ContentWidth = 495;
        private const int TopY = 16;
        private const int BottomLimit = 338; // 354 - 16
        private const int BarcodeBarWidth = 495;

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

            bool compact;
            int total = MeasureTotal(items, false);
            if (TopY + total <= BottomLimit)
            {
                compact = false;
            }
            else
            {
                compact = true;
                int compactTotal = MeasureTotal(items, true);
                if (TopY + compactTotal > BottomLimit)
                {
                    result.Error = "内容过多，超出标签高度，请删除部分内容";
                }
            }

            using (Bitmap canvas = new Bitmap(WidthDots, HeightDots, PixelFormat.Format24bppRgb))
            {
                canvas.SetResolution(Dpi, Dpi);
                using (Graphics g = Graphics.FromImage(canvas))
                using (Font largeFont = new Font(UiFamily, Pixels(13f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font normalFont = new Font(UiFamily, Pixels(9f), FontStyle.Regular, GraphicsUnit.Pixel))
                using (Font smallFont = new Font(UiFamily, Pixels(7.5f), FontStyle.Regular, GraphicsUnit.Pixel))
                using (Font hrtFont = new Font(MonoFamily, Pixels(7f), FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush brush = new SolidBrush(Color.Black))
                using (StringFormat left = new StringFormat())
                using (StringFormat center = new StringFormat())
                {
                    g.Clear(Color.White);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.CompositingQuality = CompositingQuality.HighQuality;

                    left.Alignment = StringAlignment.Near;
                    left.LineAlignment = StringAlignment.Near;
                    left.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    left.Trimming = StringTrimming.EllipsisCharacter;

                    center.Alignment = StringAlignment.Center;
                    center.LineAlignment = StringAlignment.Near;
                    center.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    center.Trimming = StringTrimming.EllipsisCharacter;

                    int y = TopY;
                    for (int i = 0; i < items.Count; i++)
                    {
                        LabelItem item = items[i];
                        if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                        {
                            continue;
                        }

                        if (item.Kind == LabelItemKind.Barcode)
                        {
                            DrawBarcode(g, item.Text.Trim(), hrtFont, brush, center, result, y, compact);
                            y += BarcodeBlockHeight(compact);
                        }
                        else
                        {
                            Font font = FontForStyle(item.Style, largeFont, normalFont, smallFont);
                            int rectHeight = TextRectHeight(item.Style, compact);
                            DrawText(
                                g,
                                item.Text,
                                font,
                                brush,
                                new RectangleF(MarginX, y, ContentWidth, rectHeight),
                                left);
                            y += TextBlockHeight(item.Style, compact);
                        }
                    }
                }

                result.Packed = Pack(canvas, out result.RowBytes);
                result.Preview = CreatePreview(result.Packed, result.RowBytes);
            }

            return result;
        }

        private static Font FontForStyle(
            LabelTextStyle style,
            Font large,
            Font normal,
            Font small)
        {
            if (style == LabelTextStyle.Large)
            {
                return large;
            }
            if (style == LabelTextStyle.Small)
            {
                return small;
            }
            return normal;
        }

        private static int MeasureTotal(List<LabelItem> items, bool compact)
        {
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    continue;
                }
                total += item.Kind == LabelItemKind.Barcode
                    ? BarcodeBlockHeight(compact)
                    : TextBlockHeight(item.Style, compact);
            }
            return total;
        }

        private static int TextBlockHeight(LabelTextStyle style, bool compact)
        {
            if (style == LabelTextStyle.Large)
            {
                return compact ? 60 : 64;
            }
            if (style == LabelTextStyle.Small)
            {
                return compact ? 34 : 40;
            }
            return compact ? 41 : 50;
        }

        private static int TextRectHeight(LabelTextStyle style, bool compact)
        {
            if (style == LabelTextStyle.Large)
            {
                return compact ? 54 : 56;
            }
            if (style == LabelTextStyle.Small)
            {
                return compact ? 32 : 34;
            }
            return compact ? 38 : 40;
        }

        private static int BarcodeBlockHeight(bool compact)
        {
            return compact ? 96 : 108;
        }

        private static int BarcodeBarHeight(bool compact)
        {
            return compact ? 50 : 58;
        }

        private static void DrawBarcode(
            Graphics g,
            string data,
            Font hrtFont,
            Brush brush,
            StringFormat center,
            LabelResult result,
            int y,
            bool compact)
        {
            Code128Result encoded = Code128.Encode(data);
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

            int module = BarcodeBarWidth / (encoded.Modules + 20);
            if (module > 4)
            {
                module = 4;
            }
            if (module < 1)
            {
                if (result.Error == null)
                {
                    result.Error = "条码内容过长，请缩短";
                }
                return;
            }

            int barHeight = BarcodeBarHeight(compact);
            int barY = y + 8;
            int barLeft = MarginX + 10 * module;
            int barWidth = encoded.Modules * module;
            int x = barLeft;
            for (int i = 0; i < encoded.Runs.Length; i++)
            {
                int run = encoded.Runs[i] * module;
                if ((i % 2) == 0)
                {
                    g.FillRectangle(brush, x, barY, run, barHeight);
                }
                x += run;
            }

            DrawText(
                g,
                data,
                hrtFont,
                brush,
                new RectangleF(barLeft, barY + barHeight + 4, barWidth, 30),
                center);

            result.BarcodeCount++;
            if (result.BarcodeCount == 1)
            {
                result.BarcodeModule = module;
                result.BarcodeDots = barWidth;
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
