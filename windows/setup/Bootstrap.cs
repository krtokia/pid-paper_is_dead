using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("PID-2350 Setup")]
[assembly: AssemblyProduct("PID-2350")]
[assembly: AssemblyVersion("0.2.1.0")]

#if !GITHUB_RELEASE
internal static class Trust
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct FileInfoW
    {
        public uint size;
        [MarshalAs(UnmanagedType.LPWStr)] public string path;
        public IntPtr handle, knownSubject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData
    {
        public uint size;
        public IntPtr policy, client;
        public uint ui, revocation, choice;
        public IntPtr file;
        public uint action;
        public IntPtr state, url;
        public uint flags, context;
        public IntPtr settings;
    }

    [DllImport("wintrust.dll", ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    internal static bool Verify(string path, string fingerprint)
    {
        // Only local, pinned EXE files with a Windows-trusted Authenticode signature.
        if (fingerprint.Length != 64) return false;
        Guid policy = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        var file = new FileInfoW { size=(uint)Marshal.SizeOf(typeof(FileInfoW)), path=path };
        var data = new TrustData {
            size=(uint)Marshal.SizeOf(typeof(TrustData)), ui=2, revocation=1,
            choice=1, action=1, flags=0x80 | 0x2000
        };
        data.file=Marshal.AllocHGlobal((int)file.size);
        Marshal.StructureToPtr(file, data.file, false);
        try {
            if (WinVerifyTrust(new IntPtr(-1), ref policy, ref data) != 0) return false;
            using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))
            using (var sha = SHA256.Create()) {
                var digest=BitConverter.ToString(sha.ComputeHash(cert.RawData)).Replace("-","");
                return String.Equals(digest,fingerprint,StringComparison.OrdinalIgnoreCase);
            }
        } finally {
            data.action=2;
            WinVerifyTrust(new IntPtr(-1), ref policy, ref data);
            Marshal.DestroyStructure(data.file, typeof(FileInfoW));
            Marshal.FreeHGlobal(data.file);
        }
    }
}
#endif

internal static class Setup
{
    const string Title="PID-2350  |  Paper Is Dead";
    static bool Valid(string url, string pin) {
#if GITHUB_RELEASE
        if (url!="https://github.com/krtokia/pid-paper_is_dead/releases/") return false;
        using (var key=CngKey.Import(Convert.FromBase64String(pin),CngKeyBlobFormat.GenericPublicBlob))
        using (var rsa=new RSACng(key)) return rsa.KeySize==3072;
#else
        Uri endpoint;
        return Uri.TryCreate(url,UriKind.Absolute,out endpoint) && endpoint.Scheme=="https"
            && !String.IsNullOrEmpty(endpoint.Host) && endpoint.UserInfo=="" && endpoint.Fragment==""
            && endpoint.Query=="" && endpoint.AbsolutePath.EndsWith("/PID-2350-Setup.exe",StringComparison.Ordinal)
            && System.Text.RegularExpressions.Regex.IsMatch(pin,@"\A[0-9A-Fa-f]{64}\z");
#endif
    }
#if !GITHUB_RELEASE
    static void Download(string path) {
        const int max=256*1024*1024;
        var request=(HttpWebRequest)WebRequest.Create(Release.Url);
        request.AllowAutoRedirect=false;
        request.Timeout=30000;
        request.ReadWriteTimeout=30000;
        request.UserAgent="PID-2350-Setup/0.1";
        using (var response=(HttpWebResponse)request.GetResponse()) {
            if (response.StatusCode!=HttpStatusCode.OK || response.ContentLength<=0 || response.ContentLength>max)
                throw new InvalidDataException();
            using (var input=response.GetResponseStream())
            using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                byte[] buffer=new byte[65536];
                int n;
                while ((n=input.Read(buffer,0,buffer.Length))>0) {
                    if (output.Length+n>response.ContentLength) throw new InvalidDataException();
                    output.Write(buffer,0,n);
                }
                if (output.Length!=response.ContentLength) throw new EndOfStreamException();
            }
        }
    }
