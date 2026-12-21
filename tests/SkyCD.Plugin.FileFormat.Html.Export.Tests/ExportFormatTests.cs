using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using SkyCD.SDK.FileFormats.Writing;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Html.Export.Tests;

public sealed class ExportFormatTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-html-tests-");

    [Fact]
    public async Task LossyHtmlExporterReportsMissingFieldsAndWritesTheTarget()
    {
        IFileExporterCapability exporter = new HtmlCatalogExportPlugin();
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogItem[] records =
        [
            new("root-1", "Root Folder", CatalogItemKind.Folder),
            new("file-1", "Track.mp3", CatalogItemKind.File)
            {
                ParentId = "root-1",
                Size = 12345,
                Status = "Loaned",
                Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection { ["Artist"] = "Example" }
            }
        ];
        var loss = await exporter.AssessDataLossAsync(target, new InMemoryCatalogRepository(records));
        Assert.True(loss[FileFormatDataLossCategories.EntryStatuses] > 0);
        Assert.True(loss[FileFormatDataLossCategories.EntryProperties] > 0);

        await exporter.WriteAsync(target, new InMemoryCatalogRepository(records));

        var content = await File.ReadAllTextAsync(target);
        Assert.Contains("Track.mp3", content);
    }

    [Fact]
    public async Task WriteAsync_PreservesEncodingEscapingAndNavigationInNodeIdOrder()
    {
        IFileExporterCapability exporter = new HtmlCatalogExportPlugin();
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogItem[] records =
        [
            new("b<", "Écho <&>", CatalogItemKind.File) { ParentId = "a&", Size = 42 },
            new("a&", "Alpha", CatalogItemKind.Folder)
        ];
        var length = await exporter.WriteAsync(target, new InMemoryCatalogRepository(records));

        var bytes = await File.ReadAllBytesAsync(target);
        Assert.Equal(bytes.LongLength, length);
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        var content = Encoding.UTF8.GetString(bytes);
        Assert.Contains("<html lang=\"en\">", content);
        Assert.Contains("<meta charset=\"utf-8\">", content);
        Assert.Contains("href=\"#node-1\">Alpha</a>", content);
        Assert.Contains($"href=\"#node-2\">{WebUtility.HtmlEncode("Écho <&>")}</a>", content);
        Assert.Contains("<section id=\"node-1\">", content);
        Assert.Contains("ID: b&lt;", content);
        Assert.Contains("ParentId: a&amp;", content);
        Assert.Contains("Kind: file", content);
        Assert.Contains("SizeBytes: 42", content);
        Assert.DoesNotContain("Écho <&>", content);
    }

    [Fact]
    public async Task WriteAsync_MatchesTheOriginalDocumentByteForByte()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogItem[] records =
        [
            new("z<&\"'", "Name <&\"'", CatalogItemKind.File) { ParentId = "p<&\"'", Size = 42 },
            new("a", "Root", CatalogItemKind.Folder)
        ];
        var expected = """
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><title>SkyCD Catalog Export</title>
            <style>.catalog-name { white-space: pre-wrap; overflow-wrap: anywhere; }</style></head>
            <body>
            <h1>SkyCD Catalog Export</h1>
            <nav><ul>
            <li><a class="catalog-name" href="#node-1">Root</a></li>
            <li><a class="catalog-name" href="#node-2">Name &lt;&amp;&quot;&#39;</a></li>
            </ul></nav>
            <main>
            <section id="node-1">
            <h2 class="catalog-name">Root</h2>
            <ul>
            <li>ID: a</li>
            <li>Kind: folder</li>
            <li>ParentId: </li>
            <li>SizeBytes: 0</li>
            </ul>
            </section>
            <section id="node-2">
            <h2 class="catalog-name">Name &lt;&amp;&quot;&#39;</h2>
            <ul>
            <li>ID: z&lt;&amp;&quot;&#39;</li>
            <li>Kind: file</li>
            <li>ParentId: p&lt;&amp;&quot;&#39;</li>
            <li>SizeBytes: 42</li>
            </ul>
            </section>
            </main>
            </body>
            </html>
            """.ReplaceLineEndings(Environment.NewLine) + Environment.NewLine;

        var length = await new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository(records));

        var bytes = await File.ReadAllBytesAsync(target);
        Assert.Equal(Encoding.UTF8.GetBytes(expected), bytes);
        Assert.Equal(bytes.LongLength, length);
    }

    [Fact]
    public async Task WriteAsync_EmptyCatalogMatchesTheOriginalDocument()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        var expected = """
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><title>SkyCD Catalog Export</title>
            <style>.catalog-name { white-space: pre-wrap; overflow-wrap: anywhere; }</style></head>
            <body>
            <h1>SkyCD Catalog Export</h1>
            <nav><ul>
            </ul></nav>
            <main>
            </main>
            </body>
            </html>
            """.ReplaceLineEndings(Environment.NewLine) + Environment.NewLine;

        await new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository());

        Assert.Equal(Encoding.UTF8.GetBytes(expected), await File.ReadAllBytesAsync(target));
    }

    [Theory]
    [InlineData("<script>alert(\"&\")</script>'")]
    [InlineData("&lt;already encoded&gt;")]
    [InlineData("{{ 1 + 1 }}")]
    [InlineData("Žodis 😀\r\nSecond line\nThird line")]
    public async Task WriteAsync_TreatsNamesAndFieldsAsEscapedData(string value)
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogItem[] records = [new(value, value, CatalogItemKind.File) { ParentId = value }];

        await new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository(records));

        var content = await File.ReadAllTextAsync(target);
        var escaped = WebUtility.HtmlEncode(value);
        Assert.Contains($"href=\"#node-1\">{escaped}</a>", content);
        Assert.Contains($"<h2 class=\"catalog-name\">{escaped}</h2>", content);
        Assert.Contains($"<li>ID: {escaped}</li>", content);
        Assert.Contains($"<li>ParentId: {escaped}</li>", content);
        Assert.DoesNotContain("<script>", content);
    }

    [Fact]
    public async Task WriteAsync_DoesNotLimitCatalogSizeOrTruncateTheDocument()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        var records = Enumerable.Range(0, 1100)
            .Select(index => new CatalogItem($"id-{index:D4}", new string('x', 1024), CatalogItemKind.File));

        await new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository(records));

        var content = await File.ReadAllTextAsync(target);
        Assert.True(content.Length > 1024 * 1024);
        Assert.Equal(1100, content.Split("<section id=", StringSplitOptions.None).Length - 1);
        Assert.Contains("href=\"#node-1100\"", content);
        Assert.Contains("<section id=\"node-1100\">", content);
        Assert.Contains("<li>ID: id-1099</li>", content);
        Assert.EndsWith("</html>" + Environment.NewLine, content);
    }

    [Fact]
    public async Task WriteAsync_CancellationAfterReadingRecordsDoesNotCreateAnOutput()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        using var cancellation = new CancellationTokenSource();
        async IAsyncEnumerable<CatalogItem> Records()
        {
            yield return new CatalogItem("root", "Root", CatalogItemKind.Folder);
            await Task.Yield();
            cancellation.Cancel();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new HtmlCatalogExportPlugin().WriteAsync(target, new StreamingCatalogRepository(Records()), cancellationToken: cancellation.Token));

        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task WriteAsync_PropagatesCancellationWithoutCreatingAnOutput()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        var canceled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository(), cancellationToken: canceled));
        Assert.False(File.Exists(target));
    }
    [Fact]
    public async Task WriteAsync_PreservesAnExistingTarget()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        await File.WriteAllTextAsync(target, "previous export");

        await Assert.ThrowsAsync<IOException>(() =>
            new HtmlCatalogExportPlugin().WriteAsync(target, new InMemoryCatalogRepository()));

        Assert.Equal("previous export", await File.ReadAllTextAsync(target));
    }

    public void Dispose() => workspace.Delete(recursive: true);
}
