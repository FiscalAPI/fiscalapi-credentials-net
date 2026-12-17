using Fiscalapi.Credentials.Common;
using Fiscalapi.Credentials.Core;
using Xunit;

// CredentialSettings.OriginalStringPath es estático: las pruebas que lo cambian no pueden correr a la vez.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Fiscalapi.Credentials.Tests;

public sealed class OriginalStringTests
{
    private const int ParallelOriginalStrings = 10_000;

    private readonly Credential credential = CfdiFixtures.Credential();

    public static TheoryData<string> Cfdis() => new(CfdiFixtures.Names);

    [Theory]
    [MemberData(nameof(Cfdis))]
    public void GetOriginalStringByXmlString_ReturnsThePublishedOriginalString(string cfdi)
    {
        CredentialSettings.OriginalStringPath = Path.Combine(CfdiFixtures.StylesheetFolder, CfdiFixtures.RootStylesheet);

        var originalString = credential.GetOriginalStringByXmlString(CfdiFixtures.Xml(cfdi));

        Assert.Equal(CfdiFixtures.PublishedOriginalString(cfdi), CfdiFixtures.Utf8(originalString));
    }

    [Fact]
    public void GetOriginalStringByXmlString_ReturnsThePublishedOriginalString_FromManyThreadsSharingTheStylesheet()
    {
        using var folder = new TemporaryStylesheetFolder().WithSatStylesheets();
        CredentialSettings.OriginalStringPath = folder.RootStylesheet;
        var cfdis = CfdiFixtures.Names.Select(name => (Xml: CfdiFixtures.Xml(name), Expected: CfdiFixtures.PublishedOriginalString(name))).ToArray();
        var mismatches = 0;

        Parallel.For(0, ParallelOriginalStrings, i =>
        {
            var (xml, expected) = cfdis[i % cfdis.Length];
            if (!expected.AsSpan().SequenceEqual(CfdiFixtures.Utf8(credential.GetOriginalStringByXmlString(xml))))
                Interlocked.Increment(ref mismatches);
        });

        Assert.Equal(0, mismatches);
    }

    [Fact]
    public void GetOriginalStringByXmlString_CompilesTheStylesheetOnce()
    {
        using var folder = new TemporaryStylesheetFolder().WithSatStylesheets();
        CredentialSettings.OriginalStringPath = folder.RootStylesheet;
        var cfdi = CfdiFixtures.Names[0];
        credential.GetOriginalStringByXmlString(CfdiFixtures.Xml(cfdi));

        folder.DeleteStylesheets();
        var originalString = credential.GetOriginalStringByXmlString(CfdiFixtures.Xml(cfdi));

        Assert.Equal(CfdiFixtures.PublishedOriginalString(cfdi), CfdiFixtures.Utf8(originalString));
    }

    [Fact]
    public void GetOriginalStringByXmlString_UsesTheStylesheetOfTheConfiguredPath()
    {
        using var first = new TemporaryStylesheetFolder();
        using var second = new TemporaryStylesheetFolder();
        File.WriteAllText(first.RootStylesheet, ConstantStylesheet("primera"));
        File.WriteAllText(second.RootStylesheet, ConstantStylesheet("segunda"));
        var xml = CfdiFixtures.Xml(CfdiFixtures.Names[0]);

        CredentialSettings.OriginalStringPath = first.RootStylesheet;
        var fromFirst = credential.GetOriginalStringByXmlString(xml);
        CredentialSettings.OriginalStringPath = second.RootStylesheet;
        var fromSecond = credential.GetOriginalStringByXmlString(xml);

        Assert.Equal(("primera", "segunda"), (fromFirst, fromSecond));
    }

    [Fact]
    public void GetOriginalStringByXmlString_LoadsAgainAStylesheetThatFailedToLoad()
    {
        using var folder = new TemporaryStylesheetFolder();
        CredentialSettings.OriginalStringPath = folder.RootStylesheet;
        var cfdi = CfdiFixtures.Names[0];
        Assert.Throws<FileNotFoundException>(() => credential.GetOriginalStringByXmlString(CfdiFixtures.Xml(cfdi)));

        folder.WithSatStylesheets();
        var originalString = credential.GetOriginalStringByXmlString(CfdiFixtures.Xml(cfdi));

        Assert.Equal(CfdiFixtures.PublishedOriginalString(cfdi), CfdiFixtures.Utf8(originalString));
    }

    private static string ConstantStylesheet(string output) =>
        $"""
         <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
           <xsl:output method="text"/>
           <xsl:template match="/">{output}</xsl:template>
         </xsl:stylesheet>
         """;
}
