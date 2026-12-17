using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Xsl;

namespace Fiscalapi.Credentials.Common;

/// <summary>
/// XSLT stylesheets compiled once per location and shared by every thread of the process.
/// A loaded <see cref="XslCompiledTransform"/> is thread safe: its Transform method can be called simultaneously from multiple threads
/// (https://learn.microsoft.com/dotnet/api/system.xml.xsl.xslcompiledtransform#thread-safety).
/// </summary>
internal static class CompiledStylesheets
{
    private static readonly ConcurrentDictionary<string, Lazy<XslCompiledTransform>> Stylesheets = new(StringComparer.Ordinal);

    /// <summary>
    /// Returns the compiled stylesheet at <paramref name="stylesheetPath"/>, compiling it on first use.
    /// </summary>
    public static XslCompiledTransform Get(string stylesheetPath)
    {
        var location = new XmlUrlResolver().ResolveUri(null, stylesheetPath).AbsoluteUri;
        var stylesheet = Stylesheets.GetOrAdd(location, _ => new Lazy<XslCompiledTransform>(() => Load(stylesheetPath)));
        try
        {
            return stylesheet.Value;
        }
        catch
        {
            // Lazy caches the exception; dropping it lets the next call load the stylesheet once the file is fixed.
            Stylesheets.TryRemove(new KeyValuePair<string, Lazy<XslCompiledTransform>>(location, stylesheet));
            throw;
        }
    }

    private static XslCompiledTransform Load(string stylesheetPath)
    {
        var settings = new XsltSettings { EnableDocumentFunction = true };
        var transform = new XslCompiledTransform();
        transform.Load(stylesheetPath, settings, new XmlUrlResolver());
        return transform;
    }
}
