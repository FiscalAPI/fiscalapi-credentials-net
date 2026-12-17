
namespace Fiscalapi.Credentials.Common;

public static class CredentialSettings
{
    //Algoritmos ahora son parte de la instancia (thread-safe)

    /// <summary>
    /// Path of the CadenaOriginal.xslt file to do XML data transformation using an XSLT stylesheet.
    /// Each path is read and compiled once per process: changes to its files after the first use are not picked up.
    /// </summary>
    public static string? OriginalStringPath { get; set; }
}