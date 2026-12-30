using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
internal class TrustTest {
    public static int Main(string[] args) {
        string digest;
        using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(args[0])))
        using (var sha = SHA256.Create())
            digest = BitConverter.ToString(sha.ComputeHash(cert.RawData)).Replace("-","");
        if (!Trust.Verify(args[0],digest)) return 1;
        if (Trust.Verify(args[0],new string('0',64))) return 2;
        if (Trust.Verify(args[1],digest)) return 3;
        Console.WriteLine("Signed vendor fixture accepted. Wrong signer and unsigned executable rejected.");
        return 0;
    }
}
