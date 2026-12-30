using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal static class Documents
{
    internal const string Receiver = "pid-receiver.exe";
    const string Gs = @"gs\bin\gswin64c.exe";
    const string DownloadedQpdf = @"qpdf\qpdf-12.4.4-msvc64\bin\qpdf.exe";
    static readonly string Qpdf = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DownloadedQpdf))
        ? DownloadedQpdf : @"qpdf\bin\qpdf.exe";
    internal const string Header = "%!PS-Adobe-3.0\r\n", Trailer = "%%EOF\r\n\x04";
    internal static readonly ManualResetEvent Stop = new ManualResetEvent(false);

    internal static string Private(string path)
    {
        SecurityIdentifier user;
        using (var identity = WindowsIdentity.GetCurrent()) user = identity.User;
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
        Directory.CreateDirectory(path, acl);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException();
        acl = Directory.GetAccessControl(path);
        var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier));
        if (!acl.AreAccessRulesProtected || rules.Count != 1 ||
            !rules[0].IdentityReference.Equals(user) ||
            ((FileSystemAccessRule)rules[0]).AccessControlType != AccessControlType.Allow ||
            rules[0].InheritanceFlags != (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit))
            throw new UnauthorizedAccessException();
        return path;
    }

    internal static byte[] Prepare(byte[] data, out int pages)
    {
        // ASCII decoding preserves byte offsets. Only the header is edited.
        string text = Encoding.ASCII.GetString(data);
        int end = text.IndexOf("%%EndComments", StringComparison.Ordinal);
        if (!text.StartsWith(Header, StringComparison.Ordinal) ||
            text.LastIndexOf(Header, StringComparison.Ordinal) != 0 ||
            !text.EndsWith(Trailer, StringComparison.Ordinal) ||
            text.IndexOf(Trailer, StringComparison.Ordinal) != text.Length - Trailer.Length ||
            end < 0 || end > 65536) throw new InvalidDataException();
        pages = Regex.Matches(text, @"(?m)^%%Page: ").Count;
        var counts = Regex.Matches(text, @"(?m)^%%Pages: ([0-9]+)\r?$");
        if (pages == 0 || counts.Count == 0) throw new InvalidDataException();
        foreach (Match m in counts)
        {
            int value;
            if (!Int32.TryParse(m.Groups[1].Value, out value) || value != pages)
                throw new InvalidDataException();
        }
        var remove = Regex.Matches(text.Substring(0, end), @"(?m)^%%(?:For|Title|Creator):[^\n]*\n");
        int offset = 0, size = 0;
        foreach (Match line in remove)
        {
            Buffer.BlockCopy(data, offset, data, size, line.Index - offset);
            size += line.Index - offset;
            offset = line.Index + line.Length;
        }
        Buffer.BlockCopy(data, offset, data, size, data.Length - offset - 1);
        Array.Resize(ref data, size + data.Length - offset - 1);
        return data;
    }

    internal static Process Start(string dir, string exe, string args, bool input)
    {
        var info = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, exe), args);
        info.WorkingDirectory = dir;
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.RedirectStandardInput = input;
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.EnvironmentVariables["TEMP"] = info.EnvironmentVariables["TMP"] = dir;
        info.EnvironmentVariables.Remove("GS_OPTIONS");
        info.EnvironmentVariables.Remove("GS_LIB");
        var p = Process.Start(info);
        p.BeginErrorReadLine();
        return p;
    }

    internal static void Close(Process p)
    {
        if (!p.HasExited)
        {
            try { p.Kill(); } catch (InvalidOperationException) { }
            p.WaitForExit(3000);
        }
    }

    static string Run(string dir, string exe, string args, byte[] data = null)
    {
        using (var p = Start(dir, exe, args, data != null))
        try
        {
            var output = new MemoryStream();
            var drain = p.StandardOutput.BaseStream.CopyToAsync(
                args.StartsWith("--show-npages") ? output : Stream.Null);
            var timer = Stopwatch.StartNew();
            var write = data == null ? null : System.Threading.Tasks.Task.Run(delegate {
                using (var stream = p.StandardInput.BaseStream) stream.Write(data, 0, data.Length);
            });
            while (!p.WaitForExit(100))
                if (Stop.WaitOne(0) || timer.Elapsed.TotalSeconds > (exe == Gs ? 120 : 30))
                    throw new TimeoutException();
            if (p.ExitCode != 0 || !drain.Wait(3000) || (write != null && !write.Wait(3000)))
                throw new InvalidDataException();
            return Encoding.ASCII.GetString(output.ToArray()).Trim();
        }
        finally { Close(p); }
    }

    internal static void Publish(string dir, string destination)
    {
        int pages;
        byte[] data = Prepare(File.ReadAllBytes(Path.Combine(dir, "job.ps")), out pages);
        Run(dir, Gs, "-q -dSAFER -dBATCH -dNOPAUSE -sDEVICE=pdfwrite -sOutputFile=document.pdf -f -", data);
        Run(dir, Qpdf, "--check document.pdf");
        if (Run(dir, Qpdf, "--show-npages document.pdf") != pages.ToString())
            throw new InvalidDataException();
        File.Move(Path.Combine(dir, "document.pdf"), destination);
    }

    internal static void VerifyReceiver(string dir)
    {
        Run(dir, Receiver, "verify job.ps job.ps");
    }
}
