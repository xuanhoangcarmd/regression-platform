using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace RegressionPlatform.Application.Features.Report.Email;

/// <summary>
/// Turns the plain-text message composed in the Send Mail modal into the HTML variant of the email:
/// escaped, line breaks kept, URLs turned into links. The plain text is sent alongside as the text part.
/// </summary>
public static partial class ReportEmailBodyFormatter
{
    public static string ToHtml(string text)
    {
        var html = new StringBuilder();
        html.Append("<div style=\"font-family:'Segoe UI',Arial,sans-serif;font-size:14px;line-height:1.5;color:#0f172a\">");
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                html.Append("<br>");
            }
            html.Append(Linkify(WebUtility.HtmlEncode(lines[i])));
        }
        html.Append("</div>");
        return html.ToString();
    }

    /// <summary>Wraps http(s) URLs in anchors. Runs on already-escaped text, so `&amp;` inside a URL is kept as is.</summary>
    private static string Linkify(string escaped) =>
        UrlPattern().Replace(escaped, match => $"<a href=\"{match.Value}\">{match.Value}</a>");

    [GeneratedRegex(@"https?://[^\s<]+[^\s<.,;:!?)\]]", RegexOptions.IgnoreCase)]
    private static partial Regex UrlPattern();
}