#endif
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true, ExactSpelling=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(
        string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    static void MarkInternet(string path) {
        // .NET Framework path validation rejects NTFS streams. Require a successful
        // Internet-zone mark and read it back before offering to open the installer.
        using (var handle=CreateFileW(path+":Zone.Identifier",0xC0000000,0,IntPtr.Zero,2,0,IntPtr.Zero)) {
            if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            using (var stream=new FileStream(handle,FileAccess.ReadWrite)) {
                byte[] mark=System.Text.Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                stream.Write(mark,0,mark.Length);
                stream.Flush(true);
                stream.Position=0;
                foreach (byte b in mark)
                    if (stream.ReadByte()!=b) throw new IOException("Internet zone check failed");
            }
        }
    }

    static void Install(bool verifyOnly) {
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                "PID-2350-Setup-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"PID-2350-Setup.exe");
        try {
#if GITHUB_RELEASE
            var manifest=GitHubRelease.Load();
            manifest.Download(path);
#else
            Download(path);
#endif
            // Preserve Internet zone and let the Windows shell apply its normal protections.
            MarkInternet(path);
            using (var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
#if GITHUB_RELEASE
                manifest.Verify(locked);
                string prompt="PID-2350 "+manifest.Version+" 배포 서명과 파일을 확인했습니다.\nWindows 게시자 인증은 별도입니다.\n설치 마법사를 열까요?";
#else
                if (!Trust.Verify(path,Release.Pin)) throw new CryptographicException();
                string prompt="설치 파일의 서명과 게시자를 확인했습니다.\n설치 마법사를 열까요?";
#endif
                if (verifyOnly) return;
                if (MessageBox.Show(prompt,
                    Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
                using (var proc=Process.Start(new ProcessStartInfo(path){UseShellExecute=true, WorkingDirectory=dir})) {
                    if (proc==null) throw new IOException();
                    proc.WaitForExit();
                }
            }
        } finally {
            try { File.Delete(path); Directory.Delete(dir); } catch (IOException) {}
        }
    }
    [STAThread]
    public static int Main(string[] args) {
        if (args.Length==1 && args[0]=="--check-config") return Valid(Release.Url,Release.Pin)?0:10;
#if GITHUB_RELEASE
        if (args.Length==1 && args[0]=="--verify-online") {
            try { Install(true); return 0; }
            catch (WebException) { return 20; }
            catch (CryptographicException) { return 21; }
            catch (Exception) { return 22; }
        }
#endif
        if (args.Length!=0) return 11;
        Application.EnableVisualStyles();
        if (!Valid(Release.Url,Release.Pin)) {
            MessageBox.Show("설치 드라이브 시험용입니다.\n배포 주소와 서명 인증서가 아직 등록되지 않았습니다.\n다운로드와 설치를 시작하지 않습니다.",
                Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 10;
        }
        if (MessageBox.Show("Windows용 PID-2350 수신기와 PDF 변환 도구를 다운로드할까요?\n\n"+Release.Url+
            "\n\n서명 검증 후 설치 여부를 다시 확인합니다.",Title,MessageBoxButtons.YesNo,
            MessageBoxIcon.Question)!=DialogResult.Yes) return 0;
        int result=0;
        using (var form=new Form { Text=Title, StartPosition=FormStartPosition.CenterScreen,
            Width=430, Height=133, ControlBox=false, FormBorderStyle=FormBorderStyle.FixedDialog }) {
            form.Controls.Add(new Label { Text="설치 파일을 다운로드하고 서명을 확인합니다.", AutoSize=true, Left=22, Top=20 });
            form.Controls.Add(new ProgressBar { Style=ProgressBarStyle.Marquee, Left=22, Top=54, Width=370 });
            form.Shown+=async delegate {
                try { await Task.Run(delegate { Install(false); }); }
                catch (Exception e) {
                    result=1;
                    MessageBox.Show(e is CryptographicException ? "배포 서명이나 설치 파일 검증에 실패했습니다. 실행을 차단했습니다."
                        : e is InvalidDataException ? "배포 정보의 형식이나 유효 기간을 확인하세요. PC 날짜와 시간도 확인해 주세요."
                        : "설치 파일을 다운로드하거나 열 수 없습니다. 네트워크와 배포 설정을 확인하세요.",
                        Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
                } finally { form.Close(); }
            };
            Application.Run(form);
        }
        return result;
    }
}
