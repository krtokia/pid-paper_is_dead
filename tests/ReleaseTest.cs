using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

internal class ReleaseTest
{
    static void Reject(Action fn)
    {
        try { fn(); }
        catch (CryptographicException) { return; }
        catch (InvalidDataException) { return; }
        throw new Exception("Accepted invalid release");
    }

    public static int Main(string[] args)
    {
        if (args.Length==1 && args[0]=="--fetch-test") {
            try {
                GitHubRelease doc=GitHubRelease.Load();
                // The test executable never launches any downloaded object.
                var path=Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                try {
                    doc.Download(path);
                    using (var file=File.OpenRead(path)) doc.Verify(file);
                } finally { File.Delete(path); }
                return 0;
            } catch (Exception) { return 1; }
        }
        const string cdn="https://release-assets.githubusercontent.com/github-production-release-asset/1518015313/abc-123?sig=test";
        GitHubRelease.Asset(cdn);
        foreach (var bad in new[]{cdn.Replace("https:", "http:"),cdn.Replace("1518015313","123"),
                cdn.Replace(".com/",".com.evil/"),cdn.Replace(".com/",".com:8443/"),
                cdn.Replace("https://","https://bad@"),cdn+"#fragment","/login"})
            Reject(()=>GitHubRelease.Asset(bad));
        Reject(()=>GitHubRelease.ReadTag(Release.Url+"download/v1.2.3/manifest.json?next=bad"));
        string root=args[0];
        byte[] raw=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        byte[] sig=File.ReadAllBytes(Path.Combine(root,"manifest.sig"));
        byte[] pub=Convert.FromBase64String(Release.Pin);
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var release=GitHubRelease.Parse(raw,sig,pub,now);
        string exe=Path.Combine(root,"PID-2350-Setup.exe");
        using (var input=File.OpenRead(exe)) release.Verify(input);
        byte[] data=File.ReadAllBytes(exe);
        data[data.Length-1]^=1;
        Reject(()=>release.Verify(new MemoryStream(data)));
        Reject(()=>release.Verify(new MemoryStream(new byte[1])));
        Reject(()=>GitHubRelease.Parse(raw,sig,pub,now+181*86400));
        Reject(()=>GitHubRelease.Parse(raw,sig,pub,now-181*86400));
        Reject(()=>GitHubRelease.Parse(raw,new byte[1],pub,now));
        using (var temp=new RSACng(3072)) {
            byte[] other=temp.Key.Export(CngKeyBlobFormat.GenericPublicBlob);
            Reject(()=>GitHubRelease.Parse(raw,sig,other,now));
            string text=Encoding.UTF8.GetString(raw);
            foreach (string bad in new[]{ text.Replace("download/v","../"),text.Replace("download/v","https://example.org/"),
                text.Replace("download/v"+release.Version+"/","download/v999.0.0/"), text.Replace("PID-2350","PID-1200"),
                text.Replace("{","{\"path\":\"evil\","),text.Replace("\"size\":"+release.Length,"\"size\":268435457") }) {
                byte[] bytes=Encoding.UTF8.GetBytes(bad);
                byte[] proof=temp.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                Reject(()=>GitHubRelease.Parse(bytes,proof,other,now));
            }
        }
        raw[8]^=1;
        Reject(()=>GitHubRelease.Parse(raw,sig,pub,now));
        raw[8]^=1;
        sig[0]^=1;
        Reject(()=>GitHubRelease.Parse(raw,sig,pub,now));
        Console.WriteLine("Verified signed release {0} ({1} bytes). Tamper, time, signer and schema tests passed.",release.Version,release.Length);
        return 0;
    }
}
