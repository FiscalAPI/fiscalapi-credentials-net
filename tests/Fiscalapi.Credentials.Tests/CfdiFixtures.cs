using System.Text;
using Fiscalapi.Credentials.Core;

namespace Fiscalapi.Credentials.Tests;

/// <summary>
/// CFDI de ejemplo con la cadena original que produjo Fiscalapi.Credentials 4.0.469, la versión publicada antes del caché.
/// </summary>
internal static class CfdiFixtures
{
    private const string TestCsdPassword = "12345678a";

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Fixtures");
    private static readonly string CfdiFolder = Path.Combine(Root, "Cfdi");
    private static readonly string OriginalStringsFolder = Path.Combine(Root, "OriginalStrings");

    public static readonly string StylesheetFolder = Path.Combine(Root, "Xslt");

    public const string RootStylesheet = "cadenaoriginal40.xslt";

    public static IReadOnlyList<string> Names { get; } = Directory
        .EnumerateFiles(CfdiFolder, "*.xml", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(CfdiFolder, path))
        .Order(StringComparer.Ordinal)
        .ToList();

    public static string Xml(string name) => File.ReadAllText(Path.Combine(CfdiFolder, name));

    public static byte[] PublishedOriginalString(string name) =>
        File.ReadAllBytes(Path.Combine(OriginalStringsFolder, Path.ChangeExtension(name, ".txt")));

    public static byte[] Utf8(string value) => new UTF8Encoding(false).GetBytes(value);

    public static Credential Credential()
    {
        var csd = Path.Combine(Root, "Csd");
        var certificate = new Certificate(Convert.ToBase64String(File.ReadAllBytes(Path.Combine(csd, "EKU9003173C9.cer"))));
        var privateKey = new PrivateKey(Convert.ToBase64String(File.ReadAllBytes(Path.Combine(csd, "EKU9003173C9.key"))), TestCsdPassword);
        return new Credential(certificate, privateKey);
    }
}
