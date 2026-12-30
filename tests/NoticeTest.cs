using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static class NoticeTest
{
    const string Slogan = "보안상의 이유로 정상 출력되었습니다.";
    static readonly string Output = AppDomain.CurrentDomain.BaseDirectory;

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static T Find<T>(Form form, string name) where T : Control
    {
        var matches = form.Controls.Find(name, true);
        Check(matches.Length == 1 && matches[0] is T, "Missing or duplicate " + name);
        return (T)matches[0];
    }

    static IEnumerable<Control> Tree(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (var item in Tree(child)) yield return item;
    }

    static string Inspect(PrintNotice form, string stage, bool saved = false)
    {
        Application.DoEvents();
        Check(form.Visible && Application.OpenForms.Count == 1 && Application.OpenForms[0] == form,
              stage + " expected a single visible notice");
        Check(Screen.FromControl(form).WorkingArea.Contains(form.Bounds), stage + " outside work area");
        var heading = Find<Label>(form, "heading");
        var detail = Find<Label>(form, "detail");
        Check(heading.Visible && heading.Text.Trim().Length > 0, stage + " empty heading");
        foreach (var name in new[] { "openFile", "openFolder", "dismiss" })
        {
            var button = Find<Button>(form, name);
            Check(button.Visible == (saved || name == "dismiss") && (!button.Visible || button.Enabled),
                  stage + " unexpected button state " + name);
        }
        var visible = Tree(form).Where(c => c.Visible).ToArray();
        Check(visible.OfType<Button>().Count() == (saved ? 3 : 1), stage + " extra buttons");
        foreach (var control in visible)
            Check(!control.Text.Contains("Private") && !control.Text.Contains("\\") &&
                  !control.Text.Contains(".pdf"), stage + " exposed job or path");
        string text = heading.Text + " " + (detail.Visible ? detail.Text : "");
        Check(text.Contains(Slogan) == saved, stage + " wrong completion message");
        Check(text.Contains("3.2 MB") == (stage == "receiving"), stage + " wrong progress");
        using (var bitmap = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
            bitmap.Save(Path.Combine(Output, stage + ".png"), ImageFormat.Png);
        }
        return text;
    }

    static void Run(string dir)
    {
        string first = Path.Combine(dir, "PrivateFirst.pdf");
        string second = Path.Combine(dir, "PrivateFolder", "PrivateSecond.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(second));
        File.WriteAllBytes(first, new byte[0]);
        File.WriteAllBytes(second, new byte[0]);
        var calls = new List<string>();
        using (var form = new PrintNotice(p => calls.Add("file " + p), p => calls.Add("folder " + p)))
        {
            bool activated = false;
            form.Activated += delegate { activated = true; };
            const string job = "PrivateJob1";
            form.Receiving(job, 1);
            Inspect(form, "start");
            form.Receiving(job, 3200000);
            Inspect(form, "receiving");
            form.Converting(job);
            string converting = Inspect(form, "converting");
            Check(converting.Contains("변환"), "Missing conversion status");
            form.Saved(job, first);
            Inspect(form, "saved", true);
            Find<Button>(form, "openFile").PerformClick();
            Check(calls.SequenceEqual(new[] { "file " + first }), "Wrong file callback");
            form.Saved("PrivateJob2", second);
            Inspect(form, "saved-next", true);
            Find<Button>(form, "openFolder").PerformClick();
            Check(calls.SequenceEqual(new[] { "file " + first, "folder " + Path.GetDirectoryName(second) }),
                  "Wrong folder callback");

            const string hidden = "PrivateJob3";
            form.Receiving(hidden, 100);
            Inspect(form, "restart");
            Find<Button>(form, "dismiss").PerformClick();
            Check(!form.Visible, "Dismiss failed");
            form.Receiving(hidden, 200);
            Check(!form.Visible, "Progress reopened dismissed job");
            form.Converting(hidden);
            Check(!form.Visible, "Conversion reopened dismissed job");
            form.Saved(hidden, first);
            Check(!form.Visible, "Completion reopened dismissed job");
            form.Receiving("PrivateJob4", 10);
            Inspect(form, "new-job");
            form.Failed("PrivateJob4", "PDF 변환 실패");
            string error = Inspect(form, "error");
            Check(error.Contains("실패") || error.Contains("오류"), "Missing error status");
            Check(!activated && calls.Count == 2, "Unexpected activation or callback");
        }
    }

    [STAThread]
    public static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string dir = Path.Combine(Output, "PrivateData-" + Guid.NewGuid().ToString("N"));
        try
        {
            Run(dir);
            Console.WriteLine("Notice checks passed. Renders in " + Output);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
