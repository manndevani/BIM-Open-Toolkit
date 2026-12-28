using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace BimOpenToolkit.Core
{
    public sealed class SheetData
    {
        public SheetData(string name, bool hidden = false) { Name = name; Hidden = hidden; }
        public string Name { get; }
        public bool Hidden { get; }
        public List<string[]> Rows { get; } = new List<string[]>();
        public void Add(params string?[] cells) => Rows.Add(cells.Select(c => c ?? "").ToArray());
    }

    /// <summary>Minimal .xlsx reader and writer. Every cell is written as text so Excel cannot
    /// turn "1-2" into a date or drop leading zeros.</summary>
    public static class Xlsx
    {
        public const int MaxCellLength = 32767;
        public const int MaxRows = 1048576;
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>The form a value takes after a trip through a workbook.</summary>
        public static string Normalize(string? value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var text = value!.Replace("\r\n", "\n").Replace('\r', '\n');
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (XmlConvert.IsXmlChar(text[i])) sb.Append(text[i]);
                else if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i]))
                    sb.Append(text[i]).Append(text[++i]);
            }
            if (sb.Length > MaxCellLength)
                sb.Length = char.IsHighSurrogate(sb[MaxCellLength - 1]) ? MaxCellLength - 1 : MaxCellLength;
            return sb.ToString();
        }

        public static void Write(string path, params SheetData[] sheets)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sheetNames = sheets.Select(s => SheetName(s.Name, names)).ToList();
            foreach (var s in sheets)
                if (s.Rows.Count > MaxRows)
                    throw new InvalidOperationException($"'{s.Name}' has {s.Rows.Count:N0} rows; Excel allows {MaxRows:N0}.");

            using (var file = File.Create(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Part(zip, "[Content_Types].xml", w =>
                {
                    w.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
                    Element(w, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
                    Element(w, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
                    const string type = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
                    Element(w, "Override", ("PartName", "/xl/workbook.xml"), ("ContentType", type + "sheet.main+xml"));
                    Element(w, "Override", ("PartName", "/xl/styles.xml"), ("ContentType", type + "styles+xml"));
                    for (var i = 1; i <= sheets.Length; i++)
                        Element(w, "Override", ("PartName", $"/xl/worksheets/sheet{i}.xml"), ("ContentType", type + "worksheet+xml"));
                    w.WriteEndElement();
                });
                Part(zip, "_rels/.rels", w =>
                {
                    w.WriteStartElement("Relationships", PackageRel.NamespaceName);
                    Element(w, "Relationship", ("Id", "rId1"), ("Type", Rel.NamespaceName + "/officeDocument"), ("Target", "xl/workbook.xml"));
                    w.WriteEndElement();
                });
                Part(zip, "xl/_rels/workbook.xml.rels", w =>
                {
                    w.WriteStartElement("Relationships", PackageRel.NamespaceName);
                    for (var i = 1; i <= sheets.Length; i++)
                        Element(w, "Relationship", ("Id", $"rId{i}"), ("Type", Rel.NamespaceName + "/worksheet"), ("Target", $"worksheets/sheet{i}.xml"));
                    Element(w, "Relationship", ("Id", "rIdStyles"), ("Type", Rel.NamespaceName + "/styles"), ("Target", "styles.xml"));
                    w.WriteEndElement();
                });
                Part(zip, "xl/workbook.xml", w =>
                {
                    w.WriteStartElement("workbook", Main.NamespaceName);
                    w.WriteAttributeString("xmlns", "r", null, Rel.NamespaceName);
                    w.WriteStartElement("sheets", Main.NamespaceName);
                    for (var i = 0; i < sheets.Length; i++)
                    {
                        w.WriteStartElement("sheet", Main.NamespaceName);
                        w.WriteAttributeString("name", sheetNames[i]);
                        w.WriteAttributeString("sheetId", (i + 1).ToString(CultureInfo.InvariantCulture));
                        if (sheets[i].Hidden) w.WriteAttributeString("state", "hidden");
                        w.WriteAttributeString("id", Rel.NamespaceName, $"rId{i + 1}");
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                    w.WriteEndElement();
                });
                using (var s = new StreamWriter(zip.CreateEntry("xl/styles.xml").Open(), new UTF8Encoding(false)))
                    s.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?><styleSheet xmlns=\"" + Main + "\">" +
                            "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                            "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
                            "<borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs>" +
                            "<cellXfs count=\"3\"><xf/><xf numFmtId=\"49\" applyNumberFormat=\"1\"/><xf numFmtId=\"49\" fontId=\"1\" applyNumberFormat=\"1\" applyFont=\"1\"/></cellXfs></styleSheet>");
                for (var i = 0; i < sheets.Length; i++)
                {
                    var data = sheets[i];
                    Part(zip, $"xl/worksheets/sheet{i + 1}.xml", w => WriteSheet(w, data));
                }
            }
        }

        private static void WriteSheet(XmlWriter w, SheetData data)
        {
            var ns = Main.NamespaceName;
            var columns = data.Rows.Count == 0 ? 0 : data.Rows.Max(r => r.Length);
            w.WriteStartElement("worksheet", ns);
            w.WriteRaw("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            if (columns > 0)
            {
                w.WriteStartElement("cols", ns);
                for (var c = 0; c < columns; c++)
                {
                    var width = Math.Min(60, 3 + data.Rows.Take(200).Max(r => c < r.Length ? r[c].Length : 0));
                    // style=1 keeps cells the user adds later as text too
                    Element(w, "col", ("min", $"{c + 1}"), ("max", $"{c + 1}"), ("width", $"{width}"), ("style", "1"), ("customWidth", "1"));
                }
                w.WriteEndElement();
            }
            w.WriteStartElement("sheetData", ns);
            for (var r = 0; r < data.Rows.Count; r++)
            {
                w.WriteStartElement("row", ns);
                w.WriteAttributeString("r", $"{r + 1}");
                for (var c = 0; c < data.Rows[r].Length; c++)
                {
                    var text = Normalize(data.Rows[r][c]);
                    w.WriteStartElement("c", ns);
                    w.WriteAttributeString("r", ColumnName(c) + (r + 1));
                    w.WriteAttributeString("s", r == 0 ? "2" : "1");
                    if (text.Length > 0)
                    {
                        w.WriteAttributeString("t", "inlineStr");
                        w.WriteStartElement("is", ns);
                        w.WriteStartElement("t", ns);
                        w.WriteAttributeString("xml", "space", null, "preserve");
                        w.WriteString(EscapeControl(text));
                        w.WriteEndElement();
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            }
            w.WriteEndElement();
            if (data.Rows.Count > 1 && columns > 0)
                Element(w, "autoFilter", ("ref", $"A1:{ColumnName(columns - 1)}{data.Rows.Count}"));
            w.WriteEndElement();
        }

        public static List<SheetData> Read(string path)
        {
            // FileShare.ReadWrite: the workbook is often still open in Excel.
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var workbook = Load(zip, "xl/workbook.xml") ?? throw new InvalidDataException("This is not an Excel .xlsx workbook.");
                var rels = Load(zip, "xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException("The workbook is damaged.");
                var targets = rels.Root!.Elements(PackageRel + "Relationship")
                    .ToDictionary(e => (string)e.Attribute("Id")!, e => (string)e.Attribute("Target")!);
                var shared = Load(zip, "xl/sharedStrings.xml")?.Root!.Elements(Main + "si").Select(RichText).ToList() ?? new List<string>();

                var result = new List<SheetData>();
                foreach (var sheet in workbook.Descendants(Main + "sheet"))
                {
                    var target = targets[(string)sheet.Attribute(Rel + "id")!];
                    var part = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
                    var data = new SheetData((string)sheet.Attribute("name")!, (string?)sheet.Attribute("state") == "hidden");
                    var xml = Load(zip, part);
                    if (xml != null) ReadRows(xml, shared, data);
                    result.Add(data);
                }
                return result;
            }
        }

        private static void ReadRows(XDocument xml, List<string> shared, SheetData data)
        {
            foreach (var row in xml.Descendants(Main + "row"))
            {
                var rowNumber = (int?)row.Attribute("r") ?? data.Rows.Count + 1;
                while (data.Rows.Count < rowNumber - 1) data.Rows.Add(new string[0]);
                var cells = new List<string>();
                foreach (var cell in row.Elements(Main + "c"))
                {
                    var reference = (string?)cell.Attribute("r");
                    var column = reference == null ? cells.Count : ColumnIndex(reference);
                    while (cells.Count <= column) cells.Add("");
                    cells[column] = CellText(cell, shared);
                }
                data.Rows.Add(cells.ToArray());
            }
        }

        private static string CellText(XElement cell, List<string> shared)
        {
            var value = (string?)cell.Element(Main + "v") ?? "";
            switch ((string?)cell.Attribute("t"))
            {
                case "s": return shared[int.Parse(value, CultureInfo.InvariantCulture)];
                case "inlineStr": return RichText(cell.Element(Main + "is")!);
                case "b": return value == "1" ? "Yes" : "No";
                case "str": case "e": return UnescapeControl(value);
                default:
                    // Excel stores 0.1+0.2 style noise at 17 digits; show what the user typed.
                    return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                        ? d.ToString("0.##############", CultureInfo.CurrentCulture) : value;
            }
        }

        // "rPh" holds phonetic guides, which are not part of the text.
        private static string RichText(XElement e) => UnescapeControl(string.Concat(
            e.Descendants(Main + "t").Where(t => t.Parent!.Name != Main + "rPh").Select(t => t.Value)));

        // Excel reads _xHHHH_ in text as an escaped character, so a literal one must be escaped.
        private static string EscapeControl(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "_(?=x[0-9A-Fa-f]{4}_)", "_x005F_");

        private static string UnescapeControl(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "_x([0-9A-Fa-f]{4})_",
                m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString()).Replace("\r\n", "\n");

        private static XDocument? Load(ZipArchive zip, string name)
        {
            var entry = zip.GetEntry(name);
            if (entry == null) return null;
            using (var stream = entry.Open()) return XDocument.Load(stream, LoadOptions.PreserveWhitespace);
        }

        private static void Part(ZipArchive zip, string name, Action<XmlWriter> write)
        {
            using (var stream = zip.CreateEntry(name).Open())
            using (var w = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
                write(w);
        }

        private static void Element(XmlWriter w, string name, params (string Key, string Value)[] attributes)
        {
            w.WriteStartElement(name); // inherits the default namespace
            foreach (var a in attributes) w.WriteAttributeString(a.Key, a.Value);
            w.WriteEndElement();
        }

        public static string ColumnName(int index)
        {
            var name = "";
            for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
            return name;
        }

        public static int ColumnIndex(string reference)
        {
            var n = 0;
            foreach (var ch in reference.TakeWhile(char.IsLetter)) n = n * 26 + char.ToUpperInvariant(ch) - 'A' + 1;
            return n - 1;
        }

        private static string SheetName(string name, HashSet<string> used)
        {
            var clean = new string(name.Select(c => "[]:*?/\\'".IndexOf(c) >= 0 ? ' ' : c).ToArray()).Trim();
            if (clean.Length == 0) clean = "Sheet";
            if (clean.Length > 31) clean = clean.Substring(0, 31);
            var candidate = clean;
            for (var i = 2; !used.Add(candidate); i++)
            {
                var suffix = $" ({i})";
                candidate = clean.Substring(0, Math.Min(clean.Length, 31 - suffix.Length)) + suffix;
            }
            return candidate;
        }
    }
}
