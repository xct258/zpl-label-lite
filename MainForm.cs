using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace ZplLabelLite
{
    internal sealed class MainForm : Form
    {
        internal const string PrinterHost = "10.85.21.231";
        internal const int PrinterPort = 9100;
        private const int PrintCopies = 1;

        private const int RightPanelWidth = 404;
        private const int CardWidth = 346;

        private readonly List<TextBox> inputs = new List<TextBox>();
        private readonly List<CardPanel> cards = new List<CardPanel>();
        private readonly List<CardBinding> bindings = new List<CardBinding>();
        private bool syncing;

        private List<LabelItem> items;
        private FlowLayoutPanel itemList;
        private PillLabel countChip;
        private RoundedButton printButton;
        private StatusView statusView;
        private PreviewControl preview;
        private Panel emptyState;
        private Control emptyIcon;
        private Label emptyTitle;
        private Label emptySubtitle;
        private RoundedButton emptyAddText;
        private RoundedButton emptyAddBarcode;
        private RoundedButton emptyAddQr;
        private ToolTip tips;
        private LabelResult current;
        private bool busy;
        private bool manualLayout;
        private bool autoFit = true;
        private float autoTextMax = 24f;
        private int activeIndex = -1;
        private Timer previewTimer;

        private sealed class CardBinding
        {
            public Stepper Size;
            public Stepper BarHeight;
            public Stepper Hrt;
            public Stepper QrSize;
            public RoundedButton Bold;
            public SegmentControl Align;
            public RoundedButton Lock;
            public Stepper CaptionSize;
            public RoundedButton CaptionBold;
            public RoundedButton BarcodeContent;
        }

        public MainForm()
        {
            items = new List<LabelItem>();

            previewTimer = new System.Windows.Forms.Timer();
            previewTimer.Interval = 120;
            previewTimer.Tick += delegate
            {
                previewTimer.Stop();
                RefreshPreviewNow();
            };

            BuildUi();
            BuildRows();
            RefreshPreviewNow();
        }

        #region 界面搭建

        private void BuildUi()
        {
            Text = "ZPL 标签打印 Lite";
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(1120, work.Width - 40);
            int windowHeight = Math.Min(740, work.Height - 60);
            if (windowWidth < 1000)
            {
                windowWidth = Math.Min(1000, work.Width);
            }
            if (windowHeight < 680)
            {
                windowHeight = Math.Min(680, work.Height);
            }

            ClientSize = new Size(windowWidth, windowHeight);
            MinimumSize = new Size(
                Math.Min(1000, windowWidth + 16),
                Math.Min(700, windowHeight + 39));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.ListBg;
            Font = Theme.Ui9;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // 某些环境无法提取图标，忽略
            }

            tips = new ToolTip();
            tips.AutoPopDelay = 5000;
            tips.ShowAlways = true;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Padding = Padding.Empty;
            root.Margin = Padding.Empty;
            root.BackColor = Theme.ListBg;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, RightPanelWidth));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            preview = new PreviewControl();
            preview.Dock = DockStyle.Fill;
            preview.Margin = Padding.Empty;
            preview.Items = items;
            preview.SelectionChanged = delegate(int index)
            {
                SetActiveIndex(index);
                ScrollCardIntoView(index);
                if (!IsHandleCreated)
                {
                    return;
                }
            };
            preview.ItemChanged = delegate
            {
                manualLayout = true;
                SyncActive();
                RefreshPreviewNow();
            };
            preview.ItemActivated = delegate(int index)
            {
                SetActiveIndex(index);
                FocusInput(index);
            };
            preview.ArrangeRequested = delegate
            {
                manualLayout = false;
                RefreshPreviewNow();
            };
            preview.DeleteRequested = delegate(int index)
            {
                DeleteItem(index);
            };
            preview.LayoutOptionsChanged = delegate
            {
                autoFit = preview.AutoFitEnabled;
                autoTextMax = preview.AutoTextMax;
                RefreshPreviewNow();
            };
            root.Controls.Add(preview, 0, 0);
            tips.SetToolTip(preview, "拖动可移动；拖动右下角缩放；滚轮可调大小；右键可自动排列");

            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.Margin = Padding.Empty;
            right.Padding = Padding.Empty;
            right.BackColor = Color.White;
            right.ColumnCount = 1;
            right.RowCount = 3;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 68f));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 132f));
            root.Controls.Add(right, 1, 0);

            BuildHeader(right);

            Panel listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Margin = Padding.Empty;
            listHost.BackColor = Theme.ListBg;
            right.Controls.Add(listHost, 0, 1);

            itemList = new FlowLayoutPanel();
            itemList.Dock = DockStyle.Fill;
            itemList.Margin = Padding.Empty;
            itemList.BackColor = Theme.ListBg;
            itemList.FlowDirection = FlowDirection.TopDown;
            itemList.WrapContents = false;
            itemList.AutoScroll = true;
            itemList.Padding = new Padding(20, 12, 20, 12);
            itemList.HorizontalScroll.Enabled = false;
            itemList.HorizontalScroll.Visible = false;
            listHost.Controls.Add(itemList);

            emptyState = BuildEmptyState();
            emptyState.Dock = DockStyle.Fill;
            emptyState.Margin = Padding.Empty;
            emptyState.Visible = false;
            listHost.Controls.Add(emptyState);
            emptyState.BringToFront();
            emptyState.Resize += delegate { LayoutEmptyState(); };

            BuildFooter(right);
        }

        private void BuildHeader(Control parent)
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.Margin = Padding.Empty;
            header.BackColor = Color.White;
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.SoftBorder))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };
            parent.Controls.Add(header);

            Label section = new Label();
            section.AutoSize = true;
            section.Left = 22;
            section.Top = 21;
            section.Text = "标签内容";
            section.Font = Theme.Bold115;
            section.ForeColor = Theme.Text;
            section.BackColor = Color.White;
            header.Controls.Add(section);

            countChip = new PillLabel();
            countChip.Left = 100;
            countChip.Top = 23;
            countChip.Height = 22;
            countChip.Text = "0 项";
            countChip.SurfaceColor = Color.White;
            countChip.FillColor = Theme.ThumbBg;
            countChip.TextColor = Theme.Muted;
            countChip.Font = Theme.Ui8;
            countChip.Fit();
            header.Controls.Add(countChip);

            RoundedButton templateButton = MakeHeaderButton(header, "模板", 144, 19, 48);
            templateButton.Click += delegate { ShowTemplateMenu(templateButton); };
            tips.SetToolTip(templateButton, "保存当前为模板 / 从模板新建");

            RoundedButton addText = MakeHeaderButton(header, "+ 文字", 198, 19, 58);
            addText.Click += delegate { AddTextItem(); };
            tips.SetToolTip(addText, "添加一行文字（Ctrl+T）");

            RoundedButton addBarcode = MakeHeaderButton(header, "+ 条码", 260, 19, 58);
            addBarcode.Click += delegate { AddBarcodeItem(); };
            tips.SetToolTip(addBarcode, "添加一个 Code 128 条码（Ctrl+Shift+B）");

            RoundedButton addQr = MakeHeaderButton(header, "+ 二维码", 322, 19, 58);
            addQr.Click += delegate { AddQrItem(); };
            tips.SetToolTip(addQr, "添加一个二维码（Ctrl+Shift+Q）");
        }

        private void BuildFooter(Control parent)
        {
            Panel action = new Panel();
            action.Dock = DockStyle.Fill;
            action.Margin = Padding.Empty;
            action.BackColor = Color.White;
            action.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.SoftBorder))
                {
                    e.Graphics.DrawLine(pen, 0, 0, action.Width, 0);
                }
            };
            parent.Controls.Add(action);

            printButton = new RoundedButton();
            printButton.Text = "打印标签";
            printButton.Left = 20;
            printButton.Top = 16;
            printButton.Width = RightPanelWidth - 40;
            printButton.Height = 48;
            printButton.SurfaceColor = Color.White;
            printButton.MakePrimary();
            printButton.Radius = 10f;
            printButton.Font = Theme.Bold115;
            printButton.Click += delegate { PrintLabel(); };
            action.Controls.Add(printButton);
            tips.SetToolTip(printButton, "发送到 " + PrinterHost + ":" + PrinterPort + "（Ctrl+P）");

            statusView = new StatusView();
            statusView.Left = 20;
            statusView.Top = 76;
            statusView.Width = RightPanelWidth - 40;
            statusView.Height = 20;
            statusView.BackColor = Color.White;
            statusView.Text = "正在准备…";
            statusView.ForeColor = Theme.Muted;
            statusView.DotColor = Theme.LightMuted;
            action.Controls.Add(statusView);

            Label meta = new Label();
            meta.Left = 20;
            meta.Top = 101;
            meta.Width = RightPanelWidth - 40;
            meta.Height = 18;
            meta.Text = PrinterHost + ":" + PrinterPort + "  ·  每次 1 张  ·  Ctrl+P 打印";
            meta.Font = Theme.Ui75;
            meta.ForeColor = Theme.LightMuted;
            meta.BackColor = Color.White;
            action.Controls.Add(meta);
        }

        private void ShowTemplateMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.Ui9;
            ToolStripMenuItem save = new ToolStripMenuItem("保存当前为模板…");
            save.Click += delegate { SaveTemplateDialog(); };
            menu.Items.Add(save);
            menu.Items.Add(new ToolStripSeparator());

            List<TemplateInfo> templates = TemplateStore.ListTemplates();
            if (templates.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("暂无已保存模板");
                none.Enabled = false;
                menu.Items.Add(none);
            }
            else
            {
                for (int i = 0; i < templates.Count; i++)
                {
                    TemplateInfo info = templates[i];
                    ToolStripMenuItem entry = new ToolStripMenuItem(info.Name);
                    entry.ToolTipText = info.FilePath;
                    entry.Click += delegate { LoadTemplate(info); };
                    menu.Items.Add(entry);
                }
            }
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem folder = new ToolStripMenuItem("打开模板文件夹");
            folder.Click += delegate
            {
                try
                {
                    Directory.CreateDirectory(TemplateStore.DataDirectory);
                    System.Diagnostics.Process.Start("explorer.exe", TemplateStore.DataDirectory);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "无法打开模板目录：" + ex.Message, "模板", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            menu.Items.Add(folder);
            menu.Show(anchor, new Point(0, anchor.Height));
        }

        private void SaveTemplateDialog()
        {
            if (!HasContent())
            {
                MessageBox.Show(this, "当前没有内容可保存为模板。", "保存模板", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = TemplatePrompt.Ask(this, "保存为模板", "");
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            string path = TemplateStore.GetFilePath(name);
            if (File.Exists(path))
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
                TemplateStore.Save(name, manualLayout, autoFit, autoTextMax, items);
                RefreshPreviewNow();
                SetStatus("已保存模板：" + name, Theme.Accent);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存模板失败：" + ex.Message, "保存模板", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadTemplate(TemplateInfo info)
        {
            if (items.Count > 0)
            {
                DialogResult replace = MessageBox.Show(
                    this,
                    "加载模板「" + info.Name + "」将替换当前标签内容，是否继续？",
                    "使用模板",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (replace != DialogResult.Yes)
                {
                    return;
                }
            }
            try
            {
                LabelTemplateData meta;
                List<LabelItem> loaded = TemplateStore.Load(info.FilePath, out meta);
                items = loaded;
                manualLayout = meta.ManualLayout;
                autoFit = meta.AutoFit;
                autoTextMax = meta.AutoTextMax > 0 ? meta.AutoTextMax : 24f;
                preview.SetLayoutOptions(autoFit, autoTextMax);
                activeIndex = -1;
                BuildRows();
                preview.ActiveIndex = -1;
                RefreshPreviewNow();
                SetStatus("已加载模板：" + (string.IsNullOrEmpty(meta.Name) ? info.Name : meta.Name), Theme.Accent);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "加载模板失败：" + ex.Message, "使用模板", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private RoundedButton MakeHeaderButton(Control parent, string text, int x, int y, int width = 68)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Left = x;
            button.Top = y;
            button.Width = width;
            button.Height = 30;
            button.SurfaceColor = Color.White;
            button.NormalBack = Color.White;
            button.HoverBack = Theme.AccentSoft;
            button.PressedBack = Theme.AccentSoft2;
            button.NormalFore = Theme.Accent;
            button.HoverFore = Theme.AccentDark;
            button.BorderColor = Color.FromArgb(216, 226, 240);
            button.Font = Theme.Ui9;
            button.Radius = 8f;
            button.ShowFocusCue = false;
            parent.Controls.Add(button);
            return button;
        }

        private static void StyleBarcodeContentButton(RoundedButton button, LabelItem item)
        {
            if (button == null)
            {
                return;
            }
            bool show = item == null || item.ShowBarcodeContent;
            button.Text = show ? "显示内容" : "隐藏内容";
            if (show)
            {
                button.NormalBack = Theme.AccentSoft;
                button.HoverBack = Theme.AccentSoft2;
                button.PressedBack = Theme.AccentSoft2;
                button.NormalFore = Theme.Accent;
                button.HoverFore = Theme.AccentDark;
            }
            else
            {
                button.NormalBack = Color.White;
                button.HoverBack = Theme.AccentSoft;
                button.PressedBack = Theme.AccentSoft2;
                button.NormalFore = Theme.Muted;
                button.HoverFore = Theme.Accent;
            }
            button.Invalidate();
        }

        private static void StyleLockButton(RoundedButton button, LabelItem item)
        {
            if (button == null)
            {
                return;
            }
            if (item != null && item.SizeLocked)
            {
                button.Text = "锁定";
                button.NormalBack = Color.FromArgb(255, 244, 229);
                button.HoverBack = Color.FromArgb(255, 237, 213);
                button.PressedBack = Color.FromArgb(254, 226, 190);
                button.NormalFore = Color.FromArgb(180, 83, 9);
                button.HoverFore = Color.FromArgb(146, 64, 14);
            }
            else
            {
                button.Text = "自动";
                button.NormalBack = Color.White;
                button.HoverBack = Theme.AccentSoft;
                button.PressedBack = Theme.AccentSoft2;
                button.NormalFore = Theme.Accent;
                button.HoverFore = Theme.AccentDark;
            }
            button.Invalidate();
        }

        private RoundedButton MakeMiniButton(Control parent, string text, int left)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Left = left;
            button.Top = 9;
            button.Width = 24;
            button.Height = 24;
            button.SurfaceColor = Color.White;
            button.NormalBack = Color.White;
            button.HoverBack = Color.FromArgb(238, 244, 252);
            button.PressedBack = Color.FromArgb(228, 237, 250);
            button.NormalFore = Color.FromArgb(100, 116, 139);
            button.HoverFore = Theme.SubtleText;
            button.ShowBorder = false;
            button.Radius = 6f;
            button.Font = Theme.Ui10;
            button.TabStop = false;
            button.ShowFocusCue = false;
            parent.Controls.Add(button);
            return button;
        }

        #endregion

        #region 列表与卡片

        private void UpdateCount()
        {
            countChip.Text = items.Count + " 项";
            countChip.Fit();
        }

        private void BuildRows(int focusIndex = -1)
        {
            Point scroll = itemList.AutoScrollPosition;

            itemList.SuspendLayout();
            for (int i = itemList.Controls.Count - 1; i >= 0; i--)
            {
                Control old = itemList.Controls[i];
                itemList.Controls.RemoveAt(i);
                old.Dispose();
            }
            inputs.Clear();
            cards.Clear();
            bindings.Clear();
            if (preview != null)
            {
                preview.Items = items;
            }
            UpdateCount();

            if (items.Count == 0)
            {
                activeIndex = -1;
                manualLayout = false;
                if (preview != null)
                {
                    preview.ActiveIndex = -1;
                    preview.Invalidate();
                }
                if (emptyState != null)
                {
                    LayoutEmptyState();
                    emptyState.Visible = true;
                    emptyState.BringToFront();
                }
                itemList.ResumeLayout();
                return;
            }

            if (emptyState != null)
            {
                emptyState.Visible = false;
            }

            for (int i = 0; i < items.Count; i++)
            {
                TextBox input;
                CardPanel card = BuildItemCard(items[i], i, out input);
                inputs.Add(input);
                cards.Add(card);
                itemList.Controls.Add(card);
            }
            itemList.ResumeLayout();

            if (focusIndex >= 0 && focusIndex < inputs.Count)
            {
                activeIndex = focusIndex;
                SetActiveIndex(focusIndex);
                itemList.ScrollControlIntoView(cards[focusIndex]);

                TextBox box = inputs[focusIndex];
                if (IsHandleCreated)
                {
                    BeginInvoke(new Action(delegate { FocusBox(box, true); }));
                }
                else
                {
                    FocusBox(box, true);
                }
            }
            else
            {
                if (scroll.Y != 0 || scroll.X != 0)
                {
                    itemList.AutoScrollPosition = new Point(Math.Abs(scroll.X), Math.Abs(scroll.Y));
                }
                if (activeIndex >= 0 && activeIndex < cards.Count)
                {
                    SetActiveIndex(activeIndex);
                }
            }
        }

        private CardPanel BuildItemCard(LabelItem item, int index, out TextBox input)
        {
            bool isBarcode = item.Kind == LabelItemKind.Barcode;
            bool isQr = item.Kind == LabelItemKind.Qr;
            CardBinding binding = new CardBinding();

            CardPanel card = new CardPanel();
            card.Width = CardWidth;
            card.Height = (isQr || isBarcode) ? 148 : 86;
            card.Margin = new Padding(0, 0, 0, 10);
            card.SurfaceColor = Theme.ListBg;

            PillLabel badge = new PillLabel();
            badge.Text = isQr ? "二维码" : isBarcode ? "条码" : "文字";
            badge.Left = 12;
            badge.Top = 12;
            badge.Width = isQr ? 52 : 40;
            badge.Height = 20;
            badge.SurfaceColor = Color.White;
            badge.Font = Theme.Ui8;
            if (isQr)
            {
                badge.FillColor = Color.FromArgb(226, 247, 242);
                badge.TextColor = Color.FromArgb(15, 118, 110);
            }
            else if (isBarcode)
            {
                badge.FillColor = Color.FromArgb(255, 244, 229);
                badge.TextColor = Color.FromArgb(180, 83, 9);
            }
            else
            {
                badge.FillColor = Color.FromArgb(238, 242, 247);
                badge.TextColor = Color.FromArgb(71, 85, 105);
            }
            card.Controls.Add(badge);

            if (isQr)
            {
                Stepper qrSize = MakeStepper(
                    card, 70, 9, 100, "大小", "", item.QrSize,
                    LabelRenderer.QrSizeMin, LabelRenderer.QrSizeMax, 10, 0);
                qrSize.ValueChanged += delegate
                {
                    SetActiveIndex(index);
                    item.QrSize = (int)Math.Round(qrSize.Value);
                    item.LockSize();
                    RefreshPreview();
                };
                tips.SetToolTip(qrSize, "二维码大小，单位点（Ctrl+Shift+↑ / Ctrl+Shift+↓）");
                binding.QrSize = qrSize;
            }
            else if (isBarcode)
            {
                Stepper barHeight = MakeStepper(
                    card, 58, 9, 90, "高", "", item.BarcodeHeight,
                    LabelRenderer.BarcodeHeightMin, LabelRenderer.BarcodeHeightMax, 4, 0);
                barHeight.ValueChanged += delegate
                {
                    SetActiveIndex(index);
                    item.BarcodeHeight = (int)Math.Round(barHeight.Value);
                    item.LockSize();
                    RefreshPreview();
                };
                tips.SetToolTip(barHeight, "条码高度，单位点（Ctrl+↑ / Ctrl+↓）");
                binding.BarHeight = barHeight;

                Stepper hrt = MakeStepper(
                    card, 152, 9, 92, "字", "pt", item.BarcodeTextSize,
                    LabelRenderer.BarcodeTextMin, LabelRenderer.BarcodeTextMax, 0.5, 1);
                hrt.ValueChanged += delegate
                {
                    SetActiveIndex(index);
                    item.BarcodeTextSize = (float)hrt.Value;
                    item.LockSize();
                    RefreshPreview();
                };
                tips.SetToolTip(hrt, "条码下方字符大小（Ctrl+Shift+↑ / Ctrl+Shift+↓）");
                binding.Hrt = hrt;
            }
            else
            {
                Stepper size = MakeStepper(
                    card, 54, 9, 96, "字号", "pt", item.FontSize,
                    LabelRenderer.TextSizeMin, LabelRenderer.TextSizeMax, 0.5, 1);
                size.ValueChanged += delegate
                {
                    SetActiveIndex(index);
                    item.FontSize = (float)size.Value;
                    LabelRenderer.FitTextWidth(item);
                    item.LockSize();
                    RefreshPreview();
                };
                tips.SetToolTip(size, "字号（Ctrl+减号 / Ctrl+加号）");
                binding.Size = size;

                RoundedButton bold = MakeMiniButton(card, "B", 154);
                bold.Font = Theme.Bold9;
                StyleBoldButton(bold, item.Bold);
                bold.Click += delegate
                {
                    if (syncing)
                    {
                        return;
                    }
                    SetActiveIndex(index);
                    item.Bold = !item.Bold;
                    LabelRenderer.FitTextWidth(item);
                    StyleBoldButton(bold, item.Bold);
                    RefreshPreview();
                };
                tips.SetToolTip(bold, "加粗（Ctrl+B）");
                binding.Bold = bold;

                SegmentControl align = MakeAlignControl(card, 182, item.Align);
                align.SelectedIndexChanged += delegate
                {
                    if (syncing)
                    {
                        return;
                    }
                    SetActiveIndex(index);
                    ApplyTextAlignment(item, (LabelAlign)align.SelectedIndex);
                    RefreshPreview();
                };
                tips.SetToolTip(align, "文字对齐（Ctrl+L / Ctrl+E / Ctrl+R）");
                binding.Align = align;
            }

            RoundedButton up = MakeMiniButton(card, "↑", CardWidth - 92);
            tips.SetToolTip(up, "上移（输入框内 Alt+↑）");
            up.Click += delegate { MoveItem(index, -1); };

            RoundedButton down = MakeMiniButton(card, "↓", CardWidth - 64);
            tips.SetToolTip(down, "下移（输入框内 Alt+↓）");
            down.Click += delegate { MoveItem(index, 1); };

            RoundedButton remove = MakeMiniButton(card, "×", CardWidth - 36);
            remove.HoverBack = Color.FromArgb(254, 236, 236);
            remove.HoverFore = Theme.Error;
            tips.SetToolTip(remove, "删除这一项");
            remove.Click += delegate { DeleteItem(index); };

            int inputWidth = (isQr || isBarcode) ? CardWidth - 24 : CardWidth - 70;
            TextBox textBox = AddInput(card, 12, 44, inputWidth, 32);
            textBox.Text = item.Text;
            if (isBarcode)
            {
                textBox.Font = new Font(
                    LabelRenderer.MonoFontFamily,
                    10.5f,
                    FontStyle.Regular,
                    GraphicsUnit.Point);
                CenterSingleLine(textBox);
            }
            textBox.TextChanged += delegate
            {
                item.Text = textBox.Text;
                LabelRenderer.FitTextWidth(item);
                RefreshPreview();
            };
            textBox.GotFocus += delegate { SetActiveIndex(index); };
            textBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && !e.Control && !e.Shift && !e.Alt)
                {
                    e.SuppressKeyPress = true;
                    if (index >= items.Count - 1)
                    {
                        SetActiveIndex(index);
                        LabelItemKind kind = items[index].Kind;
                        if (kind == LabelItemKind.Barcode)
                        {
                            AddBarcodeItem();
                        }
                        else if (kind == LabelItemKind.Qr)
                        {
                            AddQrItem();
                        }
                        else
                        {
                            AddTextItem();
                        }
                    }
                    else
                    {
                        FocusInput(index + 1);
                    }
                    return;
                }
                if (e.Alt && e.KeyCode == Keys.Up)
                {
                    e.SuppressKeyPress = true;
                    MoveItem(index, -1);
                    return;
                }
                if (e.Alt && e.KeyCode == Keys.Down)
                {
                    e.SuppressKeyPress = true;
                    MoveItem(index, 1);
                }
            };

            if (isQr || isBarcode)
            {
                Label captionLabel = new Label();
                captionLabel.Left = 12;
                captionLabel.Top = 88;
                captionLabel.Width = 28;
                captionLabel.Height = 20;
                captionLabel.Text = "说明";
                captionLabel.Font = Theme.Ui8;
                captionLabel.ForeColor = Theme.Muted;
                captionLabel.BackColor = Theme.ListBg;
                captionLabel.TextAlign = ContentAlignment.MiddleLeft;
                card.Controls.Add(captionLabel);

                TextBox captionBox = AddInput(card, 44, 80, CardWidth - 102, 30);
                captionBox.Text = item.Caption ?? "";
                captionBox.TextChanged += delegate
                {
                    item.Caption = captionBox.Text;
                    RefreshPreview();
                };
                captionBox.GotFocus += delegate { SetActiveIndex(index); };
                captionLabel.MouseDown += delegate { FocusBox(captionBox, false); };
                tips.SetToolTip(
                    captionBox,
                    isQr
                        ? "说明文本（可选），显示在二维码下方"
                        : "说明文本（可选），填写后替代条码下方内容");
            }

            RoundedButton lockButton = new RoundedButton();
            lockButton.Left = CardWidth - 50;
            lockButton.Top = (isQr || isBarcode) ? 83 : 48;
            lockButton.Width = 40;
            lockButton.Height = 24;
            lockButton.SurfaceColor = Theme.ListBg;
            lockButton.ShowBorder = false;
            lockButton.Radius = 6f;
            lockButton.Font = Theme.Ui8;
            lockButton.ShowFocusCue = false;
            lockButton.TabStop = false;
            StyleLockButton(lockButton, item);
            lockButton.Click += delegate
            {
                SetActiveIndex(index);
                if (item.SizeLocked)
                {
                    item.UnlockSize();
                }
                else
                {
                    item.LockSize();
                }
                StyleLockButton(lockButton, item);
                RefreshPreviewNow();
            };
            tips.SetToolTip(lockButton, item.SizeLocked ? "尺寸已锁定，点击恢复自动适配" : "尺寸由自动适配控制，点击锁定当前尺寸");
            card.Controls.Add(lockButton);
            binding.Lock = lockButton;

            if (isQr || isBarcode)
            {
                const int captionRowTop = 116;
                if (isBarcode)
                {
                    RoundedButton contentButton = new RoundedButton();
                    contentButton.Left = 12;
                    contentButton.Top = captionRowTop;
                    contentButton.Width = 78;
                    contentButton.Height = 24;
                    contentButton.SurfaceColor = Theme.ListBg;
                    contentButton.ShowBorder = false;
                    contentButton.Radius = 6f;
                    contentButton.Font = Theme.Ui8;
                    contentButton.ShowFocusCue = false;
                    contentButton.TabStop = false;
                    StyleBarcodeContentButton(contentButton, item);
                    contentButton.Click += delegate
                    {
                        if (syncing)
                        {
                            return;
                        }
                        SetActiveIndex(index);
                        item.ShowBarcodeContent = !item.ShowBarcodeContent;
                        StyleBarcodeContentButton(contentButton, item);
                        RefreshPreview();
                    };
                    tips.SetToolTip(contentButton, "是否在条码下方显示原始条码内容");
                    card.Controls.Add(contentButton);
                    binding.BarcodeContent = contentButton;
                }

                Stepper captionSize = MakeStepper(
                    card,
                    isBarcode ? 96 : 12,
                    captionRowTop,
                    108,
                    "说明",
                    "pt",
                    item.CaptionSize,
                    LabelRenderer.CaptionSizeMin,
                    LabelRenderer.CaptionSizeMax,
                    0.5,
                    1);
                captionSize.ValueChanged += delegate
                {
                    SetActiveIndex(index);
                    item.CaptionSize = (float)captionSize.Value;
                    item.LockSize();
                    RefreshPreview();
                };
                tips.SetToolTip(captionSize, "说明文本字号（5–24 pt），手动调整会锁定当前项尺寸");
                binding.CaptionSize = captionSize;

                RoundedButton captionBold = MakeMiniButton(card, "B", isBarcode ? 210 : 126);
                captionBold.Top = captionRowTop;
                captionBold.Font = Theme.Bold9;
                StyleBoldButton(captionBold, item.CaptionBold);
                captionBold.Click += delegate
                {
                    if (syncing)
                    {
                        return;
                    }
                    SetActiveIndex(index);
                    item.CaptionBold = !item.CaptionBold;
                    StyleBoldButton(captionBold, item.CaptionBold);
                    RefreshPreview();
                };
                tips.SetToolTip(captionBold, "说明文本加粗");
                binding.CaptionBold = captionBold;
            }

            input = textBox;
            bindings.Add(binding);

            // 点击卡片空白处也能直接编辑
            card.MouseDown += delegate { FocusBox(textBox, false); };
            badge.MouseDown += delegate { FocusBox(textBox, false); };
            card.Cursor = Cursors.IBeam;

            return card;
        }

        private Stepper MakeStepper(
            Control parent,
            int left,
            int top,
            int width,
            string label,
            string suffix,
            double value,
            double min,
            double max,
            double step,
            int decimals)
        {
            Stepper stepper = new Stepper();
            stepper.Left = left;
            stepper.Top = top;
            stepper.Width = width;
            stepper.Height = 24;
            stepper.SurfaceColor = Color.White;
            stepper.LabelText = label;
            stepper.Suffix = suffix;
            stepper.Minimum = min;
            stepper.Maximum = max;
            stepper.Step = step;
            stepper.Decimals = decimals;
            stepper.SetValueSilent(value);
            parent.Controls.Add(stepper);
            return stepper;
        }

        private SegmentControl MakeAlignControl(Control parent, int left, LabelAlign current)
        {
            SegmentControl align = new SegmentControl();
            align.Left = left;
            align.Top = 9;
            align.Width = 66;
            align.Height = 24;
            align.SurfaceColor = Color.White;
            align.Items = new string[] { "左", "中", "右" };
            align.SelectedIndex = (int)current;
            parent.Controls.Add(align);
            return align;
        }

        private static void StyleBoldButton(RoundedButton button, bool bold)
        {
            button.NormalBack = bold ? Theme.AccentSoft2 : Color.White;
            button.HoverBack = bold ? Theme.AccentSoft : Color.FromArgb(238, 244, 252);
            button.PressedBack = Theme.AccentSoft2;
            button.NormalFore = bold ? Theme.AccentDark : Theme.SubtleText;
            button.HoverFore = bold ? Theme.AccentDark : Theme.SubtleText;
            button.Invalidate();
        }

        private Panel BuildEmptyState()
        {
            Panel panel = new Panel();
            panel.BackColor = Theme.ListBg;

            Panel icon = new Panel();
            icon.BackColor = Theme.ListBg;
            icon.Width = 64;
            icon.Height = 64;
            icon.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.FillRound(g, new Rectangle(2, 2, 60, 60), 18f, Color.FromArgb(232, 240, 254));

                Rectangle paper = new Rectangle(16, 19, 32, 26);
                Theme.FillRound(g, paper, 4f, Color.White);
                Theme.DrawRound(g, paper, 4f, Color.FromArgb(191, 209, 247), 1f);

                using (SolidBrush brush = new SolidBrush(Color.FromArgb(96, 165, 250)))
                {
                    g.FillRectangle(brush, 21, 24, 12, 3);
                    g.FillRectangle(brush, 21, 30, 22, 2);
                    for (int i = 0; i < 8; i++)
                    {
                        g.FillRectangle(brush, 21 + i * 3, 35, (i % 2 == 0) ? 2 : 1, 7);
                    }
                }
            };
            panel.Controls.Add(icon);

            Label title = new Label();
            title.AutoSize = false;
            title.Height = 26;
            title.Text = "还没有内容";
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.Font = Theme.Bold115;
            title.ForeColor = Theme.Text;
            title.BackColor = Theme.ListBg;
            panel.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.AutoSize = false;
            subtitle.Height = 20;
            subtitle.Text = "添加文字、条码或二维码，左侧预览会立即更新";
            subtitle.TextAlign = ContentAlignment.MiddleCenter;
            subtitle.Font = Theme.Ui85;
            subtitle.ForeColor = Theme.LightMuted;
            subtitle.BackColor = Theme.ListBg;
            panel.Controls.Add(subtitle);

            RoundedButton addText = new RoundedButton();
            addText.Text = "+ 添加文字";
            addText.Width = 96;
            addText.Height = 36;
            addText.SurfaceColor = Theme.ListBg;
            addText.MakePrimary();
            addText.Font = Theme.Ui9;
            addText.Radius = 8f;
            addText.Click += delegate { AddTextItem(); };
            panel.Controls.Add(addText);

            RoundedButton addBarcode = new RoundedButton();
            addBarcode.Text = "+ 添加条码";
            addBarcode.Width = 96;
            addBarcode.Height = 36;
            addBarcode.SurfaceColor = Theme.ListBg;
            addBarcode.NormalBack = Color.White;
            addBarcode.HoverBack = Theme.AccentSoft;
            addBarcode.PressedBack = Theme.AccentSoft2;
            addBarcode.NormalFore = Theme.Accent;
            addBarcode.HoverFore = Theme.AccentDark;
            addBarcode.BorderColor = Color.FromArgb(216, 226, 240);
            addBarcode.Font = Theme.Ui9;
            addBarcode.Radius = 8f;
            addBarcode.Click += delegate { AddBarcodeItem(); };
            panel.Controls.Add(addBarcode);

            RoundedButton addQr = new RoundedButton();
            addQr.Text = "+ 添加二维码";
            addQr.Width = 96;
            addQr.Height = 36;
            addQr.SurfaceColor = Theme.ListBg;
            addQr.NormalBack = Color.White;
            addQr.HoverBack = Theme.AccentSoft;
            addQr.PressedBack = Theme.AccentSoft2;
            addQr.NormalFore = Theme.Accent;
            addQr.HoverFore = Theme.AccentDark;
            addQr.BorderColor = Color.FromArgb(216, 226, 240);
            addQr.Font = Theme.Ui9;
            addQr.Radius = 8f;
            addQr.Click += delegate { AddQrItem(); };
            panel.Controls.Add(addQr);

            emptyIcon = icon;
            emptyTitle = title;
            emptySubtitle = subtitle;
            emptyAddText = addText;
            emptyAddBarcode = addBarcode;
            emptyAddQr = addQr;
            return panel;
        }

        private void LayoutEmptyState()
        {
            if (emptyState == null || emptyIcon == null)
            {
                return;
            }

            int width = emptyState.ClientSize.Width;
            int height = emptyState.ClientSize.Height;
            if (width <= 0)
            {
                width = RightPanelWidth;
            }
            if (height <= 0)
            {
                height = 540;
            }


            const int iconSize = 64;
            const int titleHeight = 26;
            const int subtitleHeight = 20;
            const int buttonWidth = 96;
            const int buttonHeight = 36;
            const int iconGap = 12;
            const int subtitleGap = 6;
            const int buttonGap = 20;

            int total = iconSize + iconGap + titleHeight + subtitleGap + subtitleHeight + buttonGap + buttonHeight;
            int top = (height - total) / 2;
            if (top < 12)
            {
                top = 12;
            }

            emptyIcon.Left = (width - iconSize) / 2;
            emptyIcon.Top = top;

            emptyTitle.Left = 0;
            emptyTitle.Top = top + iconSize + iconGap;
            emptyTitle.Width = width;

            emptySubtitle.Left = 0;
            emptySubtitle.Top = emptyTitle.Top + titleHeight + subtitleGap;
            emptySubtitle.Width = width;

            int buttonsWidth = buttonWidth * 3 + 16;
            int buttonsLeft = (width - buttonsWidth) / 2;
            emptyAddText.Left = buttonsLeft;
            emptyAddText.Top = emptySubtitle.Top + subtitleHeight + buttonGap;
            emptyAddBarcode.Left = buttonsLeft + buttonWidth + 8;
            emptyAddBarcode.Top = emptyAddText.Top;
            emptyAddQr.Left = buttonsLeft + (buttonWidth + 8) * 2;
            emptyAddQr.Top = emptyAddText.Top;
        }

        private TextBox AddInput(Control parent, int x, int y, int width, int height)
        {
            Panel box = new Panel();
            box.Left = x;
            box.Top = y;
            box.Width = width;
            box.Height = height;
            box.BackColor = Color.White;

            TextBox textBox = new TextBox();
            textBox.BorderStyle = BorderStyle.None;
            textBox.Font = Theme.Input105;
            textBox.Left = 9;
            textBox.Width = width - 18;
            textBox.BackColor = Color.White;
            box.Controls.Add(textBox);
            CenterSingleLine(textBox);

            box.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, box.Width, box.Height);
                Color color = textBox.Focused ? Theme.Accent : Theme.InputBorder;
                Theme.DrawRound(g, new RectangleF(rect.X, rect.Y, rect.Width - 1f, rect.Height - 1f), 6f, color, 1f);
            };
            textBox.GotFocus += delegate { box.Invalidate(); };
            textBox.LostFocus += delegate { box.Invalidate(); };

            parent.Controls.Add(box);
            return textBox;
        }

        private void SetActiveIndex(int index)
        {
            activeIndex = index;
            if (preview != null)
            {
                preview.ActiveIndex = index;
                preview.Invalidate();
            }
            for (int i = 0; i < cards.Count; i++)
            {
                bool on = i == index;
                if (cards[i].Active != on)
                {
                    cards[i].Active = on;
                    cards[i].Invalidate();
                }
            }
        }

        private void ScrollCardIntoView(int index)
        {
            if (index < 0 || index >= cards.Count)
            {
                return;
            }
            itemList.ScrollControlIntoView(cards[index]);
        }

        private void FocusInput(int index)
        {
            if (index < 0 || index >= inputs.Count)
            {
                return;
            }
            FocusBox(inputs[index], true);
        }

        private static void CenterSingleLine(TextBox box)
        {
            Control parent = box.Parent;
            if (parent == null)
            {
                return;
            }
            int top = (parent.Height - box.PreferredHeight) / 2;
            if (top < 2)
            {
                top = 2;
            }
            box.Top = top;
        }

        private static void FocusBox(TextBox box, bool selectAll)
        {
            if (box == null || box.IsDisposed)
            {
                return;
            }
            box.Focus();
            if (selectAll)
            {
                box.SelectAll();
            }
            else
            {
                box.SelectionStart = box.TextLength;
            }
        }

        #endregion

        #region 操作

        private int InsertIndex(LabelItemKind kind)
        {
            if (activeIndex >= 0 && activeIndex < items.Count)
            {
                return activeIndex + 1;
            }
            if (kind != LabelItemKind.Text)
            {
                return items.Count;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != LabelItemKind.Text)
                {
                    return i;
                }
            }
            return items.Count;
        }

        private void AddTextItem()
        {
            int index = InsertIndex(LabelItemKind.Text);
            LabelItem item = new LabelItem(LabelItemKind.Text, "");
            LabelItem source = FindPreviousSameKind(index, LabelItemKind.Text);
            if (source != null)
            {
                item.Bold = source.Bold;
            }
            items.Insert(index, item);
            if (manualLayout)
            {
                PlaceNewItem(item);
            }
            BuildRows(index);
            RefreshPreview();
        }

        private void AddBarcodeItem()
        {
            int index = InsertIndex(LabelItemKind.Barcode);
            LabelItem item = new LabelItem(LabelItemKind.Barcode, "");
            items.Insert(index, item);
            if (manualLayout)
            {
                PlaceNewItem(item);
            }
            BuildRows(index);
            RefreshPreview();
        }

        private void AddQrItem()
        {
            int index = InsertIndex(LabelItemKind.Qr);
            LabelItem item = new LabelItem(LabelItemKind.Qr, "");
            items.Insert(index, item);
            if (manualLayout)
            {
                PlaceNewItem(item);
            }
            BuildRows(index);
            RefreshPreview();
        }

        /// <summary>自由排版模式下把新项放到现有内容下方，不移动其他项。</summary>
        private void PlaceNewItem(LabelItem item)
        {
            Rectangle bounds = LabelRenderer.GetItemBounds(item);
            int bottom = LabelRenderer.TopY;
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem other = items[i];
                if (other == null || other == item || string.IsNullOrEmpty((other.Text ?? "").Trim()))
                {
                    continue;
                }
                Rectangle r = LabelRenderer.GetItemBounds(other);
                if (r.Bottom > bottom)
                {
                    bottom = r.Bottom;
                }
            }

            int y = bottom + 8;
            int maxY = LabelRenderer.HeightDots - LabelRenderer.TopY - bounds.Height;
            if (maxY < LabelRenderer.TopY)
            {
                maxY = LabelRenderer.TopY;
            }
            if (y > maxY)
            {
                y = maxY;
            }
            if (y < LabelRenderer.TopY)
            {
                y = LabelRenderer.TopY;
            }
            item.Y = y;

            if (item.Kind == LabelItemKind.Qr)
            {
                item.X = LabelRenderer.MarginX + Math.Max(0, (LabelRenderer.ContentWidth - item.QrSize) / 2);
            }
            else if (item.Kind == LabelItemKind.Barcode)
            {
                item.X = LabelRenderer.MarginX;
                item.BarcodeWidth = 0;
            }
            else
            {
                item.X = LabelRenderer.MarginX;
                item.TextWidth = LabelRenderer.ContentWidth;
            }
        }

        /// <summary>优先取插入点上方最近一个同类型项；没有则取下方最近一个。</summary>
        private LabelItem FindPreviousSameKind(int insertIndex, LabelItemKind kind)
        {
            for (int i = Math.Min(insertIndex - 1, items.Count - 1); i >= 0; i--)
            {
                if (items[i] != null && items[i].Kind == kind)
                {
                    return items[i];
                }
            }
            for (int i = Math.Max(0, insertIndex); i < items.Count; i++)
            {
                if (items[i] != null && items[i].Kind == kind)
                {
                    return items[i];
                }
            }
            return null;
        }

        private void MoveItem(int index, int delta)
        {
            int target = index + delta;
            if (target < 0 || target >= items.Count)
            {
                return;
            }
            LabelItem temp = items[index];
            items[index] = items[target];
            items[target] = temp;
            BuildRows(target);
            RefreshPreview();
        }

        private void DeleteItem(int index)
        {
            if (index < 0 || index >= items.Count)
            {
                return;
            }
            items.RemoveAt(index);
            int next = index < items.Count ? index : items.Count - 1;
            BuildRows(next);
            RefreshPreview();
        }

        private bool HasContent()
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (!string.IsNullOrEmpty((items[i].Text ?? "").Trim()))
                {
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region 预览与打印

        private void RefreshPreview()
        {
            previewTimer.Stop();
            previewTimer.Start();
        }

        private void RefreshPreviewNow()
        {
            previewTimer.Stop();

            bool overflow = false;
            bool autoScaled = false;
            if (!manualLayout)
            {
                overflow = LabelRenderer.Arrange(items, autoFit, autoTextMax);
                SyncAllBindings();
                autoScaled = autoFit && HasAutoScaled();
            }

            LabelResult result;
            try
            {
                LabelContent content = new LabelContent();
                content.Items = items;
                result = LabelRenderer.Render(content);
            }
            catch (Exception ex)
            {
                SetStatus("预览生成失败：" + ex.Message, Theme.Error);
                printButton.Enabled = false;
                return;
            }

            current = result;
            bool hasContent = HasContent();
            preview.SetLabel(result.Preview, result.Error, hasContent);

            bool hasError = !string.IsNullOrEmpty(result.Error);
            printButton.Enabled = !busy && !hasError && hasContent;

            if (busy)
            {
                return;
            }

            if (hasError)
            {
                SetStatus(result.Error, Theme.Error);
                return;
            }

            if (!hasContent)
            {
                SetStatus("添加内容后即可打印", Theme.LightMuted);
                return;
            }

            StringBuilder text = new StringBuilder();
            text.Append("就绪 · ").Append(items.Count).Append(" 项");
            if (result.BarcodeCount > 0)
            {
                text.Append(" · ").Append(result.BarcodeCount).Append(" 个条码");
            }
            if (result.QrCount > 0)
            {
                text.Append(" · ").Append(result.QrCount).Append(" 个二维码");
            }

            Color color = Theme.Muted;
            if (autoScaled && !overflow)
            {
                text.Append(" · 已自动调整大小适应标签");
                color = Theme.Accent;
            }
            if (overflow)
            {
                text.Append(" · 内容超出标签");
                color = Theme.Warn;
            }
            if (result.BarcodeModule > 0 && result.BarcodeModule < 2)
            {
                text.Append(" · 条码偏窄");
                color = Theme.Warn;
            }
            SetStatus(text.ToString(), color);
        }

        private void SetStatus(string text, Color color)
        {
            statusView.Text = text;
            statusView.ForeColor = color;
            statusView.DotColor = color;
            statusView.Invalidate();
        }

        private void PrintLabel()
        {
            RefreshPreviewNow();
            if (busy || current == null || !string.IsNullOrEmpty(current.Error) || !HasContent())
            {
                return;
            }

            string host = PrinterHost;
            int port = PrinterPort;
            string zpl = LabelRenderer.BuildZpl(current, PrintCopies);
            int bytes = Encoding.ASCII.GetByteCount(zpl);

            busy = true;
            printButton.Enabled = false;
            printButton.Text = "正在发送…";
            SetStatus("正在发送 " + bytes.ToString("N0") + " 字节到 " + host + ":" + port + " …", Theme.Accent);

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                string message;
                try
                {
                    SendTcp(host, port, Encoding.ASCII.GetBytes(zpl));
                    ok = true;
                    message = "已发送 " + bytes.ToString("N0") + " 字节到 " + host + ":" + port;
                }
                catch (Exception ex)
                {
                    message = "打印失败：" + ex.Message;
                }
                DelayedUi(delegate { FinishJob(ok, message); });
            });
        }

        private static void SendTcp(string host, int port, byte[] data)
        {
            using (TcpClient client = new TcpClient())
            {
                client.NoDelay = true;
                client.SendTimeout = 8000;
                client.ReceiveTimeout = 8000;
                IAsyncResult connect = client.BeginConnect(host, port, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(5000, false))
                {
                    client.Close();
                    throw new TimeoutException("连接超时（5 秒）");
                }
                client.EndConnect(connect);

                if (data != null)
                {
                    using (NetworkStream stream = client.GetStream())
                    {
                        stream.Write(data, 0, data.Length);
                        stream.Flush();
                        try
                        {
                            client.Client.Shutdown(SocketShutdown.Send);
                        }
                        catch
                        {
                            // 部分打印机立即关闭连接，忽略
                        }
                    }
                }
            }
        }

        private void FinishJob(bool ok, string message)
        {
            if (IsDisposed)
            {
                return;
            }
            busy = false;
            printButton.Text = "打印标签";
            printButton.Enabled = current != null && string.IsNullOrEmpty(current.Error) && HasContent();
            SetStatus(message, ok ? Theme.Success : Theme.Error);
        }

        private void DelayedUi(Action action)
        {
            try
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(action);
                }
            }
            catch
            {
                // 窗口已关闭，忽略
            }
        }

        #endregion

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (previewTimer != null)
            {
                previewTimer.Stop();
            }
            base.OnFormClosing(e);
        }

        private LabelItem ActiveItem
        {
            get
            {
                return activeIndex >= 0 && activeIndex < items.Count ? items[activeIndex] : null;
            }
        }

        private CardBinding ActiveBinding
        {
            get
            {
                return activeIndex >= 0 && activeIndex < bindings.Count ? bindings[activeIndex] : null;
            }
        }

        private void SyncBinding(LabelItem item, CardBinding binding)
        {
            if (item == null || binding == null)
            {
                return;
            }
            if (binding.Size != null)
            {
                binding.Size.SetValueSilent(item.FontSize);
            }
            if (binding.BarHeight != null)
            {
                binding.BarHeight.SetValueSilent(item.BarcodeHeight);
            }
            if (binding.Hrt != null)
            {
                binding.Hrt.SetValueSilent(item.BarcodeTextSize);
            }
            if (binding.QrSize != null)
            {
                binding.QrSize.SetValueSilent(item.QrSize);
            }
            if (binding.Align != null)
            {
                binding.Align.SelectedIndex = (int)item.Align;
            }
            if (binding.Bold != null)
            {
                StyleBoldButton(binding.Bold, item.Bold);
            }
            if (binding.Lock != null)
            {
                StyleLockButton(binding.Lock, item);
            }
            if (binding.CaptionSize != null)
            {
                binding.CaptionSize.SetValueSilent(item.CaptionSize);
            }
            if (binding.CaptionBold != null)
            {
                StyleBoldButton(binding.CaptionBold, item.CaptionBold);
            }
            if (binding.BarcodeContent != null)
            {
                StyleBarcodeContentButton(binding.BarcodeContent, item);
            }
        }

        private void SyncActive()
        {
            LabelItem item = ActiveItem;
            CardBinding binding = ActiveBinding;
            if (item == null || binding == null)
            {
                return;
            }
            syncing = true;
            try
            {
                SyncBinding(item, binding);
            }
            finally
            {
                syncing = false;
            }
            preview.Invalidate();
        }

        private void SyncAllBindings()
        {
            if (bindings.Count == 0)
            {
                return;
            }
            syncing = true;
            try
            {
                int count = Math.Min(bindings.Count, items.Count);
                for (int i = 0; i < count; i++)
                {
                    SyncBinding(items[i], bindings[i]);
                }
            }
            finally
            {
                syncing = false;
            }
        }

        private bool HasAutoScaled()
        {
            for (int i = 0; i < items.Count; i++)
            {
                LabelItem item = items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()) || item.SizeLocked)
                {
                    continue;
                }
                bool hasCaption = !string.IsNullOrEmpty((item.Caption ?? "").Trim());
                if (item.Kind == LabelItemKind.Text)
                {
                    if (Math.Abs(item.FontSize - item.PreferredFontSize) > 0.01f)
                    {
                        return true;
                    }
                }
                else if (item.Kind == LabelItemKind.Barcode)
                {
                    if (item.BarcodeHeight != item.PreferredBarcodeHeight ||
                        Math.Abs(item.BarcodeTextSize - item.PreferredBarcodeTextSize) > 0.01f ||
                        (hasCaption && Math.Abs(item.CaptionSize - item.PreferredCaptionSize) > 0.01f))
                    {
                        return true;
                    }
                }
                else if (item.QrSize != item.PreferredQrSize ||
                         (hasCaption && Math.Abs(item.CaptionSize - item.PreferredCaptionSize) > 0.01f))
                {
                    return true;
                }
            }
            return false;
        }

        private void ApplyTextAlignment(LabelItem item, LabelAlign align)
        {
            item.Align = align;
            if (item.Kind != LabelItemKind.Text || !item.AutoWidth)
            {
                return;
            }
            int width = LabelRenderer.ClampTextWidth(item);
            if (align == LabelAlign.Center)
            {
                item.X = LabelRenderer.MarginX + Math.Max(0, (LabelRenderer.ContentWidth - width) / 2);
            }
            else if (align == LabelAlign.Right)
            {
                item.X = LabelRenderer.MarginX + Math.Max(0, LabelRenderer.ContentWidth - width);
            }
            else
            {
                item.X = LabelRenderer.MarginX;
            }
        }

        private void SetActiveAlignment(LabelAlign align)
        {
            LabelItem item = ActiveItem;
            if (item == null)
            {
                return;
            }
            ApplyTextAlignment(item, align);
            CardBinding binding = ActiveBinding;
            if (binding != null && binding.Align != null)
            {
                syncing = true;
                try
                {
                    binding.Align.SelectedIndex = (int)align;
                }
                finally
                {
                    syncing = false;
                }
            }
            RefreshPreview();
        }

        private void ToggleActiveBold()
        {
            LabelItem item = ActiveItem;
            if (item == null || item.Kind != LabelItemKind.Text)
            {
                return;
            }
            item.Bold = !item.Bold;
            LabelRenderer.FitTextWidth(item);
            CardBinding binding = ActiveBinding;
            if (binding != null && binding.Bold != null)
            {
                StyleBoldButton(binding.Bold, item.Bold);
            }
            RefreshPreview();
        }

        private void AdjustActivePrimary(int direction)
        {
            LabelItem item = ActiveItem;
            if (item == null || item.Kind != LabelItemKind.Text)
            {
                return;
            }
            CardBinding binding = ActiveBinding;

            item.FontSize = ClampFloat(
                item.FontSize + 0.5f * direction,
                LabelRenderer.TextSizeMin,
                LabelRenderer.TextSizeMax);
            LabelRenderer.FitTextWidth(item);
            item.LockSize();
            if (binding != null && binding.Size != null)
            {
                binding.Size.SetValueSilent(item.FontSize);
            }
            RefreshPreview();
        }

        private void AdjustActiveBarcodeHeight(int direction)
        {
            LabelItem item = ActiveItem;
            if (item == null || item.Kind != LabelItemKind.Barcode)
            {
                return;
            }
            item.BarcodeHeight = ClampInt(
                item.BarcodeHeight + 4 * direction,
                LabelRenderer.BarcodeHeightMin,
                LabelRenderer.BarcodeHeightMax);
            item.LockSize();
            CardBinding binding = ActiveBinding;
            if (binding != null && binding.BarHeight != null)
            {
                binding.BarHeight.SetValueSilent(item.BarcodeHeight);
            }
            RefreshPreview();
        }

        private void AdjustActiveBarcodeText(int direction)
        {
            LabelItem item = ActiveItem;
            if (item == null || item.Kind != LabelItemKind.Barcode)
            {
                return;
            }
            item.BarcodeTextSize = ClampFloat(
                item.BarcodeTextSize + 0.5f * direction,
                LabelRenderer.BarcodeTextMin,
                LabelRenderer.BarcodeTextMax);
            item.LockSize();
            CardBinding binding = ActiveBinding;
            if (binding != null && binding.Hrt != null)
            {
                binding.Hrt.SetValueSilent(item.BarcodeTextSize);
            }
            RefreshPreview();
        }

        private void AdjustActiveQrSize(int direction)
        {
            LabelItem item = ActiveItem;
            if (item == null || item.Kind != LabelItemKind.Qr)
            {
                return;
            }
            item.QrSize = ClampInt(
                item.QrSize + 10 * direction,
                LabelRenderer.QrSizeMin,
                LabelRenderer.QrSizeMax);
            item.LockSize();
            CardBinding binding = ActiveBinding;
            if (binding != null && binding.QrSize != null)
            {
                binding.QrSize.SetValueSilent(item.QrSize);
            }
            RefreshPreview();
        }

        private static float ClampFloat(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.P))
            {
                PrintLabel();
                return true;
            }
            if (keyData == (Keys.Control | Keys.D0) || keyData == (Keys.Control | Keys.NumPad0))
            {
                preview.ResetZoom();
                return true;
            }
            if (keyData == (Keys.Control | Keys.T))
            {
                AddTextItem();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.B))
            {
                AddBarcodeItem();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.Q))
            {
                AddQrItem();
                return true;
            }

            LabelItem item = ActiveItem;
            if (item != null)
            {
                if (keyData == (Keys.Control | Keys.B) && item.Kind == LabelItemKind.Text)
                {
                    ToggleActiveBold();
                    return true;
                }
                if (item.Kind == LabelItemKind.Text && keyData == (Keys.Control | Keys.L))
                {
                    SetActiveAlignment(LabelAlign.Left);
                    return true;
                }
                if (item.Kind == LabelItemKind.Text && keyData == (Keys.Control | Keys.E))
                {
                    SetActiveAlignment(LabelAlign.Center);
                    return true;
                }
                if (item.Kind == LabelItemKind.Text && keyData == (Keys.Control | Keys.R))
                {
                    SetActiveAlignment(LabelAlign.Right);
                    return true;
                }
                if (item.Kind == LabelItemKind.Text &&
                    (keyData == (Keys.Control | Keys.Oemplus) ||
                     keyData == (Keys.Control | Keys.Add) ||
                     keyData == (Keys.Control | Keys.Shift | Keys.Oemplus) ||
                     keyData == (Keys.Control | Keys.Shift | Keys.Add)))
                {
                    AdjustActivePrimary(1);
                    return true;
                }
                if (item.Kind == LabelItemKind.Text &&
                    (keyData == (Keys.Control | Keys.OemMinus) ||
                     keyData == (Keys.Control | Keys.Subtract) ||
                     keyData == (Keys.Control | Keys.Shift | Keys.OemMinus)))
                {
                    AdjustActivePrimary(-1);
                    return true;
                }

                if (item.Kind == LabelItemKind.Barcode)
                {
                    if (keyData == (Keys.Control | Keys.Up))
                    {
                        AdjustActiveBarcodeHeight(1);
                        return true;
                    }
                    if (keyData == (Keys.Control | Keys.Down))
                    {
                        AdjustActiveBarcodeHeight(-1);
                        return true;
                    }
                    if (keyData == (Keys.Control | Keys.Shift | Keys.Up))
                    {
                        AdjustActiveBarcodeText(1);
                        return true;
                    }
                    if (keyData == (Keys.Control | Keys.Shift | Keys.Down))
                    {
                        AdjustActiveBarcodeText(-1);
                        return true;
                    }
                }

                if (item.Kind == LabelItemKind.Qr)
                {
                    if (keyData == (Keys.Control | Keys.Shift | Keys.Up))
                    {
                        AdjustActiveQrSize(1);
                        return true;
                    }
                    if (keyData == (Keys.Control | Keys.Shift | Keys.Down))
                    {
                        AdjustActiveQrSize(-1);
                        return true;
                    }
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>标签预览，同时支持选中、拖动和缩放元素。</summary>
    internal sealed class PreviewControl : Control
    {
        private const int HandleSize = 9;

        private Bitmap label;
        private string error;
        private bool hasContent;
        private float paperX = -1f;
        private float paperY = -1f;
        private float paperScale;
        private float zoom = 1f;
        private static readonly float[] TextPresetMax = new float[] { 16f, 24f, 36f };
        private bool autoFitEnabled = true;
        private int textPreset = 1;
        private RoundedButton autoFitButton;
        private RoundedButton textSizeButton;

        private int activeIndex = -1;
        private int dragIndex = -1;
        private bool dragging;
        private bool resizing;
        private bool fitTextOnDrag;
        private Point dragStart;
        private int startX;
        private int startY;
        private int startWidth;
        private int startHeight;
        private float startFontSize;
        private int startBarcodeHeight;
        private int startQrSize;

        public List<LabelItem> Items;
        public Action<int> SelectionChanged;
        public Action ItemChanged;
        public Action<int> ItemActivated;
        public Action ArrangeRequested;
        public Action<int> DeleteRequested;
        public Action LayoutOptionsChanged;

        public PreviewControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Theme.ListBg;
            Font = Theme.Ui9;
            ContextMenuStrip = BuildMenu();

            RoundedButton arrangeButton = new RoundedButton();
            arrangeButton.Text = "自动排列";
            arrangeButton.Left = 104;
            arrangeButton.Top = 17;
            arrangeButton.Width = 84;
            arrangeButton.Height = 26;
            arrangeButton.SurfaceColor = Color.FromArgb(248, 250, 253);
            arrangeButton.NormalBack = Color.White;
            arrangeButton.HoverBack = Theme.AccentSoft;
            arrangeButton.PressedBack = Theme.AccentSoft2;
            arrangeButton.NormalFore = Theme.Accent;
            arrangeButton.HoverFore = Theme.AccentDark;
            arrangeButton.BorderColor = Theme.SoftBorder;
            arrangeButton.Font = Theme.Ui85;
            arrangeButton.Radius = 8f;
            arrangeButton.ShowFocusCue = false;
            arrangeButton.Click += delegate
            {
                if (ArrangeRequested != null)
                {
                    ArrangeRequested();
                }
            };
            Controls.Add(arrangeButton);

            RoundedButton zoomOut = MakeZoomButton("−", 196);
            zoomOut.Click += delegate { ChangeZoom(1f / 1.25f); };
            Controls.Add(zoomOut);

            RoundedButton zoomIn = MakeZoomButton("+", 226);
            zoomIn.Click += delegate { ChangeZoom(1.25f); };
            Controls.Add(zoomIn);

            autoFitButton = MakeLayoutButton("自动适配", 260, 72);
            autoFitButton.Click += delegate
            {
                autoFitEnabled = !autoFitEnabled;
                StyleLayoutButtons();
                if (LayoutOptionsChanged != null)
                {
                    LayoutOptionsChanged();
                }
            };
            Controls.Add(autoFitButton);

            textSizeButton = MakeLayoutButton("字号 标准", 338, 76);
            textSizeButton.Click += delegate
            {
                textPreset = (textPreset + 1) % TextPresetMax.Length;
                StyleLayoutButtons();
                if (LayoutOptionsChanged != null)
                {
                    LayoutOptionsChanged();
                }
            };
            Controls.Add(textSizeButton);
            StyleLayoutButtons();
        }

        public bool AutoFitEnabled
        {
            get { return autoFitEnabled; }
        }

        public float AutoTextMax
        {
            get { return TextPresetMax[textPreset]; }
        }

        private static RoundedButton MakeLayoutButton(string text, int left, int width)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Left = left;
            button.Top = 17;
            button.Width = width;
            button.Height = 26;
            button.SurfaceColor = Color.FromArgb(248, 250, 253);
            button.NormalBack = Color.White;
            button.HoverBack = Theme.AccentSoft;
            button.PressedBack = Theme.AccentSoft2;
            button.NormalFore = Theme.Muted;
            button.HoverFore = Theme.Accent;
            button.BorderColor = Theme.SoftBorder;
            button.Font = Theme.Ui85;
            button.Radius = 8f;
            button.ShowFocusCue = false;
            return button;
        }

        public void SetLayoutOptions(bool enabled, float textMax)
        {
            autoFitEnabled = enabled;
            int best = 1;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < TextPresetMax.Length; i++)
            {
                float diff = Math.Abs(TextPresetMax[i] - textMax);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }
            textPreset = best;
            StyleLayoutButtons();
        }

        private void StyleLayoutButtons()
        {
            if (autoFitButton != null)
            {
                autoFitButton.Text = autoFitEnabled ? "自动适配" : "手动尺寸";
                autoFitButton.NormalBack = autoFitEnabled ? Theme.AccentSoft : Color.White;
                autoFitButton.HoverBack = autoFitEnabled ? Theme.AccentSoft2 : Theme.AccentSoft;
                autoFitButton.PressedBack = Theme.AccentSoft2;
                autoFitButton.NormalFore = autoFitEnabled ? Theme.Accent : Theme.Muted;
                autoFitButton.HoverFore = Theme.Accent;
                autoFitButton.BorderColor = autoFitEnabled ? Theme.Accent : Theme.SoftBorder;
                autoFitButton.Invalidate();
            }
            if (textSizeButton != null)
            {
                string[] names = new string[] { "小", "标准", "大" };
                textSizeButton.Text = "字号 " + names[textPreset];
                textSizeButton.Invalidate();
            }
        }

        private static RoundedButton MakeZoomButton(string text, int left)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Left = left;
            button.Top = 17;
            button.Width = 26;
            button.Height = 26;
            button.SurfaceColor = Color.FromArgb(248, 250, 253);
            button.NormalBack = Color.White;
            button.HoverBack = Theme.AccentSoft;
            button.PressedBack = Theme.AccentSoft2;
            button.NormalFore = Theme.Muted;
            button.HoverFore = Theme.Accent;
            button.BorderColor = Theme.SoftBorder;
            button.Font = Theme.Bold10;
            button.Radius = 8f;
            button.ShowFocusCue = false;
            return button;
        }

        private void ChangeZoom(float factor)
        {
            zoom *= factor;
            if (zoom < 0.25f)
            {
                zoom = 0.25f;
            }
            if (zoom > 4f)
            {
                zoom = 4f;
            }
            if (Math.Abs(zoom - 1f) < 0.03f)
            {
                zoom = 1f;
            }
            Invalidate();
        }

        public void ResetZoom()
        {
            zoom = 1f;
            Invalidate();
        }

        public int ActiveIndex
        {
            get { return activeIndex; }
            set
            {
                if (activeIndex != value)
                {
                    activeIndex = value;
                    Invalidate();
                }
            }
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("自动排列并居中", null, delegate
            {
                if (ArrangeRequested != null)
                {
                    ArrangeRequested();
                }
            });
            menu.Items.Add("删除选中项", null, delegate
            {
                if (DeleteRequested != null && activeIndex >= 0)
                {
                    DeleteRequested(activeIndex);
                }
            });
            menu.Items.Add("重置预览缩放", null, delegate { ResetZoom(); });
            return menu;
        }

        public void SetLabel(Bitmap bitmap, string errorMessage, bool contentPresent)
        {
            Bitmap old = label;
            label = bitmap;
            if (old != null)
            {
                old.Dispose();
            }
            error = errorMessage;
            hasContent = contentPresent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (LinearGradientBrush background = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(248, 250, 253),
                Color.FromArgb(233, 238, 246),
                90f))
            {
                g.FillRectangle(background, ClientRectangle);
            }

            TextRenderer.DrawText(
                g,
                "实时预览",
                Theme.Bold115,
                new Point(28, 20),
                Theme.Text,
                TextFormatFlags.NoPrefix);

            string dimensions = "45 × 30 mm · 300 dpi";
            Size dimensionsSize = TextRenderer.MeasureText(dimensions, Theme.Ui8);
            Rectangle pill = new Rectangle(
                Width - 28 - dimensionsSize.Width - 22,
                17,
                dimensionsSize.Width + 22,
                26);
            Theme.FillRound(g, pill, 13f, Color.FromArgb(235, 255, 255, 255));
            Theme.DrawRound(g, pill, 13f, Theme.SoftBorder, 1f);
            TextRenderer.DrawText(
                g,
                dimensions,
                Theme.Ui8,
                pill,
                Theme.Muted,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix);

            if (error != null)
            {
                string message = "内容超出，无法打印";
                Size messageSize = TextRenderer.MeasureText(message, Theme.Ui8);
                Rectangle warn = new Rectangle(
                    pill.Left - messageSize.Width - 34,
                    17,
                    messageSize.Width + 22,
                    26);
                Theme.FillRound(g, warn, 13f, Theme.ErrorSoft);
                Theme.DrawRound(g, warn, 13f, Theme.ErrorBorder, 1f);
                TextRenderer.DrawText(
                    g,
                    message,
                    Theme.Ui8,
                    warn,
                    Theme.Error,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding |
                    TextFormatFlags.NoPrefix);
            }

            paperScale = 0f;
            paperX = -1f;
            paperY = -1f;

            float availableWidth = Width - 88f;
            float availableHeight = Height - 130f;

            if (label == null || availableWidth < 100f || availableHeight < 80f)
            {
                TextRenderer.DrawText(
                    g,
                    "正在生成预览…",
                    Theme.Ui85,
                    new Point(30, 74),
                    Theme.LightMuted,
                    TextFormatFlags.NoPrefix);
                return;
            }

            float scale = Math.Min(availableWidth / label.Width, availableHeight / label.Height) * zoom;
            if (scale > 8f)
            {
                scale = 8f;
            }

            int width = (int)Math.Round(label.Width * scale);
            int height = (int)Math.Round(label.Height * scale);
            int x = (Width - width) / 2;
            int y = 66 + (int)Math.Round((availableHeight - height) / 2f);

            paperX = x;
            paperY = y;
            paperScale = scale;

            GraphicsState clipState = g.Save();
            g.SetClip(new Rectangle(0, 66, Width, Math.Max(0, Height - 130)));

            using (SolidBrush shadowOuter = new SolidBrush(Color.FromArgb(12, 15, 23, 42)))
            using (SolidBrush shadowInner = new SolidBrush(Color.FromArgb(10, 15, 23, 42)))
            {
                g.FillRectangle(shadowOuter, x + 2, y + 10, width, height);
                g.FillRectangle(shadowInner, x + 1, y + 4, width, height);
            }

            g.FillRectangle(Brushes.White, x, y, width, height);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(label, new Rectangle(x, y, width, height));

            if (!hasContent)
            {
                string hint1 = "在右侧添加文字、条码或二维码";
                string hint2 = "预览会实时更新";
                Size size1 = TextRenderer.MeasureText(hint1, Theme.Ui10);
                Size size2 = TextRenderer.MeasureText(hint2, Theme.Ui8);
                const int hintGap = 8;
                int hintBlock = size1.Height + hintGap + size2.Height;
                int hintTop = y + (height - hintBlock) / 2;

                TextRenderer.DrawText(
                    g,
                    hint1,
                    Theme.Ui10,
                    new Rectangle(x, hintTop, width, size1.Height),
                    Color.FromArgb(185, 196, 212),
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.Top |
                    TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(
                    g,
                    hint2,
                    Theme.Ui8,
                    new Rectangle(x, hintTop + size1.Height + hintGap, width, size2.Height),
                    Color.FromArgb(203, 211, 223),
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.Top |
                    TextFormatFlags.NoPrefix);
            }

            using (Pen border = new Pen(error != null ? Color.FromArgb(248, 180, 180) : Color.FromArgb(214, 222, 234)))
            {
                g.DrawRectangle(border, x - 1, y - 1, width + 1, height + 1);
            }

            DrawSelection(g);
            g.Restore(clipState);

            int dotY = Height - 33;
            using (SolidBrush dot = new SolidBrush(Theme.Success))
            {
                g.FillEllipse(dot, 28, dotY + 5, 6, 6);
            }
            TextRenderer.DrawText(
                g,
                MainForm.PrinterHost + ":" + MainForm.PrinterPort,
                Theme.Ui8,
                new Point(40, dotY - 1),
                Theme.Muted,
                TextFormatFlags.NoPrefix);

            string info = "531 × 354 点 · " + Math.Round(scale * 100f) + "%";
            Size infoSize = TextRenderer.MeasureText(info, Theme.Ui8);
            TextRenderer.DrawText(
                g,
                info,
                Theme.Ui8,
                new Point(Width - 28 - infoSize.Width, dotY - 1),
                Theme.LightMuted,
                TextFormatFlags.NoPrefix);
        }

        private void DrawSelection(Graphics g)
        {
            if (Items == null || activeIndex < 0 || activeIndex >= Items.Count || paperScale <= 0f)
            {
                return;
            }

            LabelItem item = Items[activeIndex];
            if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
            {
                return;
            }
            Rectangle dots = LabelRenderer.GetItemBounds(item);
            if (dots.Width <= 0 || dots.Height <= 0)
            {
                return;
            }

            RectangleF rect = new RectangleF(
                paperX + dots.X * paperScale,
                paperY + dots.Y * paperScale,
                dots.Width * paperScale,
                dots.Height * paperScale);

            using (Pen pen = new Pen(Color.FromArgb(210, Theme.Accent), 1.6f))
            {
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            }

            Rectangle handle = HandleRect(rect);
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen pen = new Pen(Theme.Accent, 1.5f))
            {
                g.FillRectangle(fill, handle);
                g.DrawRectangle(pen, handle);
            }
        }

        private static Rectangle HandleRect(RectangleF rect)
        {
            return new Rectangle(
                (int)Math.Round(rect.Right) - HandleSize / 2,
                (int)Math.Round(rect.Bottom) - HandleSize / 2,
                HandleSize,
                HandleSize);
        }

        private RectangleF ScreenRect(LabelItem item)
        {
            Rectangle dots = LabelRenderer.GetItemBounds(item);
            return new RectangleF(
                paperX + dots.X * paperScale,
                paperY + dots.Y * paperScale,
                dots.Width * paperScale,
                dots.Height * paperScale);
        }

        private int HitItem(Point point)
        {
            if (Items == null || paperScale <= 0f)
            {
                return -1;
            }
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                LabelItem item = Items[i];
                if (item == null || string.IsNullOrEmpty((item.Text ?? "").Trim()))
                {
                    continue;
                }
                Rectangle dots = LabelRenderer.GetItemBounds(item);
                if (dots.Width <= 0 || dots.Height <= 0)
                {
                    continue;
                }
                if (ScreenRect(item).Contains(point))
                {
                    return i;
                }
            }
            return -1;
        }

        private bool HandleContains(Point point)
        {
            if (Items == null || activeIndex < 0 || activeIndex >= Items.Count || paperScale <= 0f)
            {
                return false;
            }
            LabelItem active = Items[activeIndex];
            if (active == null || string.IsNullOrEmpty((active.Text ?? "").Trim()))
            {
                return false;
            }
            Rectangle dots = LabelRenderer.GetItemBounds(active);
            if (dots.Width <= 0 || dots.Height <= 0)
            {
                return false;
            }
            return HandleRect(ScreenRect(Items[activeIndex])).Contains(point);
        }

        private void Select(int index)
        {
            if (activeIndex == index)
            {
                Invalidate();
                return;
            }
            activeIndex = index;
            Invalidate();
            if (SelectionChanged != null)
            {
                SelectionChanged(index);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                int rightHit = HitItem(e.Location);
                if (rightHit >= 0)
                {
                    Select(rightHit);
                }
                return;
            }
            if (e.Button != MouseButtons.Left || paperScale <= 0f || Items == null)
            {
                return;
            }

            if (HandleContains(e.Location))
            {
                BeginResize(e.Location);
                return;
            }

            int index = HitItem(e.Location);
            if (index < 0)
            {
                return;
            }

            Select(index);
            dragIndex = index;
            dragging = true;
            dragStart = e.Location;
            startX = Items[index].X;
            startY = Items[index].Y;
            fitTextOnDrag = Items[index].Kind == LabelItemKind.Text &&
                            Items[index].TextWidth >= LabelRenderer.ContentWidth - 2;
            Capture = true;
        }

        private void BeginResize(Point point)
        {
            LabelItem item = Items[activeIndex];
            Rectangle bounds = LabelRenderer.GetItemBounds(item);
            dragIndex = activeIndex;
            resizing = true;
            dragStart = point;
            startX = item.X;
            startY = item.Y;
            startWidth = bounds.Width;
            startHeight = bounds.Height;
            startFontSize = item.FontSize;
            startBarcodeHeight = item.BarcodeHeight;
            startQrSize = item.QrSize;
            if (startWidth <= 0)
            {
                startWidth = 100;
            }
            if (startHeight <= 0)
            {
                startHeight = 1;
            }
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (Items == null || paperScale <= 0f)
            {
                return;
            }

            if (!dragging && !resizing)
            {
                if (HandleContains(e.Location))
                {
                    Cursor = Cursors.SizeNWSE;
                }
                else if (HitItem(e.Location) >= 0)
                {
                    Cursor = Cursors.SizeAll;
                }
                else
                {
                    Cursor = Cursors.Default;
                }
                return;
            }

            if (dragIndex < 0 || dragIndex >= Items.Count)
            {
                return;
            }

            LabelItem item = Items[dragIndex];
            int dx = (int)Math.Round((e.X - dragStart.X) / paperScale);
            int dy = (int)Math.Round((e.Y - dragStart.Y) / paperScale);

            if (dragging)
            {
                if (fitTextOnDrag)
                {
                    int inkWidth = LabelRenderer.MeasureTextInkWidth(item);
                    if (inkWidth < item.TextWidth)
                    {
                        int oldWidth = item.TextWidth;
                        if (item.Align == LabelAlign.Center)
                        {
                            item.X += (oldWidth - inkWidth) / 2;
                        }
                        else if (item.Align == LabelAlign.Right)
                        {
                            item.X += oldWidth - inkWidth;
                        }
                        item.TextWidth = inkWidth;
                        startX = item.X;
                    }
                    fitTextOnDrag = false;
                }
                Rectangle bounds = LabelRenderer.GetItemBounds(item);
                int maxX = LabelRenderer.WidthDots - bounds.Width;
                int maxY = LabelRenderer.HeightDots - bounds.Height;
                if (maxX < 0)
                {
                    maxX = 0;
                }
                if (maxY < 0)
                {
                    maxY = 0;
                }
                item.X = Clamp(startX + dx, 0, maxX);
                item.Y = Clamp(startY + dy, 0, maxY);
            }
            else if (resizing)
            {
                if (item.Kind == LabelItemKind.Text)
                {
                    float scaleX = (startWidth + dx) / (float)Math.Max(1, startWidth);
                    float scaleY = (startHeight + dy) / (float)Math.Max(1, startHeight);
                    float factor = Math.Abs(dx) >= Math.Abs(dy) ? scaleX : scaleY;
                    if (factor < 0.05f)
                    {
                        factor = 0.05f;
                    }
                    float newSize = (float)Math.Round(startFontSize * factor * 2f) / 2f;
                    if (newSize < LabelRenderer.TextSizeMin)
                    {
                        newSize = LabelRenderer.TextSizeMin;
                    }
                    if (newSize > LabelRenderer.TextSizeMax)
                    {
                        newSize = LabelRenderer.TextSizeMax;
                    }
                    item.FontSize = newSize;
                    item.AutoWidth = true;
                    LabelRenderer.FitTextWidth(item);
                    item.LockSize();
                }
                else if (item.Kind == LabelItemKind.Barcode)
                {
                    int maxWidth = LabelRenderer.WidthDots - item.X;
                    if (maxWidth < 20)
                    {
                        maxWidth = 20;
                    }
                    item.BarcodeWidth = Clamp(startWidth + dx, 20, maxWidth);
                    int hrtHeight = LabelRenderer.GetBarcodeTextHeight(item);
                    int maxHeight = LabelRenderer.HeightDots - item.Y - 4 - hrtHeight;
                    if (maxHeight > LabelRenderer.BarcodeHeightMax)
                    {
                        maxHeight = LabelRenderer.BarcodeHeightMax;
                    }
                    if (maxHeight < LabelRenderer.BarcodeHeightMin)
                    {
                        maxHeight = LabelRenderer.BarcodeHeightMin;
                    }
                    item.BarcodeHeight = Clamp(startBarcodeHeight + dy, LabelRenderer.BarcodeHeightMin, maxHeight);
                    item.LockSize();
                }
                else
                {
                    int grow = Math.Max(dx, dy);
                    int maxSize = Math.Min(LabelRenderer.QrSizeMax, Math.Min(LabelRenderer.WidthDots - item.X, LabelRenderer.HeightDots - item.Y));
                    if (maxSize < LabelRenderer.QrSizeMin)
                    {
                        maxSize = LabelRenderer.QrSizeMin;
                    }
                    item.QrSize = Clamp(startQrSize + grow, LabelRenderer.QrSizeMin, maxSize);
                    item.LockSize();
                }
            }

            Invalidate();
            if (ItemChanged != null)
            {
                ItemChanged();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            resizing = false;
            dragIndex = -1;
            Capture = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            dragging = false;
            resizing = false;
            dragIndex = -1;
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Control) == Keys.Control)
            {
                ChangeZoom(e.Delta > 0 ? 1.25f : 1f / 1.25f);
                return;
            }
            if (Items == null || paperScale <= 0f)
            {
                base.OnMouseWheel(e);
                return;
            }

            int index = HitItem(e.Location);
            if (index < 0)
            {
                index = activeIndex;
            }
            if (index < 0 || index >= Items.Count)
            {
                base.OnMouseWheel(e);
                return;
            }

            LabelItem item = Items[index];
            int direction = e.Delta > 0 ? 1 : -1;
            Select(index);

            if (item.Kind == LabelItemKind.Text)
            {
                item.FontSize = LabelRenderer.ClampTextSize(item.FontSize + 0.5f * direction);
                LabelRenderer.FitTextWidth(item);
                item.LockSize();
            }
            else if (item.Kind == LabelItemKind.Barcode)
            {
                int hrtHeight = LabelRenderer.GetBarcodeTextHeight(item);
                int maxHeight = LabelRenderer.HeightDots - item.Y - 4 - hrtHeight;
                if (maxHeight > LabelRenderer.BarcodeHeightMax)
                {
                    maxHeight = LabelRenderer.BarcodeHeightMax;
                }
                if (maxHeight < LabelRenderer.BarcodeHeightMin)
                {
                    maxHeight = LabelRenderer.BarcodeHeightMin;
                }
                item.BarcodeHeight = Clamp(item.BarcodeHeight + 4 * direction, LabelRenderer.BarcodeHeightMin, maxHeight);
                item.LockSize();
            }
            else
            {
                int maxSize = Math.Min(LabelRenderer.QrSizeMax, Math.Min(LabelRenderer.WidthDots - item.X, LabelRenderer.HeightDots - item.Y));
                if (maxSize < LabelRenderer.QrSizeMin)
                {
                    maxSize = LabelRenderer.QrSizeMin;
                }
                item.QrSize = Clamp(item.QrSize + 10 * direction, LabelRenderer.QrSizeMin, maxSize);
                item.LockSize();
            }

            Invalidate();
            if (ItemChanged != null)
            {
                ItemChanged();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left || Items == null)
            {
                return;
            }
            int index = HitItem(e.Location);
            if (index < 0)
            {
                return;
            }
            Select(index);
            if (ItemActivated != null)
            {
                ItemActivated(index);
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && label != null)
            {
                label.Dispose();
                label = null;
            }
            base.Dispose(disposing);
        }
    }
}