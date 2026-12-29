using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Spydersoft.SwingTrade.Api.Services.Holdings;

/// <summary>Turns a CSV or a named XLSX sheet into rows of cell text.</summary>
internal static class TableReaders
{
    private const long MaxPartBytes = 20 * 1024 * 1024;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static List<string[]> Csv(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content).TrimStart('\uFEFF');
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var i = 0;

        while (i < text.Length)
        {
            var c = text[i++];
            if (c == '"' && cell.Length == 0) i = ReadQuoted(text, i, cell);
            else if (c == ',') EndCell();
            else if (c == '\n') EndRow();
            else if (c != '\r') cell.Append(c);
        }

        // A last line without a line break.
        if (text.Length > 0 && text[^1] != '\n') EndRow();
        return rows;

        void EndCell()
        {
            row.Add(cell.ToString());
            cell.Clear();
        }

        void EndRow()
        {
            EndCell();
            rows.Add([.. row]);
            row.Clear();
        }
    }

    /// <summary>Appends the quoted text starting at <paramref name="i"/> and returns the index after its closing quote.</summary>
    private static int ReadQuoted(string text, int i, StringBuilder cell)
    {
        while (i < text.Length)
        {
            var c = text[i++];
            if (c == '"')
            {
                // A doubled quote is a literal one; a single quote ends the quoted part.
                if (i >= text.Length || text[i] != '"') return i;
                i++;
            }

            cell.Append(c);
        }

        return i;
    }

    /// <summary>Rows of the sheet with this name, or null when the workbook has no such sheet.</summary>
    public static List<string[]>? Sheet(byte[] content, string sheetName)
    {
        using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);

        var sheet = Part(zip, "xl/workbook.xml")?.Descendants(Main + "sheet")
            .FirstOrDefault(s => (string?)s.Attribute("name") == sheetName);
        if (sheet is null) return null;

        var relationId = (string?)sheet.Attribute(Relationships + "id");
        var target = Part(zip, "xl/_rels/workbook.xml.rels")?.Root?.Elements()
            .FirstOrDefault(r => (string?)r.Attribute("Id") == relationId)?.Attribute("Target")?.Value;
        if (target is null) return null;

        var strings = Part(zip, "xl/sharedStrings.xml")?.Root?.Elements(Main + "si")
            .Select(si => string.Concat(si.Descendants(Main + "t").Select(t => t.Value))).ToList() ?? [];

        var data = Part(zip, target.StartsWith('/') ? target[1..] : "xl/" + target);
        if (data is null) return null;

        var rows = new List<string[]>();
        foreach (var row in data.Descendants(Main + "row"))
        {
            var cells = new List<string>();
            foreach (var c in row.Elements(Main + "c"))
            {
                var column = Column((string?)c.Attribute("r")) ?? cells.Count;
                while (cells.Count < column) cells.Add(string.Empty);

                var value = c.Element(Main + "v")?.Value ?? string.Empty;
                cells.Add((string?)c.Attribute("t") switch
                {
                    "s" => strings[int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)],
                    "inlineStr" => string.Concat(c.Descendants(Main + "t").Select(t => t.Value)),
                    _ => value
                });
            }

            rows.Add([.. cells]);
        }

        return rows;
    }

    private static int? Column(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return null;

        var column = 0;
        foreach (var c in reference.TakeWhile(char.IsAsciiLetterUpper))
        {
            column = column * 26 + (c - 'A' + 1);
            if (column > 1000) throw new InvalidDataException("The sheet has too many columns.");
        }

        return column > 0 ? column - 1 : null;
    }

    private static XDocument? Part(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        if (entry is null) return null;
        // ZipArchive refuses to read past the declared length, so checking it bounds the decompressed size.
        if (entry.Length > MaxPartBytes) throw new InvalidDataException("The workbook is too large.");

        using var stream = entry.Open();
        return XDocument.Load(stream);
    }
}
