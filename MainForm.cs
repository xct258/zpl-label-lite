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
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color BorderColor = Color.FromArgb(203, 213, 225);
        private static readonly Color PanelColor = Color.FromArgb(238, 241, 246);
        private static readonly Color SuccessColor = Color.FromArgb(21, 128, 61);
        private static readonly Color ErrorColor = Color.FromArgb(220, 38, 38);

        private TextBox titleBox;
        private TextBox line1Box;
        private TextBox line2Box;
        private TextBox line3Box;
        private TextBox barcodeBox;
        private TextBox ipBox;
        private TextBox portBox;
        private NumericUpDown copiesBox;
        private Button printButton;
        private Button testButton;
        private Label statusLabel;
        private PreviewControl preview;
        private LabelResult current;
        private bool busy;
        private readonly string settingsPath;

        public MainForm()
        {
            settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ZplLabelLite",
                "settings.ini");

            BuildUi();
            LoadSettings();
            WireEvents();
            RefreshPreview();
        }

        private void BuildUi()
        {
            Text = "ZPL 标签打印 Lite";
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(1040, workArea.Width - 60);
            int windowHeight = Math.Min(680, workArea.Height - 80);
            if (windowWidth < 900)
            {
                windowWidth = Math.Min(900, workArea.Width);
            }
            if (windowHeight < 560)
            {
                windowHeight = Math.Min(560, workArea.Height);
            }
            ClientSize = new Size(windowWidth, windowHeight);
            MinimumSize = new Size(Math.Min(900, workArea.Width), Math.Min(560, workArea.Height));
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
                // 某些环境（如 Mono）无法提取图标，忽略
            }

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Margin = Padding.Empty;
            root.Padding = Padding.Empty;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            preview = new PreviewControl();
            preview.Dock = DockStyle.Fill;
            preview.Margin = Padding.Empty;
            root.Controls.Add(preview, 0, 0);

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.Margin = Padding.Empty;
            right.BackColor = Color.White;
            right.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    e.Graphics.DrawLine(pen, 0, 0, 0, right.Height);
                }
            };
            root.Controls.Add(right, 1, 0);

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;
            content.AutoScroll = true;
            right.Controls.Add(content);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 130;
            bottom.BackColor = Color.White;
            bottom.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0);
                }
            };
            right.Controls.Add(bottom);

            const int x = 22;
            const int width = 316;
            int y = 16;

            AddSection(content, "标签内容", x, y);
            y += 28;

            AddFieldLabel(content, "标题", x, y);
            y += 16;
            titleBox = AddInput(content, x, y, width);
            y += 40;

            AddFieldLabel(content, "第一行", x, y);
            y += 16;
            line1Box = AddInput(content, x, y, width);
            y += 40;

            AddFieldLabel(content, "第二行", x, y);
            y += 16;
            line2Box = AddInput(content, x, y, width);
            y += 40;

            AddFieldLabel(content, "第三行", x, y);
            y += 16;
            line3Box = AddInput(content, x, y, width);
            y += 40;

            AddFieldLabel(content, "条码内容", x, y);
            y += 16;
            barcodeBox = AddInput(content, x, y, width);
            y += 38;

            AddHint(content, "支持 Code 128：英文、数字和常用符号", x, y, 18);
            y += 20;

            Panel separator = new Panel();
            separator.Left = x;
            separator.Top = y;
            separator.Width = width;
            separator.Height = 1;
            separator.BackColor = Color.FromArgb(226, 232, 240);
            content.Controls.Add(separator);
            y += 14;

            AddSection(content, "打印机设置", x, y);
            y += 28;

            AddFieldLabel(content, "打印机 IP", x, y);
            AddFieldLabel(content, "端口", x + 190, y);
            AddFieldLabel(content, "份数", x + 256, y);
            y += 16;

            ipBox = AddInput(content, x, y, 180);
            portBox = AddInput(content, x + 190, y, 56);
            copiesBox = AddNumeric(content, x + 256, y, 60, 1, 999);
            y += 40;

            testButton = AddButton(content, "测试连接", x, y, 120, 32, false);
            y += 42;

            AddHint(
                content,
                "通过 TCP 9100 直接发送 ZPL，无需安装打印机驱动。\r\n打印内容按 300 dpi 点阵输出。",
                x,
                y,
                42);

            printButton = AddButton(bottom, "打印标签", 22, 14, 316, 44, true);
            printButton.Click += delegate { PrintLabel(); };
            testButton.Click += delegate { TestConnection(); };

            statusLabel = new Label();
            statusLabel.Left = 22;
            statusLabel.Top = 66;
            statusLabel.Width = 316;
            statusLabel.Height = 38;
            statusLabel.Font = new Font(LabelRenderer.UiFontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            statusLabel.ForeColor = MutedColor;
            statusLabel.Text = "就绪";
            bottom.Controls.Add(statusLabel);

            Label meta = new Label();
            meta.Left = 22;
            meta.Top = 108;
            meta.Width = 316;
            meta.Height = 16;
            meta.Font = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point);
            meta.ForeColor = Color.FromArgb(148, 163, 184);
            meta.Text = "45 × 30 mm · 300 dpi · 531 × 354 点";
            bottom.Controls.Add(meta);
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

        private void AddHint(Control parent, string text, int x, int y, int height)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.Left = x;
            label.Top = y;
            label.Width = 316;
            label.Height = height;
            label.Text = text;
            label.Font = new Font(LabelRenderer.UiFontFamily, 8f, FontStyle.Regular, GraphicsUnit.Point);
            label.ForeColor = Color.FromArgb(148, 163, 184);
            label.BackColor = Color.White;
            parent.Controls.Add(label);
        }

        private TextBox AddInput(Control parent, int x, int y, int width)
        {
            Panel box = new Panel();
            box.Left = x;
            box.Top = y;
            box.Width = width;
            box.Height = 34;
            box.BackColor = Color.White;

            TextBox textBox = new TextBox();
            textBox.BorderStyle = BorderStyle.None;
            textBox.Font = new Font(LabelRenderer.UiFontFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            textBox.Left = 9;
            textBox.Top = 7;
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

        private void WireEvents()
        {
            EventHandler changed = delegate { RefreshPreview(); };
            titleBox.TextChanged += changed;
            line1Box.TextChanged += changed;
            line2Box.TextChanged += changed;
            line3Box.TextChanged += changed;
            barcodeBox.TextChanged += changed;
        }

        private LabelContent GetContent()
        {
            LabelContent content = new LabelContent();
            content.Title = titleBox.Text;
            content.Line1 = line1Box.Text;
            content.Line2 = line2Box.Text;
            content.Line3 = line3Box.Text;
            content.Barcode = barcodeBox.Text;
            return content;
        }

        private void RefreshPreview()
        {
            LabelResult result;
            try
            {
                result = LabelRenderer.Render(GetContent());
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
            }
            else
            {
                string text = "就绪 · 531 × 354 点";
                if (result.BarcodeDots > 0)
                {
                    text += " · 条码 " + result.BarcodeDots + " 点";
                    if (result.BarcodeModule < 2)
                    {
                        text += "（模块偏窄）";
                    }
                }
                SetStatus(text, MutedColor);
            }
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
            titleBox.Text = "产品标签";
            line1Box.Text = "名称：无线鼠标";
            line2Box.Text = "型号：WM-300";
            line3Box.Text = "规格：2.4GHz 无线";
            barcodeBox.Text = "WM300-2026-0001";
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

                titleBox.Text = ReadValue(values, "title", titleBox.Text);
                line1Box.Text = ReadValue(values, "line1", line1Box.Text);
                line2Box.Text = ReadValue(values, "line2", line2Box.Text);
                line3Box.Text = ReadValue(values, "line3", line3Box.Text);
                barcodeBox.Text = ReadValue(values, "barcode", barcodeBox.Text);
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
            }
            catch
            {
                // 配置损坏时使用默认值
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

                string[] lines = new string[]
                {
                    "host=" + ipBox.Text.Trim(),
                    "port=" + portBox.Text.Trim(),
                    "copies=" + ((int)copiesBox.Value).ToString(),
                    "title=" + titleBox.Text,
                    "line1=" + line1Box.Text,
                    "line2=" + line2Box.Text,
                    "line3=" + line3Box.Text,
                    "barcode=" + barcodeBox.Text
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
