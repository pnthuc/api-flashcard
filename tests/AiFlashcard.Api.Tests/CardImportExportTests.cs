using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using Xunit;

namespace AiFlashcard.Api.Tests;

public class CardImportExportTests
{
    private readonly CardImportExportService _service = new();

    [Fact]
    public void ParseImport_CsvWithQuotesAndHeader_ParsesCorrectly()
    {
        var csv = """
        Question,Answer,Hint,Explanation,Tags
        "What is O(1) lookup structure?","Hash Table, using buckets","Think hashing","Average case O(1)","dsa;hashtable"
        "Second Question","Line 1 ""quoted"" answer","","","algorithms"
        "IncompleteRowOnlyQuestion"
        """;

        var (cards, skipped, warnings) = _service.ParseImport(csv, "csv", ["imported"]);

        Assert.Equal(2, cards.Count);
        Assert.Equal(1, skipped);
        Assert.Single(warnings);
        Assert.Equal("Hash Table, using buckets", cards[0].Answer);
        Assert.Contains("dsa", cards[0].Tags);
        Assert.Contains("imported", cards[0].Tags);
        Assert.Equal("Line 1 \"quoted\" answer", cards[1].Answer);
    }

    [Fact]
    public void ParseImport_AnkiTsvWithDirectives_ParsesCorrectly()
    {
        var anki = "#separator:tab\n#html:false\n#deck:OS Exam\nPage Fault\tTrap when page not in RAM\tMMU interrupt\tos memory\nMutex\tMutual exclusion lock\t\tsync";

        var (cards, skipped, _) = _service.ParseImport(anki, "auto");

        Assert.Equal(2, cards.Count);
        Assert.Equal(0, skipped);
        Assert.Equal("Page Fault", cards[0].Question);
        Assert.Equal("MMU interrupt", cards[0].Hint);
        Assert.Contains("os", cards[0].Tags);
        Assert.Contains("memory", cards[0].Tags);
    }

    [Fact]
    public void ExportCsvAndAnki_RoundTripsCleanly()
    {
        var source = new List<Flashcard>
        {
            new()
            {
                Question = "CAP Theorem",
                Answer = "Consistency, Availability, Partition Tolerance",
                Hint = "Pick 2 under partition",
                Explanation = "Distributed systems trade-off",
                Tags = ["distributed", "system-design"]
            }
        };

        var exportedCsv = _service.ExportToCsv(source);
        var (reimportedCsv, skippedCsv, _) = _service.ParseImport(exportedCsv, "csv");
        Assert.Single(reimportedCsv);
        Assert.Equal(0, skippedCsv);
        Assert.Equal("CAP Theorem", reimportedCsv[0].Question);
        Assert.Contains("system-design", reimportedCsv[0].Tags);

        var exportedAnki = _service.ExportToAnkiTsv(source, "System Design");
        Assert.Contains("#separator:tab", exportedAnki);
        var (reimportedAnki, _, _) = _service.ParseImport(exportedAnki, "anki");
        Assert.Single(reimportedAnki);
        Assert.Equal("CAP Theorem", reimportedAnki[0].Question);
    }
}
