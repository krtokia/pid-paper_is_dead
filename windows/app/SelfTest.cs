using System;
using System.IO;
using System.Text;

internal static class SelfTest
{
    const string Job = Documents.Header + "%%Title: test\r\n%%For: user\r\n%%Creator: app\r\n" +
        "%%Pages: 1\r\n%%EndComments\r\n%%Page: 1 1\r\nshowpage\r\n" + Documents.Trailer;

    static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException();
    }

    static void Reject(string text)
    {
        int pages;
        try { Documents.Prepare(Encoding.ASCII.GetBytes(text), out pages); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException();
    }

    internal static int Run()
    {
        int step = 10;
        try
        {
            const string usb = @"USB\VID_CAFE&PID_4019";
            var ids = new[] { usb + @"\1", usb + @"&MI_00\2", usb + @"&MI_02\3",
                @"USBPRINT\PAPER_IS_DEADPID-2350\4", usb + @"&MI_03\5", @"USB\OTHER\6" };
            Func<string,string> port = id => id == ids[1] ? "COM19" : "USB007";
            Require(Device.Match(ids, ids[2], "USB007", port) == "COM19");
            Require(Device.Match(ids, ids[2], "USB008", port) == null);
            Require(Device.Match(ids, ids[5], "USB007", port) == null);
            ids[5] = usb + @"&MI_00\7";
            Require(Device.Match(ids, ids[2], "USB007", port) == null);

            step = 11;
            Reject(Job + Job);
            Reject(Job.TrimEnd('\x04'));
            Reject(Job.Replace("Pages: 1", "Pages: 2"));
            int pages;
            var clean = Documents.Prepare(Encoding.ASCII.GetBytes(Job), out pages);
            Require(pages == 1 && Encoding.ASCII.GetString(clean) == Documents.Header +
                Job.Substring(Job.IndexOf("%%Pages:", StringComparison.Ordinal)).TrimEnd('\x04'));

            step = 12;
            string root = Documents.Private(Path.Combine(Path.GetTempPath(), "PID-" + Guid.NewGuid().ToString("N")));
            try
            {
                string ps = Path.Combine(root, "job.ps");
                File.WriteAllBytes(ps, Encoding.ASCII.GetBytes(Job));
                step = 13;
                Documents.VerifyReceiver(root);
                step = 14;
                string dest = Path.Combine(root, "one.pdf");
                Documents.Publish(root, dest);
                step = 15;
                File.WriteAllBytes(ps, Encoding.ASCII.GetBytes(Job.Replace("Pages: 1", "Pages: 2")
                    .Replace("showpage", "showpage\r\n%%Page: 2 2\r\nshowpage")));
                Documents.Publish(root, Path.Combine(root, "two.pdf"));
                step = 16;
                long length = new FileInfo(dest).Length;
                try { Documents.Publish(root, dest); return 16; }
                catch (IOException) { Require(File.Exists(Path.Combine(root, "document.pdf")) &&
                    length > 0 && new FileInfo(dest).Length == length); }
                step = 17;
            }
            finally { Directory.Delete(root, true); }
            return 0;
        }
        catch { return step; }
    }
}
