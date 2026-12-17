using System.Net;
using Scriban;
using Scriban.Parsing;

namespace SkyCD.Plugin.FileFormat.Html.Export.Parsing;

internal sealed class HtmlTemplateContext : TemplateContext
{
    // Raw template markup bypasses this overload; every evaluated value is escaped here.
    public override TemplateContext Write(SourceSpan span, object? textAsObject) =>
        base.Write(span, WebUtility.HtmlEncode(ObjectToString(textAsObject)));
}
