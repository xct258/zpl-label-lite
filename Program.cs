using System;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("ZPL 标签打印 Lite")]
[assembly: AssemblyDescription("45×30mm / 300dpi ZPL 标签打印工具（精简版）")]
[assembly: AssemblyProduct("ZPL Label Lite")]
[assembly: AssemblyCompany("ZPL Label Lite")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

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
                LabelItem titleItem = new LabelItem(LabelItemKind.Text, "产品标签");
                titleItem.FontSize = 13f;
                titleItem.Bold = true;
                content.Items.Add(titleItem);
                content.Items.Add(new LabelItem(LabelItemKind.Text, "名称：无线鼠标"));
                content.Items.Add(new LabelItem(LabelItemKind.Text, "型号：WM-300"));
                content.Items.Add(new LabelItem(LabelItemKind.Text, "规格：2.4GHz 无线"));
                if (!string.IsNullOrEmpty(barcode))
                {
                    content.Items.Add(new LabelItem(LabelItemKind.Barcode, barcode));
                }

                LabelRenderer.Arrange(content.Items, true, 24f);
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

            // 单实例：避免误开多个窗口
            bool created;
            using (Mutex mutex = new Mutex(true, "ZplLabelLite.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show(
                        "ZPL 标签打印 Lite 已经在运行，请切换到已打开的窗口。",
                        "ZPL 标签打印 Lite",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
        }
    }
}
