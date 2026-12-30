using System.Text;

namespace MedicalStore.Core;

public static class Csv
{
    public const string Header = "id;name;category;price;stock;description;prescription;brand;registration;form;min_stock;expiry";

    /// <summary>CSV dengan pemisah ; atau , (mendukung tanda kutip).</summary>
    public static List<string[]> Parse(string text)
    {
        text = text.TrimStart('\uFEFF');
        var first = text.Split('\n')[0];
        var sep = first.Count(c => c == ';') >= first.Count(c => c == ',') ? ';' : ',';
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString().TrimEnd('\r')); cell.Clear();
                if (row.Any(x => x.Length > 0)) rows.Add([.. row]);
                row.Clear();
            }
            else cell.Append(c);
        }
        row.Add(cell.ToString().TrimEnd('\r'));
        if (row.Any(x => x.Length > 0)) rows.Add([.. row]);
        return rows;
    }

    public static List<ImportRow> ReadProducts(string text)
    {
        var rows = Parse(text);
        if (rows.Count < 2) throw new StoreException("File CSV kosong.");
        var head = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        if (!head.Contains("id")) throw new StoreException("Kolom wajib 'id' tidak ada. Gunakan template CSV.");
        return rows.Skip(1).Select((r, n) =>
        {
            string? Get(string name) => head.IndexOf(name) is var i && i >= 0 && i < r.Length && r[i].Trim().Length > 0 ? r[i].Trim() : null;
            long? Number(string name) => Get(name) is not { } v ? null :
                long.TryParse(v, out var x) ? x : throw new StoreException($"Baris {n + 1}: kolom {name} harus angka bulat tanpa titik.");
            var rx = Get("prescription")?.ToLowerInvariant();
            return new ImportRow(Get("id"), Get("name"), Get("category"), Number("price"), Number("stock"), Get("description"),
                rx is null ? null : rx is "1" or "ya" or "true", Get("brand"), Get("registration"), Get("form"), Number("min_stock"), Get("expiry"));
        }).ToList();
    }

    public static string Write(IEnumerable<string[]> rows) => "\uFEFF" + string.Concat(rows.Select(r => string.Join(';', r.Select(cell =>
    {
        // cegah rumus dijalankan saat dibuka di Excel
        var safe = cell.Length > 0 && "=+-@".Contains(cell[0]) && !long.TryParse(cell, out _) ? "'" + cell : cell;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    })) + "\r\n"));
}

/// <summary>PDF teks sederhana (A4 mendatar, huruf Courier).</summary>
public static class Pdf
{
    public static byte[] Write(string title, IReadOnlyList<string[]> rows)
    {
        var columns = rows.Count > 0 ? rows[0].Length : 1;
        var widths = Enumerable.Range(0, columns).Select(i => Math.Min(40, rows.Max(r => r[i].Length))).ToArray();
        var lines = rows.Select(r => string.Join("  ", r.Select((c, i) =>
            (c.Length > widths[i] ? c[..widths[i]] : c).Replace('\n', ' ').PadRight(widths[i])))).ToList();
        var pages = lines.Chunk(52).ToList();
        if (pages.Count == 0) pages.Add([]);

        static string Escape(string s) => new string(s.Select(c => c is >= ' ' and <= 'ÿ' ? c : '?').ToArray())
            .Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        var size = Math.Min(9.0, 780.0 / (Math.Max(1, lines.Count == 0 ? 1 : lines.Max(l => l.Length)) * 0.6))
            .ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        var objects = new List<string> { "<< /Type /Catalog /Pages 2 0 R >>", "", "<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>" };
        var kids = new List<string>();
        for (var p = 0; p < pages.Count; p++)
        {
            var body = new StringBuilder($"BT /F1 12 Tf 30 560 Td ({Escape(title)} - halaman {p + 1}/{pages.Count}) Tj /F1 {size} Tf 0 -20 Td 10 TL ");
            foreach (var line in pages[p]) body.Append($"({Escape(line)}) Tj T* ");
            body.Append("ET");
            var page = objects.Count + 1;
            kids.Add($"{page} 0 R");
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >> >> /Contents {page + 1} 0 R >>");
            objects.Add($"<< /Length {body.Length} >>\nstream\n{body}\nendstream");
        }
        objects[1] = $"<< /Type /Pages /Kids [{string.Join(' ', kids)}] /Count {kids.Count} >>";

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) pdf.Append($"{o:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(pdf.ToString());
    }
}
