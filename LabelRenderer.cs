using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;

namespace ZplLabelLite
{
    internal sealed class LabelContent
    {
        public string Title = "";
        public string Line1 = "";
        public string Line2 = "";
        public string Line3 = "";
        public string Barcode = "";
    }

    internal sealed class LabelResult
    {
        public Bitmap Preview;      // 1bpp，可直接显示/打印
        public byte[] Packed;       // ^GFA 点阵（1 = 黑）
        public int RowBytes;
        public int Width;
        public int Height;
        public string Error;
        public int BarcodeModule;
        public int BarcodeModules;
        public int BarcodeDots;
    }

    /// <summary>
    /// 将整张标签绘制为 300dpi 的 1bit 点阵（文字 + Code128），
    /// 预览与 ZPL 输出使用同一份像素，保证所见即所得。
    /// </summary>
    internal static class LabelRenderer
    {
        public const int Dpi = 300;
        public const int WidthDots = 531;
        public const int HeightDots = 354;

        private const int MarginX = 18;
        private const int ContentWidth = 495;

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

        public static LabelResult Render(LabelContent content)
        {
            LabelResult result = new LabelResult();
            result.Width = WidthDots;
            result.Height = HeightDots;

            using (Bitmap canvas = new Bitmap(WidthDots, HeightDots, PixelFormat.Format24bppRgb))
            {
                canvas.SetResolution(Dpi, Dpi);
                using (Graphics g = Graphics.FromImage(canvas))
                using (Font titleFont = new Font(UiFamily, Pixels(13f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font lineFont = new Font(UiFamily, Pixels(9f), FontStyle.Regular, GraphicsUnit.Pixel))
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
                    left.FormatFlags = StringFormatFlags.NoWrap;
                    left.Trimming = StringTrimming.EllipsisCharacter;

                    center.Alignment = StringAlignment.Center;
                    center.LineAlignment = StringAlignment.Near;
                    center.FormatFlags = StringFormatFlags.NoWrap;
                    center.Trimming = StringTrimming.EllipsisCharacter;

                    DrawText(g, content.Title, titleFont, brush, new RectangleF(MarginX, 10, ContentWidth, 64), left);

                    g.FillRectangle(brush, MarginX, 80, ContentWidth, 2);

                    DrawText(g, content.Line1, lineFont, brush, new RectangleF(MarginX, 88, ContentWidth, 44), left);
                    DrawText(g, content.Line2, lineFont, brush, new RectangleF(MarginX, 132, ContentWidth, 44), left);
                    DrawText(g, content.Line3, lineFont, brush, new RectangleF(MarginX, 176, ContentWidth, 44), left);

                    string barcode = (content.Barcode ?? "").Trim();
                    if (barcode.Length > 0)
                    {
                        Code128Result encoded = Code128.Encode(barcode);
                        if (encoded.Error != null)
                        {
                            result.Error = encoded.Error;
                        }
                        else if (encoded.Modules > 0)
                        {
                            int module = ContentWidth / (encoded.Modules + 20);
                            if (module > 4)
                            {
                                module = 4;
                            }
                            if (module < 1)
                            {
                                result.Error = "条码内容过长，请缩短";
                            }
                            else
                            {
                                int barLeft = MarginX + 10 * module;
                                int barcodeWidth = encoded.Modules * module;
                                int x = barLeft;
                                for (int i = 0; i < encoded.Runs.Length; i++)
                                {
                                    int run = encoded.Runs[i] * module;
                                    if ((i % 2) == 0)
                                    {
                                        g.FillRectangle(brush, x, 240, run, 58);
                                    }
                                    x += run;
                                }

                                result.BarcodeModule = module;
                                result.BarcodeModules = encoded.Modules;
                                result.BarcodeDots = encoded.Modules * module;

                                DrawText(
                                    g,
                                    barcode,
                                    hrtFont,
                                    brush,
                                    new RectangleF(barLeft, 302, barcodeWidth, 36),
                                    center);
                            }
                        }
                    }
                }

                result.Packed = Pack(canvas, out result.RowBytes);
                result.Preview = CreatePreview(result.Packed, result.RowBytes);
            }

            return result;
        }

        private static float Pixels(float points)
        {
            return points * Dpi / 72f;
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
