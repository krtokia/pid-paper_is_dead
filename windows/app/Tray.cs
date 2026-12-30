using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class Tray : ApplicationContext
{
    const string Waiting = "프린터 연결 및 대기열 확인 중";
    readonly NotifyIcon icon;
    readonly ToolStripItem status;
    readonly Thread worker;
    readonly SynchronizationContext ui;
    readonly bool once;
    int result = 1;

    static string Output()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (String.IsNullOrEmpty(root)) throw new DirectoryNotFoundException();
        return Documents.Private(Path.Combine(root, "PID-2350"));
    }

    Tray(bool oneJob)
    {
        once = oneJob;
        var menu = new ContextMenuStrip();
        status = menu.Items.Add(Waiting);
        status.Enabled = false;
        menu.Items.Add("PDF 폴더 열기", null, Open);
        menu.Items.Add("종료", null, delegate { ExitThread(); });
        icon = new NotifyIcon { Icon = SystemIcons.Application, ContextMenuStrip = menu,
            Text = "PID-2350 · " + Waiting, Visible = true };
        icon.DoubleClick += Open;
        ui = new WindowsFormsSynchronizationContext();
        worker = new Thread(Loop) { IsBackground = true };
        worker.Start();
    }

    void Open(object sender, EventArgs e)
    {
        try { Process.Start("explorer.exe", "\"" + Output() + "\""); }
        catch { MessageBox.Show("개인 PDF 폴더 권한을 확인하세요.", "PID-2350"); }
    }

    protected override void ExitThreadCore()
    {
        Documents.Stop.Set();
        worker.Join(5000);
        icon.Visible = false;
        icon.ContextMenuStrip.Dispose();
        icon.Dispose();
        base.ExitThreadCore();
    }

    void State(string label, string notice = null)
    {
        if (Documents.Stop.WaitOne(0)) return;
        ui.Post(delegate {
            if (Documents.Stop.WaitOne(0)) return;
            status.Text = label;
            icon.Text = "PID-2350 · " + label;
            if (notice != null) icon.ShowBalloonTip(5000, "PID-2350", notice, ToolTipIcon.Info);
        }, null);
    }

    void Loop()
    {
        while (!Documents.Stop.WaitOne(0))
        {
            try
            {
                string port = Device.Detect();
                if (port == null) {
                    State(Waiting);
                    if (once) { ui.Post(delegate { ExitThread(); }, null); return; }
                }
                else
                {
                    string root = Output();
                    string id = Guid.NewGuid().ToString("N");
                    string dir = Directory.CreateDirectory(Path.Combine(root, "work-" + id)).FullName;
                    try
                    {
                        if (Capture(dir, port))
                        {
                            State("PDF 검증 중");
                            try
                            {
                                Documents.Publish(dir, Path.Combine(root,
                                    "PID-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + id + ".pdf"));
                            }
                            catch
                            {
                                State("저장 실패", "PDF 검증 또는 저장에 실패했습니다. 한 건씩 다시 인쇄하세요.");
                                throw;
                            }
                            State("저장 완료", "보안상의 이유로 정상 출력되었습니다.");
                            result = 0;
                        }
                    }
                    finally { Directory.Delete(dir, true); }
                    if (once) { ui.Post(delegate { ExitThread(); }, null); return; }
                    continue;
                }
            }
            catch (Exception)
            {
                State("수신 오류 · 연결 및 폴더 권한 확인");
                if (once) { ui.Post(delegate { ExitThread(); }, null); return; }
            }
            Documents.Stop.WaitOne(3000);
        }
    }

    bool Capture(string dir, string port)
    {
        bool started = false;
        using (var p = Documents.Start(dir, Documents.Receiver, "capture " + port + " job.ps manual", true))
        try
        {
            var ready = p.StandardOutput.ReadLineAsync();
            if (!ready.Wait(5000) || ready.Result != "READY") throw new IOException();
            State("수신 준비 완료 · 한 번에 한 건씩 인쇄");
            var elapsed = Stopwatch.StartNew();
            string part = Path.Combine(dir, "job.ps.part");
            while (!Documents.Stop.WaitOne(250))
            {
                if (p.HasExited)
                {
                    if (!started && elapsed.Elapsed.TotalSeconds >= 89) return false;
                    throw new IOException();
                }
                if (elapsed.Elapsed.TotalMinutes >= 10) throw new TimeoutException();
                bool complete;
                using (var file = File.Open(part, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (file.Length == 0) continue;
                    if (!started) State("문서 수신 중");
                    started = true;
                    var tail = new byte[Documents.Trailer.Length];
                    if (file.Length < tail.Length) continue;
                    file.Seek(-tail.Length, SeekOrigin.End);
                    complete = file.Read(tail, 0, tail.Length) == tail.Length &&
                        Encoding.ASCII.GetString(tail) == Documents.Trailer;
                }
                if (!complete || Device.Detect() != port) continue;
                p.StandardInput.WriteLine();
                if (!p.WaitForExit(6000) || p.ExitCode != 0) throw new IOException();
                return true;
            }
            return false;
        }
        catch
        {
            if (started)
                State("저장 실패", "한 건씩 인쇄하세요. 연결과 대기열을 확인하세요.");
            throw;
        }
        finally { Documents.Close(p); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool once = args.Length == 1 && args[0] == "--once";
        if (args.Length != 0 && !once)
            return args.Length == 1 && args[0] == "--self-test" ? SelfTest.Run() : 2;
        bool first;
        using (var mutex = new Mutex(true, @"Local\PID-2350.Receiver", out first))
        {
            if (!first) return once ? 3 : 0;
            Application.EnableVisualStyles();
            using (var tray = new Tray(once)) {
                Application.Run(tray);
                if (once) return tray.result;
            }
            GC.KeepAlive(mutex);
        }
        return 0;
    }
}
