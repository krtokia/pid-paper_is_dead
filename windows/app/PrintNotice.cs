using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

// One UI-thread window per tray process. Do not expose document names in its text.
internal sealed class PrintNotice : Form
{
    readonly Action<string> openFile, openFolder;
    readonly Label brand, heading, detail;
    readonly Button dismiss, file, folder;
    readonly Timer timer = new Timer { Interval = 50 };
    readonly Font normal, bold, title;
    readonly int width, top, line, margin;
    readonly float scale;
    static readonly Color Ink = Color.FromArgb(28, 38, 53);
    static readonly Color Blue = Color.FromArgb(29, 91, 182);
    static readonly Color Green = Color.FromArgb(10, 111, 82);
    static readonly Color Red = Color.FromArgb(176, 43, 56);
    string job, pdf, amount;
    Color accent;
    bool hidden, busy;
    int ticks;

    internal PrintNotice(Action<string> openFile, Action<string> openFolder)
    {
        this.openFile = openFile;
        this.openFolder = openFolder;
        Text = "PID-2350";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.White;
        DoubleBuffered = true;
        TopMost = true;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;
        margin = Unit(18);
        top = Unit(50);
        line = Unit(26);
        width = Unit(392);
        normal = new Font("Malgun Gothic", 9.5f);
        bold = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);
        title = new Font("Malgun Gothic", 11f, FontStyle.Bold);
        brand = LabelFor("brand", bold, Ink);
        brand.Text = "PID-2350";
        heading = LabelFor("heading", title, Ink);
        detail = LabelFor("detail", normal, Color.FromArgb(79, 92, 109));
        dismiss = ButtonFor("dismiss", "×", false);
        dismiss.AccessibleName = "알림 닫기";
        dismiss.FlatAppearance.BorderSize = 0;
        dismiss.Click += delegate { Dismiss(); };
        file = ButtonFor("openFile", "파일 열기", true);
        folder = ButtonFor("openFolder", "폴더 열기", false);
        file.Click += delegate { Open(false); };
        folder.Click += delegate { Open(true); };
        timer.Tick += Tick;
    }

    int Unit(int n) { return (int)Math.Round(n * scale); }

    Label LabelFor(string name, Font font, Color color)
    {
        var label = new Label { Name = name, Font = font, ForeColor = color,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        Controls.Add(label);
        return label;
    }

    Button ButtonFor(string name, string text, bool primary)
    {
        var b = new Button { Name = name, Text = text, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Blue : Color.White, ForeColor = primary ? Color.White : Ink,
            Font = bold, Cursor = Cursors.Hand, TabStop = false, UseMnemonic = false };
        b.FlatAppearance.BorderColor = primary ? Blue : Color.FromArgb(202, 211, 221);
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(20, 73, 148) : Color.FromArgb(239, 244, 250);
        Controls.Add(b);
        return b;
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return cp;
        }
    }

    void Dismiss()
    {
        hidden = true;
        timer.Stop();
        Hide();
        pdf = null;
    }

    void Open(bool directory)
    {
        if (pdf == null) return;
        try {
            if (directory) openFolder(Path.GetDirectoryName(pdf));
            else openFile(pdf);
            Dismiss();
        }
        catch {
            Present("PDF는 저장됐지만 열 수 없습니다.",
                "파일 위치와 기본 PDF 앱을 확인하세요.", Red, false, null);
        }
    }

    bool SelectJob(string id)
    {
        if (job != id) {
            job = id;
            hidden = false;
            amount = null;
            pdf = null;
        }
        return !hidden;
    }

    static string SizeText(long bytes)
    {
        if (bytes < 1000) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        bool mb = bytes >= 1000000;
        return (bytes / (mb ? 1000000.0 : 1000.0)).ToString("0.0", CultureInfo.InvariantCulture)
            + (mb ? " MB" : " KB");
    }

    internal void Receiving(string id, long bytes)
    {
        if (bytes <= 0 || !SelectJob(id)) return;
        string next = SizeText(bytes);
        if (amount == next) return;
        bool first = amount == null;
        amount = next;
        if (first) Present("인쇄 데이터 수신 중", amount, Blue, true, null);
        else detail.Text = amount;
    }

    internal void Converting(string id)
    {
        if (SelectJob(id)) Present("PDF 변환 중", "수신 완료", Blue, true, null);
    }

    internal void Saved(string id, string path)
    {
        if (SelectJob(id))
            Present("보안상의 이유로 정상 출력되었습니다.", "", Green, false, path);
    }

    internal void Failed(string id, string reason)
    {
        if (SelectJob(id)) Present("인쇄 작업을 저장하지 못했습니다.", reason, Red, false, null);
    }

    void Present(string text, string info, Color color, bool progress, string path)
    {
        timer.Stop();
        ticks = 0;
        accent = color;
        busy = progress;
        pdf = path;
        bool saved = path != null;
        Rectangle area = Visible ? Screen.FromControl(this).WorkingArea : Screen.FromPoint(Cursor.Position).WorkingArea;
        int w = Math.Min(width, area.Width - Unit(24));
        int h = top + line + Unit(saved ? 65 : busy ? 36 : 60);
        int inner = w - 2 * margin;
        SuspendLayout();
        Bounds = new Rectangle(area.Right - w - Unit(12), area.Bottom - h - Unit(12), w, h);
        brand.SetBounds(margin + Unit(33), Unit(11), inner - Unit(60), line);
        dismiss.SetBounds(w - Unit(43), Unit(8), Unit(32), Unit(32));
        heading.Text = text;
        heading.SetBounds(margin, top, inner - (busy ? Unit(103) : 0), line);
        detail.TextAlign = busy ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        detail.Text = info;
        detail.Visible = !saved;
        if (busy) detail.SetBounds(w - margin - Unit(103), top, Unit(103), line);
        else detail.SetBounds(margin, top + line, inner, Unit(43));
        int half = (inner - Unit(10)) / 2;
        file.SetBounds(margin, top + line + Unit(12), half, Unit(35));
        folder.SetBounds(w - margin - half, top + line + Unit(12), half, Unit(35));
        file.Visible = folder.Visible = saved;
        ResumeLayout(false);
        if (!Visible) Show();
        Invalidate();
        timer.Start();
    }

    Rectangle Track { get { return new Rectangle(margin, top + line + Unit(12),
        ClientSize.Width - 2 * margin, Unit(4)); } }

    void Tick(object sender, EventArgs e)
    {
        if (busy) {
            ticks = (ticks + 1) % 48;
            Invalidate(Track);
        } else if (Bounds.Contains(Cursor.Position)) ticks = 0;
        else if (++ticks >= 220) Dismiss();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        using (var border = new Pen(Color.FromArgb(193, 205, 218)))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        using (var fill = new SolidBrush(accent)) {
            if (busy) {
                var r = Track;
                using (var bg = new SolidBrush(Color.FromArgb(224, 234, 247))) g.FillRectangle(bg, r);
                int span = r.Width / 4;
                int x = (int)((r.Width - span) * (1 - Math.Cos(ticks * Math.PI / 24)) / 2);
                g.FillRectangle(fill, r.X + x, r.Y, span, r.Height);
            }
            if (e.ClipRectangle.Top > top) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(margin, Unit(12));
            g.ScaleTransform(scale, scale);
            g.FillEllipse(fill, 0, 0, 24, 24);
            using (var pen = new Pen(Color.White, 1.7f)) {
                if (pdf != null) g.DrawLines(pen, new[] {new Point(6,12), new Point(10,16), new Point(18,8)});
                else if (busy) {
                    g.DrawLine(pen, 12, 5, 12, 14);
                    g.DrawLines(pen, new[] {new Point(8,10), new Point(12,14), new Point(16,10)});
                    g.DrawLine(pen, 7, 18, 17, 18);
                } else {
                    g.DrawLine(pen, 12, 5, 12, 14);
                    g.DrawLine(pen, 12, 16, 12, 18);
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            timer.Dispose();
            normal.Dispose();
            bold.Dispose();
            title.Dispose();
        }
        base.Dispose(disposing);
    }
}
