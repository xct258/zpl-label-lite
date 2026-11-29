using System;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("ZPL 标签打印 Lite")]
[assembly: AssemblyDescription("45×30mm / 300dpi ZPL 标签打印工具（精简版）")]
[assembly: AssemblyProduct("ZPL Label Lite")]
[assembly: AssemblyCompany("ZPL Label Lite")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace ZplLabelLite
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // 开发辅助：无需打开界面即可生成预览 PNG 与 ZPL，便于校验
            if (args.Length >= 2 && args[0] == "--render-test")
            {
                string pngPath = args[1];
                string barcode = args.Length >= 3 ? args[2] : "WM300-2026-0001";

                LabelContent content = new LabelContent();
                content.Items.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Large, "产品标签"));
                content.Items.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "名称：无线鼠标"));
                content.Items.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "型号：WM-300"));
                content.Items.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "规格：2.4GHz 无线"));
                if (!string.IsNullOrEmpty(barcode))
                {
                    content.Items.Add(new LabelItem(LabelItemKind.Barcode, LabelTextStyle.Normal, barcode));
                }

                LabelResult result = LabelRenderer.Render(content);
                result.Preview.Save(pngPath, ImageFormat.Png);
                result.Preview.Dispose();

                string zplPath = Path.ChangeExtension(pngPath, ".zpl");
                File.WriteAllText(zplPath, LabelRenderer.BuildZpl(result, 1), new UTF8Encoding(false));

                if (!string.IsNullOrEmpty(result.Error))
                {
                    File.WriteAllText(pngPath + ".error.txt", result.Error, new UTF8Encoding(false));
                    Console.WriteLine("ERROR: " + result.Error);
                }
                Console.WriteLine("PNG: " + pngPath);
                Console.WriteLine("ZPL: " + zplPath + " (" + File.ReadAllText(zplPath).Length + " chars)");
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
