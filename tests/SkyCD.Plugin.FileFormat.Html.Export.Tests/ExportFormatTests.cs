using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Html.Export.Tests;

public sealed class ExportFormatTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-html-tests-");

    [Fact]
    public async Task LossyHtmlExporterReportsMissingFieldsAndWritesTheTarget()
    {
        IFileExporter exporter = new HtmlCatalogExportPlugin();
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogRecord[] records =
        [
            new("root-1", "Root Folder", CatalogRecordKind.Folder),
            new("file-1", "Track.mp3", CatalogRecordKind.File)
            {
                ParentId = "root-1",
                Size = 12345,
                Status = "Loaned",
                Properties = new Dictionary<string, object?> { ["Artist"] = "Example" }
            }
        ];
        var loss = await exporter.AssessDataLossAsync(target, records.ToAsyncEnumerable());
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.Status);
        Assert.Contains(loss, item => item.Name == FileFormatDataLossFields.PropertyKeyPrefix + "Artist");

        await exporter.WriteAsync(target, records.ToAsyncEnumerable());

        var content = await File.ReadAllTextAsync(target);
        Assert.Contains("Track.mp3", content);
    }

    [Fact]
    public async Task WriteAsync_PreservesEncodingEscapingAndNavigationInNodeIdOrder()
    {
        IFileExporter exporter = new HtmlCatalogExportPlugin();
        var target = Path.Combine(workspace.FullName, "export.html");
        CatalogRecord[] records =
        [
            new("b<", "Écho <&>", CatalogRecordKind.File) { ParentId = "a&", Size = 42 },
            new("a&", "Alpha", CatalogRecordKind.Folder)
        ];
        var length = await exporter.WriteAsync(target, records.ToAsyncEnumerable());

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
    public async Task WriteAsync_PropagatesCancellationWithoutCreatingAnOutput()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        var canceled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new HtmlCatalogExportPlugin().WriteAsync(target, AsyncEnumerable.Empty<CatalogRecord>(), cancellationToken: canceled));
        Assert.False(File.Exists(target));
    }
    [Fact]
    public async Task WriteAsync_PreservesAnExistingTarget()
    {
        var target = Path.Combine(workspace.FullName, "export.html");
        await File.WriteAllTextAsync(target, "previous export");

        await Assert.ThrowsAsync<IOException>(() =>
            new HtmlCatalogExportPlugin().WriteAsync(target, AsyncEnumerable.Empty<CatalogRecord>()));

        Assert.Equal("previous export", await File.ReadAllTextAsync(target));
    }

    public void Dispose() => workspace.Delete(recursive: true);
}
