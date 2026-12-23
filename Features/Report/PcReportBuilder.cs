using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace WinVora
{
    internal sealed record PcReportSection(string Title, IReadOnlyList<(string Label, string Value)> Rows);

    // Baut eine einzelne HTML-Datei ohne Skripte und ohne externe Inhalte.
    internal static class PcReportBuilder
    {
        private static readonly Regex UserFolder = new(@"([A-Za-z]:\\Users\\)[^\\""|<>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private const string Style =
            "body{font:15px/1.5 'Segoe UI',sans-serif;margin:0;background:#f4f3fa;color:#1d1b26}" +
            "main{max-width:900px;margin:0 auto;padding:32px 20px}h1{margin:0 0 4px;font-size:28px}h2{margin:0 0 10px;font-size:18px;color:#4b3fc0}" +
            "p{margin:0 0 16px;color:#5a5668}section{background:#fff;border-radius:12px;padding:18px 20px;margin:0 0 16px;break-inside:avoid}" +
            "table{width:100%;border-collapse:collapse}td{padding:6px 0;border-top:1px solid #e8e6f2;vertical-align:top;overflow-wrap:anywhere}" +
            "tr:first-child td{border-top:0}td:first-child{width:34%;padding-right:16px;color:#5a5668}" +
            "@media(prefers-color-scheme:dark){body{background:#121118;color:#eeecf7}section{background:#1d1b26}h2{color:#a99dff}p,td:first-child{color:#b3afc4}td{border-color:#302d3f}}" +
            "@media print{body{background:#fff;color:#000}section{padding:0;background:#fff}h2{color:#000}}";

        public static string Build(string title, string intro, IEnumerable<PcReportSection> sections, string language)
        {
            var html = new StringBuilder();
            html.Append("<!DOCTYPE html>\n<html lang=\"").Append(Encode(language)).Append("\">\n<head>\n<meta charset=\"utf-8\">\n")
                .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">\n")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>")
                .Append(Encode(title)).Append("</title>\n<style>").Append(Style).Append("</style>\n</head>\n<body>\n<main>\n<h1>")
                .Append(Encode(title)).Append("</h1>\n<p>").Append(Encode(intro)).Append("</p>\n");
            foreach (PcReportSection section in sections.Where(section => section.Rows.Count > 0))
            {
                html.Append("<section>\n<h2>").Append(Encode(section.Title)).Append("</h2>\n<table>\n");
                foreach (var (label, value) in section.Rows)
                    html.Append("<tr><td>").Append(Encode(label)).Append("</td><td>")
                        .Append(Encode(string.IsNullOrWhiteSpace(value) ? "–" : value).Replace("\n", "<br>")).Append("</td></tr>\n");
                html.Append("</table>\n</section>\n");
            }
            return html.Append("</main>\n</body>\n</html>\n").ToString();
        }

        // Namen können überall auftauchen, zum Beispiel in Pfaden des PC-Checks.
        public static IReadOnlyList<PcReportSection> Redact(
            IEnumerable<PcReportSection> sections, IEnumerable<string> identifiers, string replacement)
        {
            string[] secrets = identifiers.Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim()).Where(value => value.Length >= 3)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(value => value.Length).ToArray();
            string Clean(string text)
            {
                text = UserFolder.Replace(text, match => match.Groups[1].Value + replacement);
                foreach (string secret in secrets)
                    text = Regex.Replace(text, $@"(?<!\w){Regex.Escape(secret)}(?!\w)", _ => replacement, RegexOptions.IgnoreCase);
                return text;
            }
            return sections.Select(section => section with
            {
                Rows = section.Rows.Select(row => (Clean(row.Label ?? ""), Clean(row.Value ?? ""))).ToList()
            }).ToList();
        }

        private static string Encode(string? value) => WebUtility.HtmlEncode((value ?? "").Replace("\r", ""));
    }
}
