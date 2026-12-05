using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SkyCD.Documents;
using SkyCD.Documents.Collections;
using SkyCD.Documents.Enum;
using SkyCD.Plugin.Runtime.Managers;
using SkyCD.Presentation.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Html.Export.Tests;

public sealed class ExportFormatTests
{
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "skycd-html")]
    public async Task LossyHtmlExportWritesTheTarget(bool targetExists, string? selectedFormatId)
    {
        var service = new FormatExportTestWriter(new FileFormatManager(
            [new HtmlCatalogExportPlugin()]));
        using var workspace = new TestWorkspace();
        var target = workspace.GetPath("export.html");
        if (targetExists)
        {
            await File.WriteAllTextAsync(target, "previous export");
        }

        FileFormatDataLossItem[] scope = [new(FileFormatDataLossCategories.Statuses, "statusDefinitions", 13)];
        await service.ExportAsync(target, selectedFormatId, BuildDocuments(), scope);

        Assert.Contains("Track.mp3", await File.ReadAllTextAsync(target));
    }

    private static List<CatalogDocument> BuildDocuments() =>
    [
        new()
        {
            Id = "root-1",
            Name = "Root Folder",
            Type = CatalogDocumentType.Folder,
            ChildrenCount = 1,
            Properties = new PropertiesCollection { ["Path"] = @"C:\Music" }
        },
        new()
        {
            Id = "file-1",
            ParentId = "root-1",
            Name = "Track.mp3",
            Type = CatalogDocumentType.File,
            Size = 12345,
            Properties = new PropertiesCollection { ["Path"] = @"C:\Music\Track.mp3" }
        }
    ];

    private sealed class FormatExportTestWriter(FileFormatManager formats)
    {
        public Task ExportAsync(string path, string? formatId, IReadOnlyList<CatalogDocument> documents,
            IReadOnlyList<FileFormatDataLossItem> scope)
        {
            var rows = CatalogSaveSnapshot.BuildRows(documents);
            for (var index = 0; index < documents.Count; index++)
            {
                if (documents[index].Properties.TryGetValue("LastWriteTime", out var value))
                {
                    rows[index]["modified"] = value;
                }
            }

            return formats.WriteFileAsync(formatId ?? "skycd-html", path, rows, overwrite: true,
                catalogScopeItems: scope);
        }
    }
}
