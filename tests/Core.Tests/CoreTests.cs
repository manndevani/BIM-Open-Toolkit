using System.Globalization;
using System.IO.Compression;
using BimOpenToolkit.Core;
using Xunit;

public class CoreTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");

    [Theory]
    [InlineData(null, "")]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("6\" pipe", "\"6\"\" pipe\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    public void Csv_escapes(string? input, string expected) => Assert.Equal(expected, Csv.Escape(input));

    [Fact]
    public void Xlsx_round_trips_awkward_text()
    {
        var path = Temp();
        var values = new[] { "007", "1-2", "a,\"b\"", "line1\nline2", "  spaced ", "", "=SUM(A1)", "ü 管 😀", "_x0041_", "<&>" };
        var sheet = new SheetData("Data: 1/2");
        sheet.Add("h1", "h2");
        sheet.Add(values);
        Xlsx.Write(path, sheet, new SheetData("schema", hidden: true));
        var read = Xlsx.Read(path);
        Assert.Equal(values, read[0].Rows[1]);
        Assert.Equal("Data  1 2", read[0].Name);
        Assert.True(read[1].Hidden);
        File.Delete(path);
    }

    [Fact]
    public void Xlsx_strips_characters_excel_cannot_hold()
    {
        Assert.Equal("ab\nc", Xlsx.Normalize("a\u0001b\r\nc"));
        Assert.Equal(Xlsx.MaxCellLength, Xlsx.Normalize(new string('x', 40000)).Length);
    }

    [Fact]
    public void Xlsx_reads_files_saved_by_excel()
    {
        // Shared strings, rich text, numbers, booleans, a skipped cell and a skipped row.
        var path = Temp();
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            void Add(string name, string xml) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(xml); }
            Add("xl/workbook.xml", $"<workbook xmlns='{ns}' xmlns:r='{r}'><sheets><sheet name='S' sheetId='1' r:id='rId9'/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId9' Target='/xl/worksheets/sheet7.xml' Type='x'/></Relationships>");
            Add("xl/sharedStrings.xml", $"<sst xmlns='{ns}'><si><t>one</t></si><si><r><t>ri</t></r><r><t>ch</t></r></si></sst>");
            Add("xl/worksheets/sheet7.xml", $"<worksheet xmlns='{ns}'><sheetData><row r='1'><c r='A1' t='s'><v>0</v></c><c r='C1' t='s'><v>1</v></c></row>" +
                "<row r='3'><c r='B3'><v>0.30000000000000004</v></c><c r='C3' t='b'><v>1</v></c></row></sheetData></worksheet>");
        }
        var old = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var rows = Xlsx.Read(path).Single().Rows;
            Assert.Equal(new[] { "one", "", "rich" }, rows[0]);
            Assert.Empty(rows[1]);
            Assert.Equal(new[] { "", "0.3", "Yes" }, rows[2]);
        }
        finally { CultureInfo.CurrentCulture = old; File.Delete(path); }
    }

    [Theory]
    [InlineData(0, "A")] [InlineData(25, "Z")] [InlineData(26, "AA")] [InlineData(701, "ZZ")] [InlineData(702, "AAA")]
    public void Column_names(int index, string name)
    {
        Assert.Equal(name, Xlsx.ColumnName(index));
        Assert.Equal(index, Xlsx.ColumnIndex(name + "12"));
    }

    [Fact]
    public void Template_fills_known_tokens_and_keeps_unknown_visible() =>
        Assert.Equal("A101_Plan_{Oops}", NameTemplate.Render("{Number}_{ Name }_{Oops}",
            t => t switch { "Number" => "A101", "Name" => "Plan", _ => null }));

    [Theory]
    [InlineData("A/1: Plan?", "A-1- Plan-")] [InlineData("name. ", "name")] [InlineData("", "Unnamed")] [InlineData("con", "_con")]
    public void File_names_are_safe(string input, string expected) => Assert.Equal(expected, FileNames.Sanitize(input));

    [Fact]
    public void File_names_do_not_collide()
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Assert.Equal("Plan", FileNames.MakeUnique("Plan", used));
        Assert.Equal("plan (2)", FileNames.MakeUnique("plan", used));
    }

    [Fact]
    public void Ids_parse_from_pasted_text() =>
        Assert.Equal(new[] { "123", "abc-0001", "9" }, IdParser.Parse(" 123, \"abc-0001\";\r\n9 123"));

    private static RenameItem[] Sheets(params string[] n) => n.Select((x, i) => new RenameItem(i, x)).ToArray();

    [Fact]
    public void Renumber_can_shift_into_names_being_freed()
    {
        var items = Sheets("101", "102", "103");
        var rows = RenamePlan.Build(items, items, new RenameRule { NumberFrom = "102" }, true, RenamePlan.RevitForbidden);
        Assert.Equal(new[] { "102", "103", "104" }, rows.Select(r => r.NewName));
        Assert.All(rows, r => Assert.True(r.CanApply));
    }

    [Fact]
    public void Rename_blocks_chain_when_target_is_taken()
    {
        // 103 is not selected, so 102 cannot move, so 101 cannot take 102 either.
        var all = Sheets("101", "102", "103");
        var rows = RenamePlan.Build(all.Take(2), all, new RenameRule { NumberFrom = "102" }, true, "");
        Assert.All(rows, r => Assert.Equal("Already in use", r.Problem));
    }

    [Fact]
    public void Rename_scopes_allow_same_name_in_different_view_types()
    {
        var all = new[] { new RenameItem(1, "L1", "Floor"), new RenameItem(2, "Level 1", "Ceiling") };
        var rows = RenamePlan.Build(all.Take(1), all, new RenameRule { Find = "L1", Replace = "Level 1" }, true, "");
        Assert.True(rows[0].CanApply);
    }

    [Fact]
    public void Rename_flags_empty_and_forbidden()
    {
        var items = Sheets("abc", "x");
        Assert.Equal("Name would be empty", RenamePlan.Build(items, items, new RenameRule { Find = "abc" }, false, "")[0].Problem);
        Assert.Contains("does not allow", RenamePlan.Build(items, items, new RenameRule { Suffix = ":" }, false, RenamePlan.RevitForbidden)[0].Problem);
    }

    [Fact]
    public void Rename_rule_features()
    {
        Assert.Equal("P-007-S", new RenameRule { NumberFrom = "001", Step = 3, Prefix = "P-", Suffix = "-S" }.Apply("z", 2));
        Assert.Equal("LEVEL 2", new RenameRule { Find = @"L(\d)", Replace = "Level $1", UseRegex = true, Case = TextCase.Upper }.Apply("L2", 0));
        Assert.NotNull(new RenameRule { Find = "(", UseRegex = true }.Validate());
        Assert.NotNull(new RenameRule { NumberFrom = "A1" }.Validate());
        Assert.Null(new RenameRule { Find = "(" }.Validate());
    }

    [Fact]
    public void Groups_by_identity_not_label()
    {
        var groups = Grouping.By(new[] { (1, "Pipe"), (2, "Pipe"), (2, "Pipe"), (3, " ") }, x => x.Item1, x => x.Item2);
        Assert.Equal(new[] { "Pipe", "Pipe (2)", "Unnamed" }, groups.Select(g => g.Name));
        Assert.Equal(2, groups[0].Items.Count);
    }

    [Fact]
    public void Geo_offsets_match_known_degree_lengths()
    {
        // At 45 degrees one degree is 111,131.8 m of latitude and 78,846.8 m of longitude (WGS84).
        var p = Geo.Offset(45, 10, 78846.8, 111131.8);
        Assert.Equal(46, p.Latitude, 4);
        Assert.Equal(11, p.Longitude, 4);
    }

    [Fact]
    public void Health_status_thresholds()
    {
        Assert.Equal("Good", new HealthMetric("w", 5, 10, 20, "").Status);
        Assert.Equal("Watch", new HealthMetric("w", 10, 10, 20, "").Status);
        Assert.Equal("Needs attention", new HealthMetric("w", 20, 10, 20, "").Status);
        Assert.Equal("Info", new HealthMetric("w", 20, null, null, "").Status);
    }
}
