using System.Security.Cryptography;
using System.Text;
using Fiscalapi.Credentials.Core;

namespace Fiscalapi.Credentials.Tests;

/// <summary>
/// CSD de pruebas del SAT (EKU9003173C9) y lo que produjo con él Fiscalapi.Credentials 4.0.469, la versión publicada antes de LIB-02:
/// el SHA-256 de cada firma de <see cref="SignedInput"/> y el de los PEM.
/// </summary>
internal static class CsdFixtures
{
    public const string Password = "12345678a";

    public const int PublishedSignatureCount = 1000;

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Fixtures");
    private static readonly string CsdFolder = Path.Combine(Root, "Csd");
    private static readonly string SignaturesFolder = Path.Combine(Root, "Signatures");

    public static string CertificateBase64 { get; } = Convert.ToBase64String(File.ReadAllBytes(Path.Combine(CsdFolder, "EKU9003173C9.cer")));

    public static string PrivateKeyBase64 { get; } = Convert.ToBase64String(File.ReadAllBytes(Path.Combine(CsdFolder, "EKU9003173C9.key")));

    public static Credential Credential() => new(new Certificate(CertificateBase64), new PrivateKey(PrivateKeyBase64, Password));

    /// <summary>Datos distintos por índice, con texto que no es ASCII, como los firmó 4.0.469.</summary>
    public static string SignedInput(int index) =>
        $"||4.0|A|{index}|2026-12-17T10:{index % 60:D2}:00|01|{new string('9', index % 50)}|\u00D1and\u00FA \u20AC {index * 7919}|EKU9003173C9||";

    /// <param name="algorithm">SHA256 (factura) o SHA1 (descarga masiva).</param>
    public static IReadOnlyList<string> PublishedSignatureHashes(string algorithm) =>
        File.ReadAllLines(Path.Combine(SignaturesFolder, $"EKU9003173C9.{algorithm}.txt"));

    public static string PublishedPemPrivateKeyHash => File.ReadAllLines(Path.Combine(SignaturesFolder, "EKU9003173C9.Pem.txt"))[0];

    public static string PublishedPemCertificateHash => File.ReadAllLines(Path.Combine(SignaturesFolder, "EKU9003173C9.Pem.txt"))[1];

    public static string Sha256Hex(byte[] value) => Convert.ToHexString(SHA256.HashData(value));

    public static string Sha256Hex(string value) => Sha256Hex(Encoding.UTF8.GetBytes(value));

    /// <summary>Una llave PKCS#8 cifrada con <see cref="Password"/> que no es par del certificado EKU9003173C9.</summary>
    public static string UnpairedPrivateKeyBase64()
    {
        using var rsa = RSA.Create(2048);
        var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048);
        return Convert.ToBase64String(rsa.ExportEncryptedPkcs8PrivateKey(Password, pbe));
    }
}
