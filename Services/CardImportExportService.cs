using System.Text;
using AiFlashcard.Api.Models;

namespace AiFlashcard.Api.Services;

public sealed record ParsedCardRow(
    string Question,
    string Answer,
    string? Hint,
    string? Explanation,
    List<string> Tags
);

public interface ICardImportExportService
{
    (List<ParsedCardRow> Cards, int SkippedCount, List<string> Warnings) ParseImport(
        string content,
        string format = "auto",
        IEnumerable<string>? defaultTags = null);

    string ExportToCsv(IEnumerable<Flashcard> cards);
    string ExportToAnkiTsv(IEnumerable<Flashcard> cards, string deckName);
    List<string> NormalizeTags(IEnumerable<string>? tags);
}

public sealed class CardImportExportService : ICardImportExportService
{
    public List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        if (tags is null) return [];

        return tags
            .SelectMany(t => (t ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries))
            .Select(t => t.Trim().ToLowerInvariant().Replace(' ', '-'))
            .Where(t => t.Length is > 0 and <= 40)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(15)
            .ToList();
    }

    public (List<ParsedCardRow> Cards, int SkippedCount, List<string> Warnings) ParseImport(
        string content,
        string format = "auto",
        IEnumerable<string>? defaultTags = null)
    {
        var warnings = new List<string>();
        var parsed = new List<ParsedCardRow>();
        int skipped = 0;

        if (string.IsNullOrWhiteSpace(content))
        {
            return (parsed, 0, ["Empty import content."]);
        }

        var baseTags = NormalizeTags(defaultTags);
        var normalizedFormat = (format ?? "auto").Trim().ToLowerInvariant();

        bool isAnkiOrTsv = normalizedFormat == "anki" || normalizedFormat == "tsv"
            || (normalizedFormat == "auto" && (content.Contains("#separator:tab", StringComparison.OrdinalIgnoreCase) || LooksLikeTsv(content)));

        var rows = isAnkiOrTsv ? ParseTsvRows(content) : ParseCsvRows(content);

        for (int i = 0; i < rows.Count; i++)
        {
            var cols = rows[i];
            if (cols.Count == 0 || cols.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            // Skip header row if detected on first non-empty record
            if (parsed.Count == 0 && skipped == 0 && IsHeaderRow(cols))
            {
                continue;
            }

            if (cols.Count < 2 || string.IsNullOrWhiteSpace(cols[0]) || string.IsNullOrWhiteSpace(cols[1]))
            {
                skipped++;
                warnings.Add($"Row {i + 1}: skipped (requires both Question and Answer).");
                continue;
            }

            var question = cols[0].Trim();
            var answer = cols[1].Trim();
            string? hint = cols.Count >= 3 && !string.IsNullOrWhiteSpace(cols[2]) ? cols[2].Trim() : null;
            string? explanation = null;
            var rowTags = new List<string>(baseTags);

            if (isAnkiOrTsv)
            {
                // Anki 3-col is commonly Front \t Back \t Tags; 4-col is Front \t Back \t Hint \t Tags
                if (cols.Count == 3 && hint is not null && !hint.Contains(' '))
                {
                    rowTags.AddRange(SplitTagField(hint));
                    hint = null;
                }
                else if (cols.Count >= 4)
                {
                    rowTags.AddRange(SplitTagField(cols[^1]));
                    if (cols.Count >= 5 && !string.IsNullOrWhiteSpace(cols[3]))
                    {
                        explanation = cols[3].Trim();
                    }
                }
            }
            else
            {
                if (cols.Count >= 4 && !string.IsNullOrWhiteSpace(cols[3]))
                {
                    explanation = cols[3].Trim();
                }
                if (cols.Count >= 5 && !string.IsNullOrWhiteSpace(cols[4]))
                {
                    rowTags.AddRange(SplitTagField(cols[4]));
                }
            }

            parsed.Add(new ParsedCardRow(
                question,
                answer,
                hint,
                explanation,
                NormalizeTags(rowTags)));
        }

        return (parsed, skipped, warnings);
    }

    public string ExportToCsv(IEnumerable<Flashcard> cards)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Question,Answer,Hint,Explanation,Tags");

        foreach (var c in cards)
        {
            sb.Append(EscapeCsv(c.Question)).Append(',')
              .Append(EscapeCsv(c.Answer)).Append(',')
              .Append(EscapeCsv(c.Hint ?? string.Empty)).Append(',')
              .Append(EscapeCsv(c.Explanation ?? string.Empty)).Append(',')
              .Append(EscapeCsv(string.Join(';', c.Tags)))
              .AppendLine();
        }

        return sb.ToString();
    }

    public string ExportToAnkiTsv(IEnumerable<Flashcard> cards, string deckName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#separator:tab");
        sb.AppendLine("#html:false");
        sb.AppendLine($"#deck:{deckName.Replace('\t', ' ').Replace('\n', ' ')}");
        sb.AppendLine("#tags column:4");

        foreach (var c in cards)
        {
            var front = SanitizeTsvField(c.Question);
            var back = string.IsNullOrWhiteSpace(c.Explanation)
                ? SanitizeTsvField(c.Answer)
                : $"{SanitizeTsvField(c.Answer)} — {SanitizeTsvField(c.Explanation)}";
            var hint = SanitizeTsvField(c.Hint ?? string.Empty);
            var tags = string.Join(' ', c.Tags.Select(t => t.Replace(' ', '-')));

            sb.Append(front).Append('\t')
              .Append(back).Append('\t')
              .Append(hint).Append('\t')
              .Append(tags)
              .AppendLine();
        }

        return sb.ToString();
    }

    private static bool LooksLikeTsv(string content)
    {
        using var reader = new StringReader(content);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            return line.Contains('\t');
        }
        return false;
    }

    private static bool IsHeaderRow(List<string> cols)
    {
        var first = cols[0].Trim().ToLowerInvariant();
        var second = cols.Count > 1 ? cols[1].Trim().ToLowerInvariant() : string.Empty;
        return (first is "question" or "front" or "term" or "câu hỏi")
            && (second is "answer" or "back" or "definition" or "đáp án");
    }

    private static IEnumerable<string> SplitTagField(string raw)
        => raw.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static List<List<string>> ParseTsvRows(string content)
    {
        var rows = new List<List<string>>();
        using var reader = new StringReader(content);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
                continue;

            rows.Add(line.Split('\t').ToList());
        }
        return rows;
    }

    private static List<List<string>> ParseCsvRows(string content)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentCell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char ch = content[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        currentCell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentCell.Append(ch);
                }
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    currentRow.Add(currentCell.ToString());
                    currentCell.Clear();
                }
                else if (ch == '\r')
                {
                    continue;
                }
                else if (ch == '\n')
                {
                    currentRow.Add(currentCell.ToString());
                    currentCell.Clear();
                    rows.Add(currentRow);
                    currentRow = [];
                }
                else
                {
                    currentCell.Append(ch);
                }
            }
        }

        if (currentCell.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentCell.ToString());
            rows.Add(currentRow);
        }

        return rows;
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    private static string SanitizeTsvField(string value)
        => value.Replace('\t', ' ').Replace("\r\n", " / ").Replace('\n', ' ');
}
