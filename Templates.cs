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
                form.ClientSize = new Size(320, 126);
                form.Font = Theme.Ui9;
                form.BackColor = Color.White;

                Label label = new Label();
                label.Text = "模板名称";
                label.Left = 16;
                label.Top = 16;
                label.Width = 280;
                label.Height = 20;
                label.ForeColor = Theme.Muted;
                form.Controls.Add(label);

                TextBox input = new TextBox();
                input.Left = 16;
                input.Top = 40;
                input.Width = 288;
                input.Text = initial ?? "";
                input.Font = Theme.Input105;
                form.Controls.Add(input);

                Button ok = new Button();
                ok.Text = "保存";
                ok.Left = 150;
                ok.Top = 84;
                ok.Width = 72;
                ok.Height = 28;
                ok.DialogResult = DialogResult.OK;
                form.Controls.Add(ok);

                Button cancel = new Button();
                cancel.Text = "取消";
                cancel.Left = 232;
                cancel.Top = 84;
                cancel.Width = 72;
                cancel.Height = 28;
                cancel.DialogResult = DialogResult.Cancel;
                form.Controls.Add(cancel);

                form.AcceptButton = ok;
                form.CancelButton = cancel;
                input.SelectAll();
                if (form.ShowDialog(owner) != DialogResult.OK)
                {
                    return null;
                }
                string value = input.Text.Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }
}
