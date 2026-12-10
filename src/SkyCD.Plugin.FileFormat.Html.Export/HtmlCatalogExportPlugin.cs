using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.Html.Export;

public sealed class HtmlCatalogExportPlugin : IFileExporter
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-html",
            DisplayName: "SkyCD HTML Export",
            Extensions: [".html"],
            MimeTypes: ["text/html"],
            CanRead: false,
            CanWrite: true);

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records,
        CancellationToken cancellationToken = default)
    {
        var entries = await records.Select(static record => new FileFormatDataLossEntry(record.Id, record.ParentId,
                record.Name, record.Kind.ToString(), record.Size, record.Status,
                record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null)))
            .ToArrayAsync(cancellationToken);
        var request = new FileFormatDataLossRequest(SupportedFormat.FormatId, fileName, entries, [], "en");
        var items = FileFormatDataLossAssessmentBuilder.AssessEntries(request,
            FileFormatEntryFieldSupport.Id | FileFormatEntryFieldSupport.ParentId |
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size);
        return items;
    }

    public async Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<CatalogRecord>();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.Add(record);
        }

        var orderedRows = rows.OrderBy(static row => row.Id, StringComparer.Ordinal).ToArray();

        var builder = new StringBuilder();
        builder.AppendLine("<!doctype html>");
        builder.AppendLine("<html lang=\"en\">");
        builder.AppendLine("<head><meta charset=\"utf-8\"><title>SkyCD Catalog Export</title>");
        builder.AppendLine("<style>.catalog-name { white-space: pre-wrap; overflow-wrap: anywhere; }</style></head>");
        builder.AppendLine("<body>");
        builder.AppendLine("<h1>SkyCD Catalog Export</h1>");
        builder.AppendLine("<nav><ul>");

        for (var index = 0; index < orderedRows.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = WebUtility.HtmlEncode(orderedRows[index].Name);
            builder.AppendLine($"<li><a class=\"catalog-name\" href=\"#{GetSectionId(index)}\">{name}</a></li>");
        }

        builder.AppendLine("</ul></nav>");
        builder.AppendLine("<main>");

        for (var index = 0; index < orderedRows.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = orderedRows[index];
            var nodeId = WebUtility.HtmlEncode(row.Id);
            var parentId = WebUtility.HtmlEncode(row.ParentId ?? string.Empty);
            var kind = WebUtility.HtmlEncode(row.Kind.ToString().ToLowerInvariant());
            var name = WebUtility.HtmlEncode(row.Name);
            var sizeBytes = WebUtility.HtmlEncode(row.Size.ToString(CultureInfo.InvariantCulture));

            builder.AppendLine($"<section id=\"{GetSectionId(index)}\">");
            builder.AppendLine($"<h2 class=\"catalog-name\">{name}</h2>");
            builder.AppendLine("<ul>");
            builder.AppendLine($"<li>ID: {nodeId}</li>");
            builder.AppendLine($"<li>Kind: {kind}</li>");
            builder.AppendLine($"<li>ParentId: {parentId}</li>");
            builder.AppendLine($"<li>SizeBytes: {sizeBytes}</li>");
            builder.AppendLine("</ul>");
            builder.AppendLine("</section>");
        }

        builder.AppendLine("</main>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");

        cancellationToken.ThrowIfCancellationRequested();
        await using var target = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await using var writer = new StreamWriter(target, new UTF8Encoding(false), leaveOpen: true);
        await writer.WriteAsync(builder.ToString().AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);
        return target.Length;
    }

    private static string GetSectionId(int index) =>
        FormattableString.Invariant($"node-{index + 1}");
}
