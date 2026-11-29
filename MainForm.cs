using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZplLabelLite
{
    internal sealed class MainForm : Form
    {
        private static readonly Color Accent = Color.FromArgb(37, 99, 235);
        private static readonly Color AccentDark = Color.FromArgb(29, 78, 216);
        private static readonly Color AccentSoft = Color.FromArgb(239, 244, 255);
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color LightMuted = Color.FromArgb(148, 163, 184);
        private static readonly Color BorderColor = Color.FromArgb(203, 213, 225);
        private static readonly Color SoftBorder = Color.FromArgb(226, 232, 240);
        private static readonly Color CardColor = Color.FromArgb(251, 252, 254);
        private static readonly Color PanelColor = Color.FromArgb(238, 241, 246);
        private static readonly Color SuccessColor = Color.FromArgb(21, 128, 61);
        private static readonly Color ErrorColor = Color.FromArgb(220, 38, 38);

        private readonly string settingsPath;
        private List<LabelItem> items;
        private FlowLayoutPanel itemList;
        private Label countLabel;
        private TextBox ipBox;
        private TextBox portBox;
        private NumericUpDown copiesBox;
        private Button printButton;
        private Button testButton;
        private Label statusLabel;
        private PreviewControl preview;
        private ToolTip tips;
        private LabelResult current;
        private bool busy;

        public MainForm()
        {
            settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ZplLabelLite",
                "settings.ini");

            items = CreateDefaultItems();
            BuildUi();
            LoadSettings();
            BuildRows();
            RefreshPreview();
        }

        private static List<LabelItem> CreateDefaultItems()
        {
            List<LabelItem> list = new List<LabelItem>();
            list.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Large, "产品标签"));
            list.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "名称：无线鼠标"));
            list.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "型号：WM-300"));
            list.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "规格：2.4GHz 无线"));
            list.Add(new LabelItem(LabelItemKind.Barcode, LabelTextStyle.Normal, "WM300-2026-0001"));
            return list;
        }

        private void BuildUi()
        {
            Text = "ZPL 标签打印 Lite";
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(1060, workArea.Width - 60);
            int windowHeight = Math.Min(700, workArea.Height - 80);
            if (windowWidth < 960)
            {
                windowWidth = Math.Min(960, workArea.Width);
            }
            if (windowHeight < 560)
            {
                windowHeight = Math.Min(560, workArea.Height);
            }
            ClientSize = new Size(windowWidth, windowHeight);
            MinimumSize = new Size(Math.Min(960, workArea.Width), Math.Min(560, workArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = PanelColor;
            Font = new Font(LabelRenderer.UiFontFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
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
            tips.AutoPopDelay = 4000;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Margin = Padding.Empty;
            root.Padding = Padding.Empty;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            preview = new PreviewControl();
            preview.Dock = DockStyle.Fill;
            preview.Margin = Padding.Empty;
            root.Controls.Add(preview, 0, 0);

            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.Margin = Padding.Empty;
            right.Padding = Padding.Empty;
            right.BackColor = Color.White;
            right.ColumnCount = 1;
            right.RowCount = 4;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 54f));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 150f));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 130f));
            root.Controls.Add(right, 1, 0);

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.Margin = Padding.Empty;
            header.BackColor = Color.White;
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(SoftBorder))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };
            right.Controls.Add(header, 0, 0);

            Label section = new Label();
            section.AutoSize = true;
            section.Left = 16;
            section.Top = 14;
            section.Text = "标签内容";
            section.Font = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            section.ForeColor = TextColor;
            header.Controls.Add(section);

            countLabel = new Label();
            countLabel.AutoSize = true;
            countLabel.Left = 84;
            countLabel.Top = 18;
            countLabel.Text = "0 项";
            countLabel.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            countLabel.ForeColor = LightMuted;
            header.Controls.Add(countLabel);

            Button addText = MakeHeaderButton(header, "+ 文字", 232, 12, 64, 28);
            addText.Click += delegate { AddTextItem(); };
            tips.SetToolTip(addText, "添加一行文字");

            Button addBarcode = MakeHeaderButton(header, "+ 条码", 302, 12, 64, 28);
            addBarcode.Click += delegate { AddBarcodeItem(); };
            tips.SetToolTip(addBarcode, "添加一个 Code 128 条码");

            itemList = new FlowLayoutPanel();
            itemList.Dock = DockStyle.Fill;
            itemList.Margin = Padding.Empty;
            itemList.BackColor = Color.White;
            itemList.FlowDirection = FlowDirection.TopDown;
            itemList.WrapContents = false;
            itemList.AutoScroll = true;
            itemList.Padding = new Padding(14, 4, 14, 4);
            right.Controls.Add(itemList, 0, 1);

            Panel printer = new Panel();
            printer.Dock = DockStyle.Fill;
            printer.Margin = Padding.Empty;
            printer.BackColor = Color.White;
            printer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(241, 245, 249)))
                {
                    e.Graphics.DrawLine(pen, 0, 0, printer.Width, 0);
                }
            };
            right.Controls.Add(printer, 0, 2);

            AddSection(printer, "打印机设置", 16, 8);

            AddFieldLabel(printer, "打印机 IP", 16, 34);
            AddFieldLabel(printer, "端口", 222, 34);
            AddFieldLabel(printer, "份数", 288, 34);

            ipBox = AddInput(printer, 16, 51, 198);
            portBox = AddInput(printer, 222, 51, 58);
            copiesBox = AddNumeric(printer, 288, 51, 72, 1, 999);

            testButton = AddButton(printer, "测试连接", 16, 92, 110, 30, false);
            testButton.Click += delegate { TestConnection(); };

            Label proto = new Label();
            proto.AutoSize = true;
            proto.Left = 134;
            proto.Top = 99;
            proto.Text = "TCP 9100 · ZPL 点阵";
            proto.Font = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point);
            proto.ForeColor = LightMuted;
            printer.Controls.Add(proto);

            Panel action = new Panel();
            action.Dock = DockStyle.Fill;
            action.Margin = Padding.Empty;
            action.BackColor = Color.White;
            action.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(SoftBorder))
                {
                    e.Graphics.DrawLine(pen, 0, 0, action.Width, 0);
                }
            };
            right.Controls.Add(action, 0, 3);

            printButton = AddButton(action, "打印标签", 16, 10, 348, 44, true);
            printButton.Click += delegate { PrintLabel(); };

            statusLabel = new Label();
            statusLabel.Left = 16;
            statusLabel.Top = 61;
            statusLabel.Width = 348;
            statusLabel.Height = 38;
            statusLabel.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            statusLabel.ForeColor = MutedColor;
            statusLabel.Text = "就绪";
            action.Controls.Add(statusLabel);

            Label meta = new Label();
            meta.Left = 16;
            meta.Top = 105;
            meta.Width = 348;
            meta.Height = 16;
            meta.Font = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point);
            meta.ForeColor = LightMuted;
            meta.Text = "45 × 30 mm · 300 dpi · 531 × 354 点";
            action.Controls.Add(meta);
        }

        private void AddTextItem()
        {
            // 默认插到第一条码之前，保持“文字在上、条码在下”的常见布局
            int index = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind == LabelItemKind.Barcode)
                {
                    index = i;
                    break;
                }
            }
            items.Insert(index, new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, "新文字"));
            BuildRows(index);
            RefreshPreview();
        }

        private void AddBarcodeItem()
        {
            items.Add(new LabelItem(LabelItemKind.Barcode, LabelTextStyle.Normal, "123456789012"));
            BuildRows(items.Count - 1);
            RefreshPreview();
        }

        private void BuildRows(int focusIndex = -1)
        {
            while (itemList.Controls.Count > 0)
            {
                Control old = itemList.Controls[0];
                itemList.Controls.RemoveAt(0);
                old.Dispose();
            }

            countLabel.Text = items.Count + " 项";
            if (items.Count == 0)
            {
                Label empty = new Label();
                empty.Width = 324;
                empty.Height = 86;
                empty.Margin = new Padding(0, 0, 0, 8);
                empty.Text = "还没有内容\r\n点击右上角「+ 文字」或「+ 条码」添加";
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Font = new Font(LabelRenderer.UiFontFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
                empty.ForeColor = LightMuted;
                itemList.Controls.Add(empty);
                return;
            }

            TextBox focusBox = null;
            Panel focusCard = null;
            for (int i = 0; i < items.Count; i++)
            {
                TextBox input;
                Panel card = BuildItemCard(items[i], i, out input);
                itemList.Controls.Add(card);
                if (i == focusIndex)
                {
                    focusBox = input;
                    focusCard = card;
                }
            }

            itemList.PerformLayout();
            if (focusBox != null && focusCard != null)
            {
                itemList.ScrollControlIntoView(focusCard);
                if (IsHandleCreated)
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (!focusBox.IsDisposed)
                        {
                            focusBox.Focus();
                            focusBox.SelectAll();
                        }
                    }));
                }
            }
        }

        private Panel BuildItemCard(LabelItem item, int index, out TextBox input)
        {
            Panel card = new Panel();
            card.Width = 324;
            card.Height = 66;
            card.BackColor = CardColor;
            card.Margin = new Padding(0, 0, 0, 5);
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(SoftBorder))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };

            Label type = new Label();
            type.AutoSize = true;
            type.Left = 10;
            type.Top = 4;
            type.Text = item.Kind == LabelItemKind.Barcode ? "条形码" : "文字";
            type.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Bold, GraphicsUnit.Point);
            type.ForeColor = Color.FromArgb(71, 85, 105);
            card.Controls.Add(type);

            if (item.Kind == LabelItemKind.Text)
            {
                ComboBox style = new ComboBox();
                style.Left = 56;
                style.Top = 2;
                style.Width = 78;
                style.DropDownStyle = ComboBoxStyle.DropDownList;
                style.FlatStyle = FlatStyle.Flat;
                style.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
                style.Items.AddRange(new object[] { "标题", "正文", "小字" });
                style.SelectedIndex = (int)item.Style;
                style.SelectedIndexChanged += delegate
                {
                    item.Style = (LabelTextStyle)style.SelectedIndex;
                    RefreshPreview();
                };
                tips.SetToolTip(style, "文字大小");
                card.Controls.Add(style);
            }
            else
            {
                Label kind = new Label();
                kind.AutoSize = true;
                kind.Left = 56;
                kind.Top = 7;
                kind.Text = "Code 128";
                kind.Font = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point);
                kind.ForeColor = LightMuted;
                card.Controls.Add(kind);
            }

            Button up = MakeMiniButton(card, "↑", 240, 2);
            tips.SetToolTip(up, "上移");
            up.Click += delegate
            {
                if (index <= 0)
                {
                    return;
                }
                LabelItem previous = items[index - 1];
                items[index - 1] = items[index];
                items[index] = previous;
                BuildRows(index - 1);
                RefreshPreview();
            };

            Button down = MakeMiniButton(card, "↓", 266, 2);
            tips.SetToolTip(down, "下移");
            down.Click += delegate
            {
                if (index >= items.Count - 1)
                {
                    return;
                }
                LabelItem next = items[index + 1];
                items[index + 1] = items[index];
                items[index] = next;
                BuildRows(index + 1);
                RefreshPreview();
            };

            Button remove = MakeMiniButton(card, "×", 292, 2);
            tips.SetToolTip(remove, "删除");
            remove.ForeColor = Color.FromArgb(148, 163, 184);
            remove.Click += delegate
            {
                if (index < 0 || index >= items.Count)
                {
                    return;
                }
                items.RemoveAt(index);
                int focus = index < items.Count ? index : items.Count - 1;
                BuildRows(focus);
                RefreshPreview();
            };

            TextBox textBox = AddInput(card, 10, 28, 304, 32);
            input = textBox;
            if (item.Kind == LabelItemKind.Barcode)
            {
                textBox.Font = new Font(
                    LabelRenderer.MonoFontFamily,
                    10.5f,
                    FontStyle.Regular,
                    GraphicsUnit.Point);
            }
            textBox.Text = item.Text;
            textBox.TextChanged += delegate
            {
                item.Text = textBox.Text;
                RefreshPreview();
            };

            return card;
        }

        private Button MakeHeaderButton(Control parent, string text, int x, int y, int width, int height)
        {
            Button button = new Button();
            button.Text = text;
            button.Left = x;
            button.Top = y;
            button.Width = width;
            button.Height = height;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = SoftBorder;
            button.BackColor = Color.White;
            button.ForeColor = Accent;
            button.Font = new Font(LabelRenderer.UiFontFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            button.MouseEnter += delegate
            {
                if (button.Enabled)
                {
                    button.BackColor = AccentSoft;
                }
            };
            button.MouseLeave += delegate
            {
                if (button.Enabled)
                {
                    button.BackColor = Color.White;
                }
            };
            parent.Controls.Add(button);
            return button;
        }

        private Button MakeMiniButton(Control parent, string text, int x, int y)
        {
            Button button = new Button();
            button.Text = text;
            button.Left = x;
            button.Top = y;
            button.Width = 24;
            button.Height = 24;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = CardColor;
            button.ForeColor = Color.FromArgb(100, 116, 139);
            button.Font = new Font(LabelRenderer.UiFontFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);
            button.Cursor = Cursors.Hand;
            button.TabStop = false;
            button.UseVisualStyleBackColor = false;
            button.MouseEnter += delegate
            {
                if (button.Enabled)
                {
                    button.BackColor = Color.FromArgb(238, 242, 248);
                }
            };
            button.MouseLeave += delegate
            {
                if (button.Enabled)
                {
                    button.BackColor = CardColor;
                }
            };
            parent.Controls.Add(button);
            return button;
        }

        private void AddSection(Control parent, string text, int x, int y)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Left = x;
            label.Top = y;
            label.Text = text;
            label.Font = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            label.ForeColor = TextColor;
            label.BackColor = Color.White;
            parent.Controls.Add(label);
        }

        private void AddFieldLabel(Control parent, string text, int x, int y)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Left = x;
            label.Top = y;
            label.Text = text;
            label.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            label.ForeColor = MutedColor;
            label.BackColor = Color.White;
            parent.Controls.Add(label);
        }

        private TextBox AddInput(Control parent, int x, int y, int width, int height = 34)
        {
            Panel box = new Panel();
            box.Left = x;
            box.Top = y;
            box.Width = width;
            box.Height = height;
            box.BackColor = Color.White;

            TextBox textBox = new TextBox();
            textBox.BorderStyle = BorderStyle.None;
            textBox.Font = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            textBox.Left = 9;
            textBox.Top = height >= 34 ? 7 : 6;
            textBox.Width = width - 18;
            textBox.BackColor = Color.White;
            box.Controls.Add(textBox);

            box.Paint += delegate(object sender, PaintEventArgs e)
            {
                Panel panel = (Panel)sender;
                Color color = textBox.Focused ? Accent : BorderColor;
                using (Pen pen = new Pen(color))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
                }
            };
            textBox.GotFocus += delegate { box.Invalidate(); };
            textBox.LostFocus += delegate { box.Invalidate(); };

            parent.Controls.Add(box);
            return textBox;
        }

        private NumericUpDown AddNumeric(Control parent, int x, int y, int width, int min, int max)
        {
            Panel box = new Panel();
            box.Left = x;
            box.Top = y;
            box.Width = width;
            box.Height = 34;
            box.BackColor = Color.White;

            NumericUpDown numeric = new NumericUpDown();
            numeric.BorderStyle = BorderStyle.None;
            numeric.Font = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            numeric.Minimum = min;
            numeric.Maximum = max;
            numeric.Value = 1;
            numeric.Left = 6;
            numeric.Top = 7;
            numeric.Width = width - 12;
            box.Controls.Add(numeric);

            box.Paint += delegate(object sender, PaintEventArgs e)
            {
                Panel panel = (Panel)sender;
                Color color = numeric.Focused ? Accent : BorderColor;
                using (Pen pen = new Pen(color))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
                }
            };
            numeric.GotFocus += delegate { box.Invalidate(); };
            numeric.LostFocus += delegate { box.Invalidate(); };

            parent.Controls.Add(box);
            return numeric;
        }

        private Button AddButton(
            Control parent,
            string text,
            int x,
            int y,
            int width,
            int height,
            bool primary)
        {
            Button button = new Button();
            button.Text = text;
            button.Left = x;
            button.Top = y;
            button.Width = width;
            button.Height = height;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = BorderColor;
            button.BackColor = primary ? Accent : Color.White;
            button.ForeColor = primary ? Color.White : TextColor;
            button.Font = new Font(
                LabelRenderer.UiFontFamily,
                primary ? 10.5f : 9f,
                primary ? FontStyle.Bold : FontStyle.Regular,
                GraphicsUnit.Point);
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;

            if (primary)
            {
                button.MouseEnter += delegate
                {
                    if (button.Enabled)
                    {
                        button.BackColor = AccentDark;
                    }
                };
                button.MouseLeave += delegate
                {
                    if (button.Enabled)
                    {
                        button.BackColor = Accent;
                    }
                };
                button.EnabledChanged += delegate
                {
                    button.BackColor = button.Enabled ? Accent : Color.FromArgb(148, 163, 184);
                };
            }
            else
            {
                button.MouseEnter += delegate
                {
                    if (button.Enabled)
                    {
                        button.BackColor = Color.FromArgb(248, 250, 252);
                    }
                };
                button.MouseLeave += delegate
                {
                    if (button.Enabled)
                    {
                        button.BackColor = Color.White;
                    }
                };
            }

            parent.Controls.Add(button);
            return button;
        }

        private void RefreshPreview()
        {
            LabelResult result;
            try
            {
                LabelContent content = new LabelContent();
                content.Items = items;
                result = LabelRenderer.Render(content);
            }
            catch (Exception ex)
            {
                SetStatus("预览生成失败：" + ex.Message, ErrorColor);
                printButton.Enabled = false;
                return;
            }

            current = result;
            preview.SetLabel(result.Preview);

            bool hasError = !string.IsNullOrEmpty(result.Error);
            printButton.Enabled = !busy && !hasError;
            if (busy)
            {
                return;
            }

            if (hasError)
            {
                SetStatus(result.Error, ErrorColor);
                return;
            }

            string text = "就绪 · " + items.Count + " 项 · 531 × 354 点";
            if (result.BarcodeCount > 0)
            {
                text += " · " + result.BarcodeCount + " 个条码";
                if (result.BarcodeModule < 2)
                {
                    text += "（模块偏窄）";
                }
            }
            SetStatus(text, MutedColor);
        }

        private void SetStatus(string text, Color color)
        {
            statusLabel.Text = text;
            statusLabel.ForeColor = color;
        }

        private bool ValidateTarget(out string host, out int port)
        {
            host = ipBox.Text.Trim();
            port = 0;
            if (host.Length == 0)
            {
                SetStatus("请填写打印机 IP 地址", ErrorColor);
                return false;
            }
            if (!int.TryParse(portBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                SetStatus("端口必须是 1 - 65535 之间的数字", ErrorColor);
                return false;
            }
            return true;
        }

        private void PrintLabel()
        {
            if (busy || current == null || !string.IsNullOrEmpty(current.Error))
            {
                return;
            }

            string host;
            int port;
            if (!ValidateTarget(out host, out port))
            {
                return;
            }

            int copies = (int)copiesBox.Value;
            string zpl = LabelRenderer.BuildZpl(current, copies);
            int bytes = Encoding.ASCII.GetByteCount(zpl);

            busy = true;
            printButton.Enabled = false;
            testButton.Enabled = false;
            SetStatus("正在发送 " + bytes.ToString("N0") + " 字节到 " + host + ":" + port + " …", Accent);

            ThreadPool.QueueUserWorkItem(delegate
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

        private void TestConnection()
        {
            if (busy)
            {
                return;
            }

            string host;
            int port;
            if (!ValidateTarget(out host, out port))
            {
                return;
            }

            busy = true;
            testButton.Enabled = false;
            printButton.Enabled = false;
            SetStatus("正在连接 " + host + ":" + port + " …", Accent);

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                string message;
                DateTime start = DateTime.Now;
                try
                {
                    SendTcp(host, port, null);
                    int elapsed = (int)(DateTime.Now - start).TotalMilliseconds;
                    ok = true;
                    message = "连接成功 · " + host + ":" + port + "（" + elapsed + " ms）";
                }
                catch (Exception ex)
                {
                    message = "连接失败：" + ex.Message;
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
            testButton.Enabled = true;
            printButton.Enabled = current != null && string.IsNullOrEmpty(current.Error);
            SetStatus(message, ok ? SuccessColor : ErrorColor);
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

        private void LoadSettings()
        {
            ipBox.Text = "10.85.21.231";
            portBox.Text = "9100";
            copiesBox.Value = 1;

            try
            {
                if (!File.Exists(settingsPath))
                {
                    return;
                }

                Dictionary<string, string> values = new Dictionary<string, string>();
                string[] lines = File.ReadAllLines(settingsPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    int index = lines[i].IndexOf('=');
                    if (index <= 0)
                    {
                        continue;
                    }
                    values[lines[i].Substring(0, index)] = lines[i].Substring(index + 1);
                }

                ipBox.Text = ReadValue(values, "host", ipBox.Text);

                string port = ReadValue(values, "port", portBox.Text);
                int parsedPort;
                if (int.TryParse(port, out parsedPort) && parsedPort >= 1 && parsedPort <= 65535)
                {
                    portBox.Text = parsedPort.ToString();
                }

                string copies = ReadValue(values, "copies", "1");
                int parsedCopies;
                if (int.TryParse(copies, out parsedCopies) && parsedCopies >= 1 && parsedCopies <= 999)
                {
                    copiesBox.Value = parsedCopies;
                }

                bool loaded = false;
                string packed;
                if (values.TryGetValue("items", out packed))
                {
                    List<LabelItem> decoded = DecodeItems(packed);
                    if (decoded != null)
                    {
                        items = decoded;
                        loaded = true;
                    }
                }

                if (!loaded)
                {
                    // 兼容旧版固定字段的配置
                    List<LabelItem> legacy = new List<LabelItem>();
                    string title = ReadValue(values, "title", "");
                    if (title.Length > 0)
                    {
                        legacy.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Large, title));
                    }
                    string line1 = ReadValue(values, "line1", "");
                    if (line1.Length > 0)
                    {
                        legacy.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, line1));
                    }
                    string line2 = ReadValue(values, "line2", "");
                    if (line2.Length > 0)
                    {
                        legacy.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, line2));
                    }
                    string line3 = ReadValue(values, "line3", "");
                    if (line3.Length > 0)
                    {
                        legacy.Add(new LabelItem(LabelItemKind.Text, LabelTextStyle.Normal, line3));
                    }
                    string barcode = ReadValue(values, "barcode", "");
                    if (barcode.Length > 0)
                    {
                        legacy.Add(new LabelItem(LabelItemKind.Barcode, LabelTextStyle.Normal, barcode));
                    }
                    if (legacy.Count > 0)
                    {
                        items = legacy;
                    }
                }
            }
            catch
            {
                // 配置损坏时使用默认值
            }
        }

        private static List<LabelItem> DecodeItems(string packed)
        {
            try
            {
                string raw = Encoding.UTF8.GetString(Convert.FromBase64String(packed));
                List<LabelItem> list = new List<LabelItem>();
                string[] lines = raw.Replace("\r", "").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0)
                    {
                        continue;
                    }
                    string[] parts = lines[i].Split('\t');
                    if (parts.Length < 3)
                    {
                        continue;
                    }
                    LabelItem item = new LabelItem();
                    item.Kind = parts[0] == "B" ? LabelItemKind.Barcode : LabelItemKind.Text;
                    int style;
                    item.Style = int.TryParse(parts[1], out style) && style >= 0 && style <= 2
                        ? (LabelTextStyle)style
                        : LabelTextStyle.Normal;
                    StringBuilder text = new StringBuilder(parts[2]);
                    for (int p = 3; p < parts.Length; p++)
                    {
                        text.Append('\t').Append(parts[p]);
                    }
                    item.Text = text.ToString();
                    list.Add(item);
                }
                return list;
            }
            catch
            {
                return null;
            }
        }

        private static string ReadValue(Dictionary<string, string> values, string key, string fallback)
        {
            string value;
            if (values.TryGetValue(key, out value))
            {
                return value;
            }
            return fallback;
        }

        private void SaveSettings()
        {
            try
            {
                string directory = Path.GetDirectoryName(settingsPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                StringBuilder packed = new StringBuilder();
                for (int i = 0; i < items.Count; i++)
                {
                    LabelItem item = items[i];
                    string text = (item.Text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
                    packed.Append(item.Kind == LabelItemKind.Barcode ? 'B' : 'T').Append('\t');
                    packed.Append((int)item.Style).Append('\t').Append(text).Append('\n');
                }
                string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(packed.ToString()));

                string[] lines = new string[]
                {
                    "host=" + ipBox.Text.Trim(),
                    "port=" + portBox.Text.Trim(),
                    "copies=" + ((int)copiesBox.Value).ToString(),
                    "items=" + encoded
                };
                File.WriteAllLines(settingsPath, lines, new UTF8Encoding(false));
            }
            catch
            {
                // 无法保存配置时忽略
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveSettings();
            base.OnFormClosing(e);
        }
    }

    /// <summary>按 1:1 点阵显示标签，缩放时使用最近邻保持像素清晰。</summary>
    internal sealed class PreviewControl : Control
    {
        private Bitmap label;

        public PreviewControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.FromArgb(238, 241, 246);
            Font = new Font(LabelRenderer.UiFontFamily, 9f, FontStyle.Regular, GraphicsUnit.Point);
        }

        public void SetLabel(Bitmap bitmap)
        {
            Bitmap old = label;
            label = bitmap;
            if (old != null)
            {
                old.Dispose();
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using (Font titleFont = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (Font smallFont = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point))
            using (SolidBrush titleBrush = new SolidBrush(Color.FromArgb(51, 65, 85)))
            using (SolidBrush mutedBrush = new SolidBrush(Color.FromArgb(120, 134, 152)))
            {
                g.DrawString("实时预览", titleFont, titleBrush, 26f, 18f);
                string meta = "45 × 30 mm · 300 dpi";
                SizeF metaSize = g.MeasureString(meta, smallFont);
                g.DrawString(meta, smallFont, mutedBrush, Width - 26 - metaSize.Width, 22f);

                if (label == null)
                {
                    g.DrawString("正在生成预览…", smallFont, mutedBrush, 26f, 70f);
                    return;
                }

                float availableWidth = Width - 80f;
                float availableHeight = Height - 116f;
                if (availableWidth < 100f || availableHeight < 80f)
                {
                    return;
                }

                float scale = Math.Min(availableWidth / label.Width, availableHeight / label.Height);
                if (scale > 2.4f)
                {
                    scale = 2.4f;
                }

                int width = (int)Math.Round(label.Width * scale);
                int height = (int)Math.Round(label.Height * scale);
                int x = (Width - width) / 2;
                int y = 58 + (int)Math.Round((availableHeight - height) / 2f);

                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(26, 15, 23, 42)))
                {
                    g.FillRectangle(shadow, x + 3, y + 6, width, height);
                }

                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(label, new Rectangle(x, y, width, height));

                using (Pen border = new Pen(Color.FromArgb(214, 222, 234)))
                {
                    g.DrawRectangle(border, x - 1, y - 1, width + 1, height + 1);
                }

                g.DrawString("531 × 354 点 · ZPL 1bit", smallFont, mutedBrush, 26f, Height - 28f);
            }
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
