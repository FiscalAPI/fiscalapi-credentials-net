namespace Fiscalapi.Credentials.Tests;

/// <summary>
/// Carpeta propia por prueba: una ruta que nadie ha usado obliga a compilar la hoja de estilos desde cero.
/// </summary>
internal sealed class TemporaryStylesheetFolder : IDisposable
{
    public TemporaryStylesheetFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fiscalapi-credentials-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string RootStylesheet => System.IO.Path.Combine(Path, CfdiFixtures.RootStylesheet);

    public TemporaryStylesheetFolder WithSatStylesheets()
    {
        foreach (var file in Directory.EnumerateFiles(CfdiFixtures.StylesheetFolder))
            File.Copy(file, System.IO.Path.Combine(Path, System.IO.Path.GetFileName(file)));
        return this;
    }

    public void DeleteStylesheets()
    {
        foreach (var file in Directory.EnumerateFiles(Path))
            File.Delete(file);
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
