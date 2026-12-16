using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace ColoringA4
{
    internal sealed class MainForm : Form
    {
        private static readonly Color Canvas = Color.FromArgb(24, 26, 32);
        private static readonly Color PanelFill = Color.FromArgb(32, 35, 43);
        private static readonly Color ButtonFill = Color.FromArgb(40, 44, 54);
        private static readonly Color Ink = Color.FromArgb(239, 242, 248);
        private static readonly Color Muted = Color.FromArgb(170, 179, 192);
        private static readonly Color Border = Color.FromArgb(59, 64, 78);
        private static readonly Color Accent = Color.FromArgb(173, 170, 255);

        private readonly ArtworkPreview originalPreview = new ArtworkPreview(false);
        private readonly ArtworkPreview pagePreview = new ArtworkPreview(true);
        private readonly ChoiceButtons mode;
        private readonly NeuralContours neural = new NeuralContours();
        private readonly bool hasNeural = NeuralContours.IsAvailable;
        private readonly ChoiceButtons orientation = new ChoiceButtons("orientation", false, Strings.Get("portrait"), Strings.Get("landscape"));
        private readonly ValueSlider detail = new ValueSlider("detail", 0, 100, 55);
        private readonly ValueSlider thickness = new ValueSlider("thickness", 1, 5, 1);
        private readonly Label status = new Label();
        private readonly Button save;
        private readonly Button print;
        private EditorButton openButton;
        private EditorButton pasteButton;
        private EditorButton langEnButton;
        private EditorButton langRuButton;
        private Label titleLabel;
        private Label settingsTitleLabel;
        private Label processingLabel;
        private Label sheetLabel;
        private Label detailHeadingLabel;
        private Label thicknessHeadingLabel;
        private Label originalHeadingLabel;
        private Label pageHeadingLabel;
        private string statusKey = "margins10";
        private object[] statusArgs = new object[0];
        private readonly Timer debounce = new Timer { Interval = 160 };
        private Bitmap original;
        private Bitmap coloring;
        private CancellationTokenSource conversion;
        private string filename;
        private int sourceRevision;
        private bool alreadyLineArt;
        private bool closing;

        internal MainForm(string initialPath)
        {
            SuspendLayout();
            Text = Strings.Get("app_title");
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Canvas;
            ForeColor = Ink;
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(900, 570);
            mode = new ChoiceButtons("mode", true, ModeCaptions(hasNeural));

            var open = new EditorButton(Strings.Get("open_image"), false) { Width = 162 };
            open.AccessibleDescription = "Ctrl+O";
            open.Click += delegate { Browse(); };
            openButton = open;

            var paste = new EditorButton(Strings.Get("paste"), false) { Width = 100 };
            paste.AccessibleDescription = "Ctrl+V";
            paste.Click += delegate { PasteImage(); };
            pasteButton = paste;

            langEnButton = new EditorButton("EN", false) { Width = 46 };
            langEnButton.IsSelected = Strings.Current == UiLanguage.English;
            langEnButton.Click += delegate { SwitchLanguage(UiLanguage.English); };
            langRuButton = new EditorButton("RU", false) { Width = 46 };
            langRuButton.IsSelected = Strings.Current == UiLanguage.Russian;
            langRuButton.Click += delegate { SwitchLanguage(UiLanguage.Russian); };

            save = new EditorButton(Strings.Get("save"), true) { Width = 142 };
            save.AccessibleDescription = "Ctrl+S";
            save.Click += delegate { SaveArtwork(); };
            print = new EditorButton(Strings.Get("print"), false) { Width = 92 };
            print.AccessibleDescription = "Ctrl+P";
            print.Click += delegate { PrintColoring(); };
            SetReady(false);

            var root = Grid(1, 3);
            root.Padding = new Padding(18, 0, 18, 0);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            root.Controls.Add(BuildToolbar(paste, open), 0, 0);

            var workspace = Grid(3, 1);
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
            workspace.Controls.Add(PreviewPane(Strings.Get("original"), originalPreview), 0, 0);
            workspace.Controls.Add(PreviewPane(Strings.Get("coloring"), pagePreview), 1, 0);
            workspace.Controls.Add(BuildSettings(), 2, 0);
            root.Controls.Add(workspace, 0, 1);
            root.Controls.Add(BuildFooter(), 0, 2);
            Controls.Add(root);

            orientation.Changed += delegate { pagePreview.Display(coloring, Landscape); };
            mode.Changed += delegate { QueueConversion(); };
            detail.ValueChanged += delegate { QueueConversion(); };
            thickness.ValueChanged += delegate { QueueConversion(); };
            detail.Enabled = false;
            thickness.Enabled = false;

            EnableFileDrop(this);
            EnableFileDrop(root);
            EnableFileDrop(originalPreview);
            EnableFileDrop(pagePreview);
            debounce.Tick += delegate { ConvertPreview(); };
            if (!string.IsNullOrWhiteSpace(initialPath))
                Shown += delegate { LoadImage(initialPath); };
            ResumeLayout(false);
        }

        private bool Landscape { get { return orientation.SelectedIndex == 1; } }

        private static string[] ModeCaptions(bool neural)
        {
            return neural
                ? new[] { Strings.Get("mode_neural"), Strings.Get("mode_soft"), Strings.Get("mode_crisp") }
                : new[] { Strings.Get("mode_soft"), Strings.Get("mode_crisp") };
        }

        private void SwitchLanguage(UiLanguage lang)
        {
            if (Strings.Current == lang)
                return;
            Strings.SetLanguage(lang);
            Text = Strings.Get("app_title");
            if (titleLabel != null) titleLabel.Text = Strings.Get("app_title");
            if (openButton != null) openButton.Text = Strings.Get("open_image");
            if (pasteButton != null) pasteButton.Text = Strings.Get("paste");
            save.Text = Strings.Get("save");
            print.Text = Strings.Get("print");
            if (langEnButton != null) { langEnButton.IsSelected = lang == UiLanguage.English; langEnButton.Invalidate(); }
            if (langRuButton != null) { langRuButton.IsSelected = lang == UiLanguage.Russian; langRuButton.Invalidate(); }
            mode.RefreshCaptions("mode", ModeCaptions(hasNeural));
            orientation.RefreshCaptions("orientation", new[] { Strings.Get("portrait"), Strings.Get("landscape") });
            detail.RefreshLabel();
            thickness.RefreshLabel();
            if (settingsTitleLabel != null) settingsTitleLabel.Text = Strings.Get("settings");
            if (processingLabel != null) processingLabel.Text = Strings.Get("processing");
            if (sheetLabel != null) sheetLabel.Text = Strings.Get("sheet_a4");
            if (detailHeadingLabel != null) detailHeadingLabel.Text = Strings.Get("detail");
            if (thicknessHeadingLabel != null) thicknessHeadingLabel.Text = Strings.Get("thickness");
            if (originalHeadingLabel != null) originalHeadingLabel.Text = Strings.Get("original");
            if (pageHeadingLabel != null) pageHeadingLabel.Text = Strings.Get("coloring");
            originalPreview.RefreshTexts();
            pagePreview.RefreshTexts();
            RenderStatus();
        }

        private void SetStatus(string key, params object[] args)
        {
            statusKey = key;
            statusArgs = args ?? new object[0];
            RenderStatus();
        }

        private void RenderStatus()
        {
            switch (statusKey)
            {
                case "clipboard_empty":
                    status.Text = Strings.Get("clipboard_empty");
                    break;
                case "building_neural":
                    status.Text = Strings.Get("building_neural");
                    break;
                case "building":
                    status.Text = Strings.Get("building");
                    break;
                case "ready":
                    status.Text = (filename ?? "") + (alreadyLineArt ? "  ·  " + Strings.Get("ready_lines") : "") + "  ·  " + Strings.Get("margins10");
                    break;
                case "saved":
                    status.Text = Strings.Format("saved", statusArgs);
                    break;
                case "failed":
                    status.Text = Strings.Get("err_build");
                    break;
                default:
                    status.Text = Strings.Get("margins10");
                    break;
            }
        }

        private Control BuildToolbar(Button paste, Button open)
        {
            var toolbar = Grid(5, 1);
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var title = Caption(Strings.Get("app_title"), Ink);
            title.Font = new Font("Segoe UI Semibold", 17);
            titleLabel = title;
            paste.Anchor = AnchorStyles.Right;
            paste.Margin = new Padding(0, 0, 8, 0);
            open.Anchor = AnchorStyles.Right;
            if (langEnButton != null) { langEnButton.Anchor = AnchorStyles.Right; langEnButton.Margin = new Padding(0, 0, 6, 0); }
            if (langRuButton != null) { langRuButton.Anchor = AnchorStyles.Right; langRuButton.Margin = new Padding(0, 0, 12, 0); }
            toolbar.Controls.Add(title, 0, 0);
            toolbar.Controls.Add(langEnButton, 1, 0);
            toolbar.Controls.Add(langRuButton, 2, 0);
            toolbar.Controls.Add(paste, 3, 0);
            toolbar.Controls.Add(open, 4, 0);
            return toolbar;
        }

        private Control BuildSettings()
        {
            var panel = Grid(1, 11);
            panel.BackColor = PanelFill;
            panel.Padding = new Padding(14, 9, 14, 10);
            foreach (int height in new[] { 37, 25, hasNeural ? 120 : 80, 28, 28, 31, 28, 21, 29, 35 })
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = Caption(Strings.Get("settings"), Ink);
            title.Font = new Font("Segoe UI Semibold", 12);
            settingsTitleLabel = title;
            panel.Controls.Add(title, 0, 0);
            processingLabel = Caption(Strings.Get("processing"), Muted);
            panel.Controls.Add(processingLabel, 0, 1);
            panel.Controls.Add(mode, 0, 2);
            panel.Controls.Add(SliderHeader("detail", detail), 0, 3);
            panel.Controls.Add(detail, 0, 4);
            panel.Controls.Add(SliderHeader("thickness", thickness), 0, 5);
            panel.Controls.Add(thickness, 0, 6);
            var divider = new Panel { Dock = DockStyle.Fill, BackColor = Border, Margin = new Padding(0, 10, 0, 10) };
            panel.Controls.Add(divider, 0, 7);
            sheetLabel = Caption(Strings.Get("sheet_a4"), Muted);
            panel.Controls.Add(sheetLabel, 0, 8);
            panel.Controls.Add(orientation, 0, 9);
            return panel;
        }

        private Control BuildFooter()
        {
            var footer = Grid(3, 1);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
            print.Anchor = AnchorStyles.Left;
            save.Anchor = AnchorStyles.Right;
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.ForeColor = Muted;
            status.Margin = new Padding(0, 0, 12, 0);
            status.AutoEllipsis = true;
            SetStatus("margins10");
            footer.Controls.Add(status, 0, 0);
            footer.Controls.Add(print, 1, 0);
            footer.Controls.Add(save, 2, 0);
            return footer;
        }

        private Control SliderHeader(string headingKey, ValueSlider slider)
        {
            var labels = Grid(2, 1);
            labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            labels.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
            var value = Caption(slider.Value.ToString(), Ink);
            value.TextAlign = ContentAlignment.MiddleRight;
            slider.ValueChanged += delegate { value.Text = slider.Value.ToString(); };
            var heading = Caption(Strings.Get(headingKey), Muted);
            if (slider == detail) detailHeadingLabel = heading;
            else if (slider == thickness) thicknessHeadingLabel = heading;
            labels.Controls.Add(heading, 0, 0);
            labels.Controls.Add(value, 1, 0);
            return labels;
        }

        private Control PreviewPane(string heading, ArtworkPreview preview)
        {
            var panel = Grid(1, 2);
            panel.BackColor = PanelFill;
            panel.Margin = new Padding(0, 0, 10, 0);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var label = Caption(heading, Ink);
            if (preview == originalPreview) originalHeadingLabel = label;
            else pageHeadingLabel = label;
            label.Font = new Font("Segoe UI Semibold", 11);
            label.Padding = new Padding(11, 0, 0, 0);
            panel.Controls.Add(label, 0, 0);
            panel.Controls.Add(preview, 0, 1);
            return panel;
        }

        private static TableLayoutPanel Grid(int columns, int rows)
        {
            return new TableLayoutPanel
            {
                ColumnCount = columns, RowCount = rows, Dock = DockStyle.Fill, Margin = Padding.Empty
            };
        }

        private static Label Caption(string text, Color color)
        {
            return new Label
            {
                Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = color, Margin = Padding.Empty, AutoEllipsis = true
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (SystemInformation.HighContrast)
                return;
            try
            {
                int enabled = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private sealed class ChoiceButtons : TableLayoutPanel
        {
            private readonly EditorButton[] buttons;
            internal int SelectedIndex { get; private set; }
            internal event EventHandler Changed;

            private string labelKey;

            internal ChoiceButtons(string label, bool stacked, params string[] captions)
            {
                labelKey = label;
                AccessibleName = Strings.Get(label);
                RowCount = stacked ? captions.Length : 1;
                ColumnCount = stacked ? 1 : captions.Length;
                Dock = DockStyle.Fill;
                Margin = Padding.Empty;
                buttons = new EditorButton[captions.Length];
                for (int index = 0; index < buttons.Length; index++)
                {
                    if (stacked)
                        RowStyles.Add(new RowStyle(SizeType.Percent, 100f / buttons.Length));
                    else
                        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / buttons.Length));
                    var button = new EditorButton(captions[index], false);
                    button.AccessibleName = Strings.Get(label) + ": " + captions[index];
                    button.Dock = DockStyle.Fill;
                    button.Margin = index == 0
                        ? stacked ? new Padding(0, 0, 0, 5) : new Padding(0, 0, 4, 0)
                        : stacked ? new Padding(0, 0, 0, 5) : new Padding(4, 0, 0, 0);
                    int selected = index;
                    button.Click += delegate { SelectChoice(selected, true); };
                    buttons[index] = button;
                    Controls.Add(button, stacked ? 0 : index, stacked ? index : 0);
                }
                SelectChoice(0, false);
            }

            internal void RefreshCaptions(string label, string[] captions)
            {
                labelKey = label;
                AccessibleName = Strings.Get(label);
                for (int i = 0; i < buttons.Length && i < captions.Length; i++)
                {
                    buttons[i].Text = captions[i];
                    buttons[i].AccessibleName = Strings.Get(label) + ": " + captions[i];
                    buttons[i].Invalidate();
                }
                SelectChoice(SelectedIndex, false);
            }

            private void SelectChoice(int index, bool notify)
            {
                if (notify && SelectedIndex == index)
                    return;
                SelectedIndex = index;
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i].IsSelected = i == index;
                    buttons[i].AccessibleDescription = i == index ? Strings.Get("selected") : "";
                    buttons[i].Invalidate();
                }
                if (notify && Changed != null)
                    Changed(this, EventArgs.Empty);
            }
        }

        private sealed class EditorButton : Button
        {
            private readonly bool primary;
            private bool hovered;
            private bool pressed;
            internal bool IsSelected { get; set; }

            internal EditorButton(string text, bool primary)
            {
                this.primary = primary;
                Text = text;
                Height = 36;
                Margin = Padding.Empty;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseVisualStyleBackColor = false;
                Font = new Font("Segoe UI Semibold", 10);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 4 || Height < 4)
                    return;
                e.Graphics.Clear(Parent == null ? Canvas : Parent.BackColor);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color fill = ButtonFill;
                Color text = Ink;
                Color border = Border;
                if (!Enabled)
                {
                    fill = PanelFill;
                    text = Color.FromArgb(123, 133, 150);
                }
                else if (primary)
                {
                    fill = pressed ? Color.FromArgb(152, 149, 238) : hovered ? Color.FromArgb(193, 191, 255) : Accent;
                    text = Color.FromArgb(22, 18, 44);
                    border = fill;
                }
                else if (IsSelected)
                {
                    fill = pressed ? Color.FromArgb(51, 49, 81) : Color.FromArgb(65, 62, 106);
                    text = Color.FromArgb(226, 223, 255);
                    border = Color.FromArgb(119, 114, 185);
                }
                else if (hovered || pressed)
                {
                    fill = pressed ? Canvas : Color.FromArgb(52, 57, 70);
                    border = Color.FromArgb(98, 107, 127);
                }

                float scale = e.Graphics.DpiX / 96f;
                using (var shape = ViewShape.RoundedRectangle(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 6 * scale))
                using (var brush = new SolidBrush(fill))
                using (var line = new Pen(border))
                {
                    e.Graphics.FillPath(brush, shape);
                    e.Graphics.DrawPath(line, shape);
                }
                if (Focused && ShowFocusCues)
                {
                    using (var focus = ViewShape.RoundedRectangle(new RectangleF(3, 3, Width - 6, Height - 6), 3 * scale))
                    using (var ring = new Pen(primary ? text : Accent))
                        e.Graphics.DrawPath(ring, focus);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, Rectangle.Inflate(ClientRectangle, -4, 0), text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        }

        private sealed class ValueSlider : Control
        {
            private readonly int minimum;
            private readonly int maximum;
            private int value;
            private string labelKey;
            internal event EventHandler ValueChanged;

            internal ValueSlider(string label, int minimum, int maximum, int value)
            {
                this.minimum = minimum;
                this.maximum = maximum;
                this.value = value;
                labelKey = label;
                AccessibleName = Strings.Get(label);
                AccessibleRole = AccessibleRole.Slider;
                Dock = DockStyle.Fill;
                Margin = Padding.Empty;
                TabStop = true;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            }

            internal void RefreshLabel()
            {
                AccessibleName = Strings.Get(labelKey);
            }

            internal int Value
            {
                get { return value; }
                set
                {
                    int bounded = Math.Max(minimum, Math.Min(maximum, value));
                    if (this.value == bounded)
                        return;
                    this.value = bounded;
                    Invalidate();
                    if (IsHandleCreated)
                        AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                    if (ValueChanged != null)
                        ValueChanged(this, EventArgs.Empty);
                }
            }

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return new SliderAccessibility(this);
            }

            private sealed class SliderAccessibility : ControlAccessibleObject
            {
                private readonly ValueSlider slider;
                internal SliderAccessibility(ValueSlider slider) : base(slider) { this.slider = slider; }
                public override string Value
                {
                    get { return slider.Value.ToString(); }
                    set
                    {
                        int parsed;
                        if (int.TryParse(value, out parsed) && slider.Enabled)
                            slider.Value = parsed;
                    }
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                float scale = e.Graphics.DpiX / 96f;
                float margin = 8 * scale;
                float lineWidth = Math.Max(0, Width - 2 * margin);
                float x = margin + lineWidth * (value - minimum) / (maximum - minimum);
                float y = Height / 2f;
                float thumb = 6 * scale;
                Color active = Enabled ? Accent : Color.FromArgb(102, 111, 128);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var baseTrack = new Pen(Border, 3 * scale))
                using (var activeTrack = new Pen(active, 3 * scale))
                using (var knob = new SolidBrush(active))
                {
                    baseTrack.StartCap = baseTrack.EndCap = LineCap.Round;
                    activeTrack.StartCap = activeTrack.EndCap = LineCap.Round;
                    e.Graphics.DrawLine(baseTrack, margin, y, margin + lineWidth, y);
                    e.Graphics.DrawLine(activeTrack, margin, y, x, y);
                    e.Graphics.FillEllipse(knob, x - thumb, y - thumb, 2 * thumb, 2 * thumb);
                }
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1), Accent, PanelFill);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left)
                    return;
                Focus();
                Capture = true;
                MoveToPointer(e.X);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (Capture)
                    MoveToPointer(e.X);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button == MouseButtons.Left)
                    Capture = false;
            }

            private void MoveToPointer(int x)
            {
                using (Graphics graphics = CreateGraphics())
                {
                    float margin = 8 * graphics.DpiX / 96f;
                    float ratio = (x - margin) / Math.Max(1, Width - 2 * margin);
                    Value = minimum + (int)Math.Round(ratio * (maximum - minimum));
                }
            }

            protected override bool IsInputKey(Keys keyData)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Left:
                    case Keys.Right:
                    case Keys.Up:
                    case Keys.Down:
                    case Keys.Home:
                    case Keys.End:
                    case Keys.PageUp:
                    case Keys.PageDown:
                        return true;
                    default:
                        return base.IsInputKey(keyData);
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                int jump = Math.Max(1, (maximum - minimum) / 10);
                switch (e.KeyCode)
                {
                    case Keys.Left:
                    case Keys.Down:
                        Value--;
                        break;
                    case Keys.Right:
                    case Keys.Up:
                        Value++;
                        break;
                    case Keys.Home:
                        Value = minimum;
                        break;
                    case Keys.End:
                        Value = maximum;
                        break;
                    case Keys.PageUp:
                        Value += jump;
                        break;
                    case Keys.PageDown:
                        Value -= jump;
                        break;
                    default:
                        return;
                }
                e.Handled = true;
            }

            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        }

        private void EnableFileDrop(Control target)
        {
            target.AllowDrop = true;
            target.DragEnter += delegate(object sender, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            target.DragDrop += delegate(object sender, DragEventArgs e)
            {
                var paths = e.Data == null ? null : e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0)
                    LoadImage(paths[0]);
            };
        }

        private void Browse()
        {
            using (var picker = new OpenFileDialog
            {
                Title = Strings.Get("open_title"), Filter = Strings.Get("open_filter"),
                RestoreDirectory = true
            })
            {
                if (picker.ShowDialog(this) == DialogResult.OK)
                    LoadImage(picker.FileName);
            }
        }

        private void LoadImage(string path)
        {
            try
            {
                ShowSource(ImageInput.Open(path), Path.GetFileNameWithoutExtension(path));
            }
            catch (Exception error)
            {
                ShowError(Strings.Get("err_open"), error);
            }
        }

        private void PasteImage()
        {
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    LoadImage(Clipboard.GetFileDropList()[0]);
                    return;
                }
                Bitmap next = ImageInput.FromClipboard();
                if (next == null)
                {
                    SetStatus("clipboard_empty");
                    return;
                }
                ShowSource(next, Strings.Get("pasted_name"));
            }
            catch (Exception error)
            {
                ShowError(Strings.Get("err_paste"), error);
            }
        }

        private void ShowSource(Bitmap next, string name)
        {
            try
            {
                alreadyLineArt = ImageInput.IsLineArt(next);
            }
            catch
            {
                next.Dispose();
                throw;
            }
            originalPreview.Display(next, false);
            if (original != null)
                original.Dispose();
            original = next;
            sourceRevision++;
            filename = name;
            ReplaceColoring(null);
            mode.Enabled = !alreadyLineArt;
            detail.Enabled = !alreadyLineArt;
            thickness.Enabled = true;
            QueueConversion();
        }

        private void QueueConversion()
        {
            if (original == null || closing)
                return;
            if (conversion != null)
                conversion.Cancel();
            SetReady(false);
            SetStatus(!alreadyLineArt && hasNeural && mode.SelectedIndex == 0 ? "building_neural" : "building");
            debounce.Stop();
            debounce.Start();
        }

        private async void ConvertPreview()
        {
            debounce.Stop();
            var job = new CancellationTokenSource();
            conversion = job;
            try
            {
                var copy = (Bitmap)original.Clone();
                int level = detail.Value;
                int weight = thickness.Value;
                int revision = sourceRevision;
                bool useNeural = hasNeural && mode.SelectedIndex == 0;
                bool useSoftShadows = mode.SelectedIndex == (hasNeural ? 1 : 0);
                bool preserveLines = alreadyLineArt;
                Bitmap processed = await Task.Run(delegate
                {
                    using (copy)
                    {
                        Bitmap result;
                        if (preserveLines)
                            result = (Bitmap)copy.Clone();
                        else if (useNeural)
                            result = neural.Convert(copy, revision, level, job.Token);
                        else if (useSoftShadows)
                            result = PaintedContours.Convert(copy, level, job.Token);
                        else
                            result = ContourProcessor.Convert(copy, level, job.Token);
                        try
                        {
                            StrokeWeight.Apply(result, weight, job.Token);
                            return result;
                        }
                        catch
                        {
                            result.Dispose();
                            throw;
                        }
                    }
                });
                if (closing || job.IsCancellationRequested)
                {
                    processed.Dispose();
                    return;
                }
                ReplaceColoring(processed);
                SetStatus("ready");
                SetReady(true);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                if (!closing && !job.IsCancellationRequested)
                {
                    SetStatus("failed");
                    ShowError(Strings.Get("err_build"), error);
                }
            }
            finally
            {
                if (conversion == job)
                    conversion = null;
                job.Dispose();
            }
        }

        private void ReplaceColoring(Bitmap replacement)
        {
            pagePreview.Display(replacement, Landscape);
            if (coloring != null)
                coloring.Dispose();
            coloring = replacement;
        }

        private void SetReady(bool ready)
        {
            print.Enabled = ready;
            save.Enabled = ready;
        }

        private void SaveArtwork()
        {
            using (var picker = new SaveFileDialog
            {
                Title = Strings.Get("save_title"),
                Filter = Strings.Get("save_filter"), DefaultExt = "pdf",
                FileName = filename + "-A4", RestoreDirectory = true
            })
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    if (picker.FilterIndex == 2)
                        A4Png.Save(coloring, picker.FileName, Landscape);
                    else
                        A4Pdf.Save(coloring, picker.FileName, Landscape);
                    SetStatus("saved", Path.GetFileName(picker.FileName));
                }
                catch (Exception error)
                {
                    ShowError(Strings.Get("err_save"), error);
                }
            }
        }

        private void PrintColoring()
        {
            try
            {
                A4Printing.ShowAndPrint(this, coloring, filename, Landscape);
            }
            catch (Exception error)
            {
                ShowError(Strings.Get("err_print"), error);
            }
        }

        private void ShowError(string description, Exception error)
        {
            MessageBox.Show(this, description + Environment.NewLine + Environment.NewLine + error.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys == (Keys.Control | Keys.O))
                Browse();
            else if (keys == (Keys.Control | Keys.S) && save.Enabled)
                SaveArtwork();
            else if (keys == (Keys.Control | Keys.V))
                PasteImage();
            else if (keys == (Keys.Control | Keys.P) && print.Enabled)
                PrintColoring();
            else
                return base.ProcessCmdKey(ref message, keys);
            return true;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closing = true;
            debounce.Dispose();
            if (conversion != null)
                conversion.Cancel();
            if (original != null)
                original.Dispose();
            if (coloring != null)
                coloring.Dispose();
            base.OnFormClosed(e);
        }
    }
}
