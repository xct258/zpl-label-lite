using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ZplLabelLite
{
    internal sealed class LabelTemplateData
    {
        public string Name = "";
        public string SavedAt = "";
        public bool ManualLayout;
        public bool AutoFit = true;
        public float AutoTextMax = 24f;
        public List<LabelTemplateItemData> Items = new List<LabelTemplateItemData>();
    }

    internal sealed class LabelTemplateItemData
    {
        public int Kind;
        public string Text = "";
        public string Caption = "";
        public int X;
        public int Y;
        public int TextWidth;
        public bool AutoWidth;
        public int BarcodeWidth;
        public float FontSize;
        public bool Bold;
        public int Align;
        public int BarcodeHeight;
        public float BarcodeTextSize;
        public int QrSize;
        public float CaptionSize;
        public bool CaptionBold;
        public bool ShowBarcodeContent = true;
        public bool SizeLocked;
        public float PreferredFontSize;
        public int PreferredBarcodeHeight;
        public float PreferredBarcodeTextSize;
        public int PreferredQrSize;
        public float PreferredCaptionSize;
    }

    internal sealed class TemplateInfo
    {
        public string Name;
        public string FilePath;
        public DateTime SavedAt;
        public int ItemCount;
        public string Summary = "";
    }

    internal static class TemplateStore
    {
        private static readonly JavaScriptSerializer Serializer = CreateSerializer();

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer;
        }

        public static string DataDirectory
        {
            get { return Path.Combine(Application.StartupPath, "data"); }
        }

        public static string GetFilePath(string name)
        {
            string safe = SanitizeFileName(name);
            return Path.Combine(DataDirectory, safe + ".json");
        }

        public static void Save(string name, bool manualLayout, bool autoFit, float autoTextMax, List<LabelItem> items)
        {
            Directory.CreateDirectory(DataDirectory);
            LabelTemplateData data = new LabelTemplateData();
            data.Name = (name ?? "").Trim();
            data.SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            data.ManualLayout = manualLayout;
            data.AutoFit = autoFit;
            data.AutoTextMax = autoTextMax;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    LabelItem item = items[i];
                    if (item == null)
                    {
                        continue;
                    }
                    LabelTemplateItemData row = new LabelTemplateItemData();
                    row.Kind = (int)item.Kind;
                    row.Text = item.Text ?? "";
                    row.Caption = item.Caption ?? "";
                    row.X = item.X;
                    row.Y = item.Y;
                    row.TextWidth = item.TextWidth;
                    row.AutoWidth = item.AutoWidth;
                    row.BarcodeWidth = item.BarcodeWidth;
                    row.FontSize = item.FontSize;
                    row.Bold = item.Bold;
                    row.Align = (int)item.Align;
                    row.BarcodeHeight = item.BarcodeHeight;
                    row.BarcodeTextSize = item.BarcodeTextSize;
                    row.QrSize = item.QrSize;
                    row.CaptionSize = item.CaptionSize;
                    row.CaptionBold = item.CaptionBold;
                    row.ShowBarcodeContent = item.ShowBarcodeContent;
                    row.SizeLocked = item.SizeLocked;
                    row.PreferredFontSize = item.PreferredFontSize;
                    row.PreferredBarcodeHeight = item.PreferredBarcodeHeight;
                    row.PreferredBarcodeTextSize = item.PreferredBarcodeTextSize;
                    row.PreferredQrSize = item.PreferredQrSize;
                    row.PreferredCaptionSize = item.PreferredCaptionSize;
                    data.Items.Add(row);
                }
            }
            string json = Serializer.Serialize(data);
            File.WriteAllText(GetFilePath(data.Name), json, new UTF8Encoding(false));
        }

        public static List<TemplateInfo> ListTemplates()
        {
            List<TemplateInfo> result = new List<TemplateInfo>();
            try
            {
                if (!Directory.Exists(DataDirectory))
                {
                    return result;
                }
                string[] files = Directory.GetFiles(DataDirectory, "*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        string json = File.ReadAllText(files[i], Encoding.UTF8);
                        LabelTemplateData data = Serializer.Deserialize<LabelTemplateData>(json);
                        if (data == null)
                        {
                            continue;
                        }
                        TemplateInfo info = new TemplateInfo();
                        info.FilePath = files[i];
                        info.Name = string.IsNullOrEmpty(data.Name) ? Path.GetFileNameWithoutExtension(files[i]) : data.Name;
                        info.SavedAt = File.GetLastWriteTime(files[i]);
                        info.ItemCount = data.Items == null ? 0 : data.Items.Count;
                        info.Summary = BuildSummary(data.Items);
                        result.Add(info);
                    }
                    catch
                    {
                        // 忽略损坏或非模板的 JSON 文件
                    }
                }
            }
            catch
            {
                // 数据目录不可读时返回空列表
            }
            result.Sort(delegate(TemplateInfo a, TemplateInfo b)
            {
                return b.SavedAt.CompareTo(a.SavedAt);
            });
            return result;
        }

        private static string BuildSummary(List<LabelTemplateItemData> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return "空模板";
            }
            int text = 0;
            int barcode = 0;
            int qr = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                LabelTemplateItemData row = rows[i];
                if (row == null)
                {
                    continue;
                }
                if (row.Kind == (int)LabelItemKind.Text)
                {
                    text++;
                }
                else if (row.Kind == (int)LabelItemKind.Barcode)
                {
                    barcode++;
                }
                else if (row.Kind == (int)LabelItemKind.Qr)
                {
                    qr++;
                }
            }
            List<string> parts = new List<string>();
            if (text > 0)
            {
                parts.Add("文字 " + text);
            }
            if (barcode > 0)
            {
                parts.Add("条码 " + barcode);
            }
            if (qr > 0)
            {
                parts.Add("二维码 " + qr);
            }
            return (rows.Count + " 项 · " + string.Join(" / ", parts.ToArray()));
        }

        public static bool Delete(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool Rename(TemplateInfo info, string newName)
        {
            if (info == null)
            {
                return false;
            }
            LabelTemplateData data;
            Load(info.FilePath, out data);
            data.Name = (newName ?? "").Trim();
            string newPath = GetFilePath(data.Name);
            if (!string.Equals(newPath, info.FilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(newPath))
            {
                throw new IOException("已存在同名模板");
            }
            string json = Serializer.Serialize(data);
            File.WriteAllText(newPath, json, new UTF8Encoding(false));
            if (!string.Equals(newPath, info.FilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(info.FilePath))
            {
                File.Delete(info.FilePath);
            }
            return true;
        }

        public static List<LabelItem> Load(string filePath, out LabelTemplateData meta)
        {
            meta = null;
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            LabelTemplateData data = Serializer.Deserialize<LabelTemplateData>(json);
            if (data == null)
            {
                throw new InvalidDataException("模板文件格式无效");
            }
            meta = data;
            List<LabelItem> items = new List<LabelItem>();
            if (data.Items == null)
            {
                return items;
            }
            for (int i = 0; i < data.Items.Count; i++)
            {
                LabelTemplateItemData row = data.Items[i];
                if (row == null)
                {
                    continue;
                }
                LabelItem item = new LabelItem((LabelItemKind)row.Kind, row.Text ?? "");
                item.Caption = row.Caption ?? "";
                item.X = row.X;
                item.Y = row.Y;
                item.TextWidth = row.TextWidth > 0 ? row.TextWidth : 495;
                item.AutoWidth = row.AutoWidth;
                item.BarcodeWidth = row.BarcodeWidth;
                item.FontSize = row.FontSize > 0 ? row.FontSize : 9f;
                item.Bold = row.Bold;
                item.Align = (LabelAlign)row.Align;
                item.BarcodeHeight = row.BarcodeHeight > 0 ? row.BarcodeHeight : 58;
                item.BarcodeTextSize = row.BarcodeTextSize > 0 ? row.BarcodeTextSize : 7f;
                item.QrSize = row.QrSize > 0 ? row.QrSize : 180;
                item.CaptionSize = row.CaptionSize > 0 ? row.CaptionSize : 9f;
                item.CaptionBold = row.CaptionBold;
                item.ShowBarcodeContent = row.ShowBarcodeContent;
                item.SetPreferredSize(
                    row.PreferredFontSize > 0 ? row.PreferredFontSize : item.FontSize,
                    row.PreferredBarcodeHeight > 0 ? row.PreferredBarcodeHeight : item.BarcodeHeight,
                    row.PreferredBarcodeTextSize > 0 ? row.PreferredBarcodeTextSize : item.BarcodeTextSize,
                    row.PreferredQrSize > 0 ? row.PreferredQrSize : item.QrSize,
                    row.PreferredCaptionSize > 0 ? row.PreferredCaptionSize : item.CaptionSize);
                item.SizeLocked = row.SizeLocked;
                items.Add(item);
            }
            return items;
        }

        private static string SanitizeFileName(string name)
        {
            string source = (name ?? "").Trim();
            if (source.Length == 0)
            {
                source = "template";
            }
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < source.Length; i++)
            {
                char ch = source[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (ch == invalid[j])
                    {
                        bad = true;
                        break;
                    }
                }
                if (bad || ch < 32)
                {
                    builder.Append('_');
                }
                else
                {
                    builder.Append(ch);
                }
            }
            string result = builder.ToString().Trim().TrimEnd('.');
            if (result.Length == 0)
            {
                result = "template";
            }
            if (result.Length > 60)
            {
                result = result.Substring(0, 60).Trim();
            }
            return result;
        }
    }

    internal static class TemplatePrompt
    {
        public static string Ask(IWin32Window owner, string title, string initial)
        {
            using (Form form = new Form())
            {
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;
                form.ClientSize = new Size(348, 158);
                form.Font = Theme.Ui9;
                form.BackColor = Color.White;
                form.KeyPreview = true;

                Label label = new Label();
                label.Text = "模板名称";
                label.Left = 20;
                label.Top = 18;
                label.Width = 300;
                label.Height = 20;
                label.ForeColor = Theme.Muted;
                form.Controls.Add(label);

                Panel inputHost = new Panel();
                inputHost.Left = 20;
                inputHost.Top = 42;
                inputHost.Width = 308;
                inputHost.Height = 38;
                inputHost.BackColor = Color.FromArgb(248, 250, 253);
                form.Controls.Add(inputHost);

                TextBox input = new TextBox();
                input.BorderStyle = BorderStyle.None;
                input.Left = 10;
                input.Top = 10;
                input.Width = 288;
                input.Text = initial ?? "";
                input.Font = Theme.Input105;
                input.BackColor = Color.FromArgb(248, 250, 253);
                inputHost.Controls.Add(input);
                inputHost.Paint += delegate(object sender, PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    Rectangle rect = new Rectangle(0, 0, inputHost.Width - 1, inputHost.Height - 1);
                    Theme.DrawRound(e.Graphics, new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), 8f,
                        input.Focused ? Theme.Accent : Theme.InputBorder, 1f);
                };
                input.GotFocus += delegate { inputHost.Invalidate(); };
                input.LostFocus += delegate { inputHost.Invalidate(); };

                RoundedButton cancel = new RoundedButton();
                cancel.Text = "取消";
                cancel.Left = 160;
                cancel.Top = 104;
                cancel.Width = 76;
                cancel.Height = 32;
                cancel.SurfaceColor = Color.White;
                cancel.NormalBack = Color.White;
                cancel.HoverBack = Theme.AccentSoft;
                cancel.PressedBack = Theme.AccentSoft2;
                cancel.NormalFore = Theme.Muted;
                cancel.HoverFore = Theme.Text;
                cancel.BorderColor = Theme.SoftBorder;
                cancel.Font = Theme.Ui9;
                cancel.Radius = 8f;
                cancel.ShowFocusCue = false;
                form.Controls.Add(cancel);

                RoundedButton ok = new RoundedButton();
                ok.Text = "保存";
                ok.Left = 244;
                ok.Top = 104;
                ok.Width = 84;
                ok.Height = 32;
                ok.SurfaceColor = Color.White;
                ok.MakePrimary();
                ok.Font = Theme.Bold9;
                ok.Radius = 8f;
                ok.ShowFocusCue = false;
                form.Controls.Add(ok);

                DialogResult result = DialogResult.Cancel;
                ok.Click += delegate { result = DialogResult.OK; form.Close(); };
                cancel.Click += delegate { result = DialogResult.Cancel; form.Close(); };
                form.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.SuppressKeyPress = true;
                        result = DialogResult.OK;
                        form.Close();
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        result = DialogResult.Cancel;
                        form.Close();
                    }
                };
                form.Shown += delegate
                {
                    input.SelectAll();
                    input.Focus();
                };
                form.ShowDialog(owner);
                if (result != DialogResult.OK)
                {
                    return null;
                }
                string value = input.Text.Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }
}
