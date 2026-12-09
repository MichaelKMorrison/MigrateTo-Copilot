using System.IO.Compression;
using System.Security;
using System.Text;

namespace MigrateToCopilot.Core;

/// <summary>Minimal dependency-free .xlsx writer: multiple sheets, bold header row, frozen header, autofilter, column widths.</summary>
public sealed class XlsxWriter
{
    public sealed class Sheet
    {
        public string Name { get; }
        public List<object?[]> Rows { get; } = new();
        public double[]? Widths { get; set; }
        public bool HeaderRow { get; set; } = true;
        public Sheet(string name) => Name = name.Length > 31 ? name[..31] : name;
        public Sheet Add(params object?[] cells) { Rows.Add(cells); return this; }
    }

    private readonly List<Sheet> _sheets = new();
    public Sheet AddSheet(string name) { var s = new Sheet(name); _sheets.Add(s); return s; }

    public void Save(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Put(string name, string content)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
            w.Write(content);
        }

        var ct = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
        for (int i = 1; i <= _sheets.Count; i++)
            ct.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
        ct.Append("</Types>");
        Put("[Content_Types].xml", ct.ToString());

        Put("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");

        var wb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
        var rels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (int i = 1; i <= _sheets.Count; i++)
        {
            wb.Append($"<sheet name=\"{Esc(_sheets[i - 1].Name)}\" sheetId=\"{i}\" r:id=\"rId{i}\"/>");
            rels.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
        }
        wb.Append("</sheets>");
        // Defined names for autofilters.
        var names = new StringBuilder();
        for (int i = 0; i < _sheets.Count; i++)
        {
            var s = _sheets[i];
            if (s.HeaderRow && s.Rows.Count > 1)
                names.Append($"<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"{i}\" hidden=\"1\">'{Esc(s.Name.Replace("'", "''"))}'!$A$1:${Col(MaxCols(s) - 1)}${s.Rows.Count}</definedName>");
        }
        if (names.Length > 0) wb.Append("<definedNames>").Append(names).Append("</definedNames>");
        wb.Append("</workbook>");
        rels.Append($"<Relationship Id=\"rId{_sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
        Put("xl/workbook.xml", wb.ToString());
        Put("xl/_rels/workbook.xml.rels", rels.ToString());

        // Styles: 0 default, 1 bold header with fill, 2 wrap text, 3 number #,##0, 4 currency-ish #,##0.00
        Put("xl/styles.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.00\"/></numFmts>" +
            "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1F4E79\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"5\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyAlignment=\"1\"><alignment wrapText=\"1\" vertical=\"top\"/></xf>" +
            "<xf numFmtId=\"3\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs>" +
            "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");

        for (int i = 0; i < _sheets.Count; i++) Put($"xl/worksheets/sheet{i + 1}.xml", SheetXml(_sheets[i]));
    }

    private static int MaxCols(Sheet s) => Math.Max(1, s.Rows.Count == 0 ? 1 : s.Rows.Max(r => r.Length));

    private static string SheetXml(Sheet s)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        if (s.HeaderRow && s.Rows.Count > 1)
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        if (s.Widths != null)
        {
            sb.Append("<cols>");
            for (int c = 0; c < s.Widths.Length; c++) sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{s.Widths[c]:0.##}\" customWidth=\"1\"/>");
            sb.Append("</cols>");
        }
        sb.Append("<sheetData>");
        for (int r = 0; r < s.Rows.Count; r++)
        {
            sb.Append($"<row r=\"{r + 1}\">");
            var row = s.Rows[r];
            bool header = s.HeaderRow && r == 0;
            for (int c = 0; c < row.Length; c++)
            {
                var v = row[c];
                if (v == null) continue;
                string refc = Col(c) + (r + 1);
                switch (v)
                {
                    case int or long or double or float or decimal when !header:
                        var num = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                        int style = v is decimal ? 4 : (num == Math.Floor(num) ? 3 : 0);
                        sb.Append($"<c r=\"{refc}\" s=\"{style}\"><v>{num.ToString(System.Globalization.CultureInfo.InvariantCulture)}</v></c>");
                        break;
                    case bool b when !header:
                        sb.Append($"<c r=\"{refc}\" t=\"inlineStr\"><is><t>{(b ? "Yes" : "No")}</t></is></c>");
                        break;
                    default:
                        var text = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        int st = header ? 1 : (text.Length > 60 ? 2 : 0);
                        sb.Append($"<c r=\"{refc}\" s=\"{st}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(Clean(text))}</t></is></c>");
                        break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (s.HeaderRow && s.Rows.Count > 1) sb.Append($"<autoFilter ref=\"A1:{Col(MaxCols(s) - 1)}{s.Rows.Count}\"/>");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    public static string Col(int index)
    {
        var s = "";
        for (int n = index + 1; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
        return s;
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? "";
    // Strip characters that are invalid in XML 1.0.
    private static string Clean(string s) => new(s.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20).ToArray());
}
