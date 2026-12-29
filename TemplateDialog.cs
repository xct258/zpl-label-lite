using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace ZplLabelLite
{
    internal sealed class TemplateDialog : Form
    {
        private readonly bool hasContent;
        private readonly Action<string> saveCurrent;
        private string activeName;

        private ListBox templateList;
        private Label emptyListLabel;
        private Panel previewPanel;
        private Label nameLabel;
        private Label summaryLabel;
        private Label metaLabel;
        private Label statusLabel;
        private RoundedButton saveButton;
        private RoundedButton useButton;
        private RoundedButton renameButton;
        private RoundedButton deleteButton;

        private Bitmap previewBitmap;
        private string previewError;

        public TemplateInfo SelectedTemplate;

        public string ActiveTemplateName
        {
            get { return activeName ?? ""; }
        }

        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                SetStyle(
                    ControlStyles.UserPaint |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
            }
        }

        public TemplateDialog(bool hasContent, string activeTemplateName, Action<string> saveCurrent)
        {
            this.hasContent = hasContent;
            this.activeName = activeTemplateName ?? "";
            this.saveCurrent = saveCurrent;

            Text = "标签模板";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(780, 540);
            Font = Theme.Ui9;
            BackColor = Theme.ListBg;
            KeyPreview = true;

            BuildHeader();
            BuildListCard();
            BuildDetailCard();
            BuildFooter();

            ReloadTemplates(null);
        }

        private void BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 72;
            header.BackColor = Color.White;
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.SoftBorder))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };
            Controls.Add(header);

            Label title = new Label();
            title.AutoSize = true;
            title.Left = 24;
            title.Top = 14;
            title.Text = "标签模板";
            title.Font = new Font(Theme.Ui9.FontFamily, 15f, FontStyle.Bold);
            title.ForeColor = Theme.Text;
            title.BackColor = Color.White;
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Left = 24;
            subtitle.Top = 44;
            subtitle.Text = "保存当前布局与内容，下次加载后修改文字即可快速打印";
            subtitle.Font = Theme.Ui85;
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Color.White;
            header.Controls.Add(subtitle);
        }

        private void BuildListCard()
        {
            Panel card = new Panel();
            card.Left = 20;
            card.Top = 84;
            card.Width = 350;
            card.Height = 368;
            card.BackColor = Theme.ListBg;
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF rect = new RectangleF(0.5f, 0.5f, card.Width - 1.5f, card.Height - 1.5f);
                Theme.FillRound(e.Graphics, rect, 10f, Color.White);
                Theme.DrawRound(e.Graphics, rect, 10f, Theme.SoftBorder, 1f);
            };
            Controls.Add(card);

            templateList = new ListBox();
            templateList.Left = 10;
            templateList.Top = 10;
            templateList.Width = 330;
            templateList.Height = 348;
            templateList.BorderStyle = BorderStyle.None;
            templateList.BackColor = Color.White;
            templateList.Font = Theme.Ui9;
            templateList.DrawMode = DrawMode.OwnerDrawFixed;
            templateList.ItemHeight = 68;
            templateList.IntegralHeight = false;
            templateList.DrawItem += DrawTemplateItem;
            templateList.SelectedIndexChanged += delegate { UpdatePreview(); UpdateButtons(); };
            templateList.DoubleClick += delegate { ChooseSelected(); };
            templateList.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ChooseSelected();
                }
                else if (e.KeyCode == Keys.Delete)
                {
                    e.SuppressKeyPress = true;
                    DeleteSelected();
                }
            };
            card.Controls.Add(templateList);

            emptyListLabel = new Label();
            emptyListLabel.Left = 32;
            emptyListLabel.Top = 110;
            emptyListLabel.Width = 286;
            emptyListLabel.Height = 140;
            emptyListLabel.Text = "还没有保存的模板\r\n\r\n点击下方「保存当前内容为模板」\r\n把当前布局和内容保存到这里";
            emptyListLabel.TextAlign = ContentAlignment.MiddleCenter;
            emptyListLabel.Font = Theme.Ui9;
            emptyListLabel.ForeColor = Theme.LightMuted;
            emptyListLabel.BackColor = Color.White;
            emptyListLabel.Visible = false;
            emptyListLabel.Click += delegate { SaveCurrentAsTemplate(); };
            card.Controls.Add(emptyListLabel);
            emptyListLabel.BringToFront();
        }

        private void BuildDetailCard()
        {
            Panel card = new Panel();
            card.Left = 386;
            card.Top = 84;
            card.Width = 374;
            card.Height = 368;
            card.BackColor = Theme.ListBg;
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF rect = new RectangleF(0.5f, 0.5f, card.Width - 1.5f, card.Height - 1.5f);
                Theme.FillRound(e.Graphics, rect, 10f, Color.White);
                Theme.DrawRound(e.Graphics, rect, 10f, Theme.SoftBorder, 1f);
            };
            Controls.Add(card);

            previewPanel = new BufferedPanel();
            previewPanel.Left = 14;
            previewPanel.Top = 14;
            previewPanel.Width = 346;
            previewPanel.Height = 208;
            previewPanel.BackColor = Color.White;
            previewPanel.Paint += PaintPreview;
            card.Controls.Add(previewPanel);

            nameLabel = new Label();
            nameLabel.Left = 18;
            nameLabel.Top = 234;
            nameLabel.Width = 338;
            nameLabel.Height = 28;
            nameLabel.Font = Theme.Bold115;
            nameLabel.ForeColor = Theme.Text;
            nameLabel.BackColor = Color.White;
            nameLabel.AutoEllipsis = true;
            nameLabel.Text = "未选择模板";
            card.Controls.Add(nameLabel);

            summaryLabel = new Label();
            summaryLabel.Left = 18;
            summaryLabel.Top = 266;
            summaryLabel.Width = 338;
            summaryLabel.Height = 22;
            summaryLabel.Font = Theme.Ui85;
            summaryLabel.ForeColor = Theme.Muted;
            summaryLabel.BackColor = Color.White;
            summaryLabel.AutoEllipsis = true;
            card.Controls.Add(summaryLabel);

            metaLabel = new Label();
            metaLabel.Left = 18;
            metaLabel.Top = 292;
            metaLabel.Width = 338;
            metaLabel.Height = 44;
            metaLabel.Font = Theme.Ui8;
            metaLabel.ForeColor = Theme.LightMuted;
            metaLabel.BackColor = Color.White;
            card.Controls.Add(metaLabel);
        }

        private void BuildFooter()
        {
            saveButton = MakeButton("保存当前内容为模板", 20, 466, 162, 36, true);
            saveButton.Click += delegate { SaveCurrentAsTemplate(); };
            saveButton.Enabled = hasContent;

            RoundedButton folderButton = MakeButton("打开文件夹", 190, 466, 100, 36, false);
            folderButton.Click += delegate
            {
                try
                {
                    Directory.CreateDirectory(TemplateStore.DataDirectory);
                    Process.Start("explorer.exe", TemplateStore.DataDirectory);
                }
                catch (Exception ex)
                {
                    ShowStatus("无法打开模板文件夹：" + ex.Message, Theme.Error);
                }
            };

            deleteButton = MakeButton("删除", 390, 466, 68, 36, false);
            deleteButton.Click += delegate { DeleteSelected(); };

            renameButton = MakeButton("重命名", 464, 466, 76, 36, false);
            renameButton.Click += delegate { RenameSelected(); };

            useButton = MakeButton("使用此模板", 548, 466, 212, 36, true);
            useButton.Click += delegate { ChooseSelected(); };

            statusLabel = new Label();
            statusLabel.Left = 22;
            statusLabel.Top = 510;
            statusLabel.Width = 738;
            statusLabel.Height = 20;
            statusLabel.Font = Theme.Ui8;
            statusLabel.ForeColor = Theme.Muted;
            statusLabel.BackColor = Theme.ListBg;
            Controls.Add(statusLabel);
        }

        private RoundedButton MakeButton(string text, int left, int top, int width, int height, bool primary)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Left = left;
            button.Top = top;
            button.Width = width;
            button.Height = height;
            button.SurfaceColor = Theme.ListBg;
            button.Radius = 9f;
            button.ShowFocusCue = false;
            if (primary)
            {
                button.MakePrimary();
                button.Font = Theme.Bold9;
            }
            else
            {
                button.NormalBack = Color.White;
                button.HoverBack = Theme.AccentSoft;
                button.PressedBack = Theme.AccentSoft2;
                button.NormalFore = Theme.Muted;
                button.HoverFore = Theme.Accent;
                button.BorderColor = Theme.SoftBorder;
                button.Font = Theme.Ui9;
            }
            Controls.Add(button);
            return button;
        }

        private void ReloadTemplates(string selectPath)
        {
            List<TemplateInfo> templates = TemplateStore.ListTemplates();
            templateList.BeginUpdate();
            templateList.Items.Clear();
            for (int i = 0; i < templates.Count; i++)
            {
                templateList.Items.Add(templates[i]);
            }
            templateList.EndUpdate();

            bool empty = templates.Count == 0;
            emptyListLabel.Visible = empty;
            if (empty)
            {
                templateList.SelectedIndex = -1;
            }
            else
            {
                int index = 0;
                if (!string.IsNullOrEmpty(selectPath))
                {
                    for (int i = 0; i < templates.Count; i++)
                    {
                        if (string.Equals(templates[i].FilePath, selectPath, StringComparison.OrdinalIgnoreCase))
                        {
                            index = i;
                            break;
                        }
                    }
                }
                templateList.SelectedIndex = index;
            }
            UpdatePreview();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool has = templateList.SelectedItem != null;
            useButton.Enabled = has;
            renameButton.Enabled = has;
            deleteButton.Enabled = has;
            saveButton.Enabled = hasContent;
        }

        private void UpdatePreview()
        {
            if (previewBitmap != null)
            {
                previewBitmap.Dispose();
                previewBitmap = null;
            }
            previewError = null;
            TemplateInfo info = templateList.SelectedItem as TemplateInfo;
            if (info == null)
            {
                nameLabel.Text = "未选择模板";
                summaryLabel.Text = "";
                metaLabel.Text = "";
                previewPanel.Invalidate();
                return;
            }

            nameLabel.Text = info.Name;
            summaryLabel.Text = info.Summary + "  ·  " + info.SavedAt.ToString("yyyy-MM-dd HH:mm");
            metaLabel.Text = "";
            try
            {
                LabelTemplateData meta;
                List<LabelItem> items = TemplateStore.Load(info.FilePath, out meta);
                if (!meta.ManualLayout)
                {
                    LabelRenderer.Arrange(items, meta.AutoFit, meta.AutoTextMax > 0 ? meta.AutoTextMax : 24f);
                }
                LabelContent content = new LabelContent();
                content.Items = items;
                LabelResult result = LabelRenderer.Render(content);
                previewBitmap = result.Preview;
                if (!string.IsNullOrEmpty(result.Error))
                {
                    previewError = result.Error;
                }
                string layout = meta.ManualLayout ? "自由布局" : "自动排列";
                string fit = meta.AutoFit ? "自动适配" : "手动尺寸";
                string level = "标准";
                if (meta.AutoTextMax > 0)
                {
                    if (meta.AutoTextMax <= 18f)
                    {
                        level = "小";
                    }
                    else if (meta.AutoTextMax >= 30f)
                    {
                        level = "大";
                    }
                }
                metaLabel.Text = layout + " · " + fit + (meta.AutoFit ? " · 字号 " + level : "");
            }
            catch (Exception ex)
            {
                previewError = ex.Message;
            }
            previewPanel.Invalidate();
        }

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, previewPanel.Width - 1.5f, previewPanel.Height - 1.5f);
            Theme.FillRound(g, rect, 8f, Color.FromArgb(248, 250, 253));
            Theme.DrawRound(g, rect, 8f, Color.FromArgb(232, 238, 247), 1f);

            if (previewBitmap != null)
            {
                float maxW = previewPanel.Width - 24f;
                float maxH = previewPanel.Height - 24f;
                float scale = Math.Min(maxW / previewBitmap.Width, maxH / previewBitmap.Height);
                int w = (int)Math.Round(previewBitmap.Width * scale);
                int h = (int)Math.Round(previewBitmap.Height * scale);
                int x = (previewPanel.Width - w) / 2;
                int y = (previewPanel.Height - h) / 2;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.FillRectangle(Brushes.White, x, y, w, h);
                g.DrawImage(previewBitmap, new Rectangle(x, y, w, h));
                using (Pen pen = new Pen(Color.FromArgb(214, 222, 234)))
                {
                    g.DrawRectangle(pen, x, y, w, h);
                }
            }
            else
            {
                string text = string.IsNullOrEmpty(previewError) ? "选择左侧模板查看预览" : "预览失败：" + previewError;
                TextRenderer.DrawText(
                    g,
                    text,
                    Theme.Ui85,
                    previewPanel.ClientRectangle,
                    string.IsNullOrEmpty(previewError) ? Theme.LightMuted : Theme.Error,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.WordBreak |
                    TextFormatFlags.NoPrefix);
            }
        }

        private void DrawTemplateItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= templateList.Items.Count)
            {
                return;
            }
            TemplateInfo info = templateList.Items[e.Index] as TemplateInfo;
            if (info == null)
            {
                return;
            }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Rectangle bounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 4, e.Bounds.Width - 9, e.Bounds.Height - 9);
            Color fill = selected ? Theme.AccentSoft : Color.FromArgb(249, 251, 254);
            Color border = selected ? Theme.Accent : Color.FromArgb(232, 238, 247);
            Theme.FillRound(g, bounds, 9f, fill);
            Theme.DrawRound(g, new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1f, bounds.Height - 1f), 9f, border, 1f);

            Rectangle icon = new Rectangle(bounds.X + 12, bounds.Y + 13, 34, 34);
            Theme.FillRound(g, icon, 8f, Color.White);
            Theme.DrawRound(g, new RectangleF(icon.X + 0.5f, icon.Y + 0.5f, icon.Width - 1f, icon.Height - 1f), 8f, Color.FromArgb(224, 232, 244), 1f);
            using (Pen line = new Pen(selected ? Theme.Accent : Color.FromArgb(148, 163, 184), 1.6f))
            {
                g.DrawLine(line, icon.X + 9, icon.Y + 11, icon.X + 24, icon.Y + 11);
                g.DrawLine(line, icon.X + 9, icon.Y + 17, icon.X + 21, icon.Y + 17);
                g.DrawLine(line, icon.X + 9, icon.Y + 23, icon.X + 17, icon.Y + 23);
            }

            TextRenderer.DrawText(
                g,
                info.Name,
                Theme.Bold9,
                new Rectangle(bounds.X + 56, bounds.Y + 8, bounds.Width - 68, 21),
                Theme.Text,
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(
                g,
                info.Summary,
                Theme.Ui8,
                new Rectangle(bounds.X + 56, bounds.Y + 29, bounds.Width - 68, 19),
                selected ? Theme.AccentDark : Theme.Muted,
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(
                g,
                info.SavedAt.ToString("MM-dd HH:mm"),
                Theme.Ui75,
                new Rectangle(bounds.X + 56, bounds.Y + 45, bounds.Width - 68, 16),
                Theme.LightMuted,
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
        }

        private void SaveCurrentAsTemplate()
        {
            if (!hasContent)
            {
                ShowStatus("当前标签没有内容，无法保存模板", Theme.Warn);
                return;
            }
            string suggested = string.IsNullOrEmpty(activeName)
                ? "标签模板 " + DateTime.Now.ToString("MM-dd HHmm")
                : activeName;
            string name = TemplatePrompt.Ask(this, "保存为模板", suggested);
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            string path = TemplateStore.GetFilePath(name);
            bool sameAsActive = !string.IsNullOrEmpty(activeName) && string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase);
            if (File.Exists(path) && !sameAsActive)
            {
                DialogResult overwrite = MessageBox.Show(
                    this,
                    "模板「" + name + "」已存在，是否覆盖？",
                    "保存模板",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (overwrite != DialogResult.Yes)
                {
                    return;
                }
            }
            try
            {
                if (saveCurrent != null)
                {
                    saveCurrent(name);
                }
                activeName = name;
                ReloadTemplates(path);
                ShowStatus("已保存模板：" + name, Theme.Success);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存模板失败：" + ex.Message, "保存模板", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RenameSelected()
        {
            TemplateInfo info = templateList.SelectedItem as TemplateInfo;
            if (info == null)
            {
                return;
            }
            string name = TemplatePrompt.Ask(this, "重命名模板", info.Name);
            if (string.IsNullOrEmpty(name) || string.Equals(name, info.Name, StringComparison.Ordinal))
            {
                return;
            }
            try
            {
                bool wasActive = string.Equals(activeName, info.Name, StringComparison.OrdinalIgnoreCase);
                TemplateStore.Rename(info, name);
                if (wasActive)
                {
                    activeName = name;
                }
                ReloadTemplates(TemplateStore.GetFilePath(name));
                ShowStatus("已重命名为：" + name, Theme.Success);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "重命名失败：" + ex.Message, "重命名模板", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteSelected()
        {
            TemplateInfo info = templateList.SelectedItem as TemplateInfo;
            if (info == null)
            {
                return;
            }
            DialogResult confirm = MessageBox.Show(
                this,
                "确定删除模板「" + info.Name + "」吗？此操作不可恢复。",
                "删除模板",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
            {
                return;
            }
            string deleted = info.Name;
            if (TemplateStore.Delete(info.FilePath))
            {
                if (string.Equals(activeName, info.Name, StringComparison.OrdinalIgnoreCase))
                {
                    activeName = "";
                }
                ReloadTemplates(null);
                ShowStatus("已删除模板：" + deleted, Theme.Muted);
                return;
            }
            ShowStatus("删除模板失败，请检查文件是否被占用", Theme.Error);
        }

        private void ChooseSelected()
        {
            TemplateInfo info = templateList.SelectedItem as TemplateInfo;
            if (info == null)
            {
                return;
            }
            SelectedTemplate = info;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowStatus(string text, Color color)
        {
            statusLabel.Text = text ?? "";
            statusLabel.ForeColor = color;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && previewBitmap != null)
            {
                previewBitmap.Dispose();
                previewBitmap = null;
            }
            base.Dispose(disposing);
        }
    }
}
