using SkyCD.SDK.FileFormats.DataLoss;

using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Writing;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Scriban;
using Scriban.Runtime;
using Scriban.Syntax;
using SkyCD.Plugin.FileFormat.Html.Export.Parsing;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.Html.Export;

public sealed class HtmlCatalogExportPlugin : IFileExporterCapability
{
    private static readonly Template CatalogTemplate = LoadTemplate();

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-html",
            DisplayName: "SkyCD HTML Export",
            Extensions: [".html"],
            MimeTypes: ["text/html"],
            CanRead: false,
            CanWrite: true);

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var loss = new FileFormatDataLossCollection();
        loss.Add(FileFormatDataLossCategories.CatalogMetadata, catalog.Properties.Count);
        await foreach (var record in catalog.Items.GetAll(cancellationToken).WithCancellation(cancellationToken))
        {
            if (!string.IsNullOrWhiteSpace(record.Status)) loss.Add(FileFormatDataLossCategories.EntryStatuses);
            if (record.Properties.Count > 0) loss.Add(FileFormatDataLossCategories.EntryProperties, record.Properties.Count);
        }

        return loss;
    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<CatalogItem>();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(record);
        }

        var orderedRows = rows.OrderBy(static row => row.Id, StringComparer.Ordinal)
            .Select((row, index) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return new ScriptObject
                {
                    ["section_id"] = GetSectionId(index),
                    ["id"] = row.Id,
                    ["parent_id"] = row.ParentId ?? string.Empty,
                    ["kind"] = row.Kind.ToString().ToLowerInvariant(),
                    ["name"] = row.Name,
                    ["size_bytes"] = row.Size.ToString(CultureInfo.InvariantCulture)
                };
            }).ToArray();
        var context = new HtmlTemplateContext
        {
            CancellationToken = cancellationToken,
            LoopLimit = 0,
            LimitToString = 0,
            StrictVariables = true
        };
        context.PushGlobal(new ScriptObject { ["rows"] = orderedRows });
        string document;
        try
        {
            document = CatalogTemplate.Render(context);
        }
        catch (ScriptAbortException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await using var target = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await using var writer = new StreamWriter(target, new UTF8Encoding(false), leaveOpen: true);
        await writer.WriteAsync(document.AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);
        return target.Length;
    }

    private static Template LoadTemplate()
    {
        using var stream = typeof(HtmlCatalogExportPlugin).Assembly.GetManifestResourceStream("SkyCD.Html.CatalogTemplate")!;
        using var reader = new StreamReader(stream);
        return Template.Parse(reader.ReadToEnd().ReplaceLineEndings(Environment.NewLine));
    }

    private static string GetSectionId(int index) =>
        FormattableString.Invariant($"node-{index + 1}");
}
