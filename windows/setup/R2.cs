using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// One fixed signed wire format. No untrusted absolute URL, JSON escapes or duplicate keys.
internal sealed class R2
{
    const int MaxBytes = 256 * 1024 * 1024;
    const string Pattern = @"\A{""product"":""PID-2350"",""version"":""([0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5})"",""issued"":([0-9]{10}),""expires"":([0-9]{10}),""size"":([1-9][0-9]{0,8}),""sha256"":""([0-9A-F]{64})"",""path"":""windows/\1/PID-2350-Setup\.exe""}\z";
    internal string Version, RelativePath, Digest;
    internal int Length;

    internal static R2 Parse(byte[] raw, byte[] signature, byte[] publicKey, long now)
    {
        if (raw.Length > 2048 || signature.Length != 384) throw new CryptographicException();
        using (var key = CngKey.Import(publicKey, CngKeyBlobFormat.GenericPublicBlob))
        using (var rsa = new RSACng(key)) {
            if (rsa.KeySize != 3072 || !rsa.VerifyData(raw, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new CryptographicException();
        }
        Match m = Regex.Match(new UTF8Encoding(false,true).GetString(raw), Pattern, RegexOptions.CultureInvariant);
        if (!m.Success) throw new InvalidDataException();
        long issued = long.Parse(m.Groups[2].Value), expires = long.Parse(m.Groups[3].Value);
        int length = int.Parse(m.Groups[4].Value);
        if (issued > now + 300 || expires <= now || expires <= issued ||
            expires - issued > 180L * 86400 || length > MaxBytes)
            throw new InvalidDataException();
        string version = m.Groups[1].Value;
        return new R2 { Version=version, RelativePath="windows/"+version+"/PID-2350-Setup.exe",
                        Length=length, Digest=m.Groups[5].Value };
    }

    internal void Verify(Stream file)
    {
        file.Position=0;
        using (var sha=SHA256.Create()) {
            if (file.Length!=Length || BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=Digest)
                throw new CryptographicException();
        }
    }

    static void Fetch(string relative, Stream target, int limit, bool exact)
    {
        var request=(HttpWebRequest)WebRequest.Create(Release.Url+relative);
        request.AllowAutoRedirect=false;
        request.Timeout=30000;
        request.ReadWriteTimeout=30000;
        request.UserAgent="PID-2350-Setup/0.2";
        request.Headers[HttpRequestHeader.AcceptEncoding]="identity";
        request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var response=(HttpWebResponse)request.GetResponse()) {
            if (response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit ||
                (exact && response.ContentLength>=0 && response.ContentLength!=limit))
                throw new InvalidDataException();
            using (var input=response.GetResponseStream()) {
                byte[] buffer=new byte[65536];
                int count=0, n;
                while ((n=input.Read(buffer,0,buffer.Length))>0) {
                    count+=n;
                    if (count>limit) throw new InvalidDataException();
                    target.Write(buffer,0,n);
                }
                if (count==0 || (exact && count!=limit) ||
                    (response.ContentLength>=0 && response.ContentLength!=count)) throw new EndOfStreamException();
            }
        }
    }

    internal static R2 Load()
    {
        using (var raw=new MemoryStream())
        using (var sig=new MemoryStream()) {
            Fetch("manifest.json", raw, 2048, false);
            Fetch("manifest.sig", sig, 384, true);
            return Parse(raw.ToArray(),sig.ToArray(),Convert.FromBase64String(Release.Pin),
                         DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }
    }

    internal void Download(string path)
    {
        using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            Fetch(RelativePath, output, Length, true);
    }
}
