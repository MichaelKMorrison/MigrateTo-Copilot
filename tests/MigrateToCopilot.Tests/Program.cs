using MigrateToCopilot.Core;

// Dependency-free test runner: `dotnet run --project tests/MigrateToCopilot.Tests`. Exit code 1 on any failure.
int passed = 0, failed = 0;
void Test(string name, Action body)
{
    try { body(); passed++; Console.WriteLine("  PASS  " + name); }
    catch (Exception ex) { failed++; Console.WriteLine("  FAIL  " + name + "\n        " + ex.Message); }
}
void Eq<T>(T expected, T actual, string what = "")
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"{what} expected <{expected}> but got <{actual}>");
}
void True(bool cond, string what) { if (!cond) throw new Exception(what); }

const string OneRow = """
{"data":[{
  "user":{"type":"user","id":"user_1","email_address":"Dev@Contoso.com"},
  "chat_metrics":{"message_count":40,"distinct_skills_used_count":1,"distinct_connectors_used_count":1,"distinct_projects_used_count":2},
  "claude_code_metrics":{"core_metrics":{"distinct_session_count":12,"commit_count":30,"lines_of_code":{"added_count":900,"removed_count":10}}},
  "cowork_metrics":{"distinct_session_count":0,"distinct_skills_used_count":1},
  "office_metrics":{"excel":{"message_count":5,"distinct_session_count":1},"word":{"message_count":3,"distinct_session_count":1}},
  "web_search_count":4,"last_activity_date":"2026-12-01"
},{"rbac_group_id":"rbac_group_x","user":null,"chat_metrics":{"message_count":999}}],"next_page":null}
""";

Test("Parse flattens nested metrics and skips grouped rows", () =>
{
    var rows = ClaudeAnalyticsClient.Parse(OneRow);
    Eq(1, rows.Count, "row count");
    var a = rows[0];
    Eq("Dev@Contoso.com", a.Email);
    Eq(900.0, a.Get("claude_code_metrics.core_metrics.lines_of_code.added_count"), "nested path");
    Eq(12.0, a.Get("derived.code_sessions"), "code sessions");
    Eq(8.0, a.Get("derived.office_messages"), "office messages summed");
    Eq(2.0, a.Get("derived.office_sessions"), "office sessions summed");
    Eq(2.0, a.Get("derived.distinct_skills"), "skills chat+cowork");
    Eq(48.0, a.Get("derived.total_messages"), "total messages");
});

Test("Developer scores Keep; light chat user scores Move", () =>
{
    var s = new AppSettings();
    var dev = Analyzer.Score(ClaudeAnalyticsClient.Parse(OneRow)[0], s);
    Eq(Tier.Keep, dev.Tier, "dev tier");
    True(dev.Reasons.Any(r => r.Contains("Claude Code")), "dev reason mentions Claude Code");

    var chat = new ClaudeUserActivity { Email = "a@b.com" };
    chat.Metrics["chat_metrics.message_count"] = 120;
    ClaudeAnalyticsClient.Derive(chat.Metrics);
    var c = Analyzer.Score(chat, s);
    Eq(Tier.Move, c.Tier, "chat tier");
    Eq("Chat", c.PrimaryUse);
    Eq("Light", c.ActivityLevel);
});

Test("Inactive users are Move even with a feature hit", () =>
{
    var u = new ClaudeUserActivity { Email = "x@y.com" };
    u.Metrics["chat_metrics.message_count"] = 2;
    u.Metrics["chat_metrics.distinct_projects_used_count"] = 5;
    ClaudeAnalyticsClient.Derive(u.Metrics);
    var r = Analyzer.Score(u, new AppSettings());
    Eq(Tier.Move, r.Tier);
    Eq("Inactive", r.ActivityLevel);
});

Test("Review band sits between Move and Keep", () =>
{
    var u = new ClaudeUserActivity { Email = "r@y.com" };
    u.Metrics["chat_metrics.message_count"] = 300;
    u.Metrics["chat_metrics.distinct_projects_used_count"] = 4; // +2
    u.Metrics["chat_metrics.distinct_skills_used_count"] = 2;   // +2
    ClaudeAnalyticsClient.Derive(u.Metrics);
    var r = Analyzer.Score(u, new AppSettings());
    Eq(4, r.Score, "score");
    Eq(Tier.Review, r.Tier);
});

Test("Admin center CSV: quoted fields, + separated licenses, Copilot detection and exclusions", () =>
{
    var csv = "﻿\"Display name\",\"User principal name\",\"Department\",\"Licenses\",\"Block credential\"\r\n" +
              "\"Smith, Ann\",ann@contoso.com,Sales,\"Microsoft 365 E3+Microsoft 365 Copilot\",False\r\n" +
              "Bob,bob@contoso.com,IT,\"Microsoft 365 E3+Microsoft Copilot Studio\",False\r\n" +
              "Cy,cy@contoso.com,IT,Microsoft 365 Business Standard and Copilot,True\r\n";
    var d = LicenseCsvImporter.Parse(csv, new CopilotDetectionSettings(), 10);
    Eq(3, d.Users.Count, "users");
    Eq("Smith, Ann", d.Users[0].DisplayName);
    True(d.Users[0].HasCopilotLicense, "Ann has Copilot");
    True(!d.Users[1].HasCopilotLicense, "Copilot Studio is excluded");
    True(d.Users[2].HasCopilotLicense, "bundled 'and Copilot' SKU detected");
    True(!d.Users[2].AccountEnabled, "blocked account");
    Eq(2, d.CopilotSeatsAssigned ?? -1, "assigned");
    Eq(8, d.CopilotSeatsAvailable ?? -1, "available");
});

Test("Simple CSV with HasCopilot flag", () =>
{
    var d = LicenseCsvImporter.Parse("Email,HasCopilot\na@x.com,Yes\nb@x.com,no\n", new CopilotDetectionSettings());
    True(d.Users[0].HasCopilotLicense && !d.Users[1].HasCopilotLicense, "flags");
    Eq<int?>(null, d.CopilotSeatsPurchased, "no seats given");
});

Test("CSV without an email column gives a clear error", () =>
{
    try { LicenseCsvImporter.Parse("Name,Licenses\nA,E3\n", new CopilotDetectionSettings()); throw new Exception("no error"); }
    catch (InvalidDataException ex) { True(ex.Message.Contains("email column"), "message: " + ex.Message); }
});

Test("Graph SKU detection: part number, service plan prefix, exclusion, extra IDs", () =>
{
    var s = new CopilotDetectionSettings();
    True(CopilotDetector.IsCopilotSku("1", "Microsoft_365_Copilot", Array.Empty<string>(), s), "part number");
    True(CopilotDetector.IsCopilotSku("2", "SOME_BUNDLE", new[] { "M365_COPILOT_APPS" }, s), "service plan");
    True(!CopilotDetector.IsCopilotSku("3", "Microsoft_Copilot_Studio", new[] { "M365_COPILOT_X" }, new CopilotDetectionSettings { Exclude = new() { "Copilot_Studio" } }), "excluded");
    True(!CopilotDetector.IsCopilotSku("4", "SPE_E5", new[] { "EXCHANGE_S_ENTERPRISE" }, s), "E5 is not Copilot");
    s.ExtraSkuIds.Add("abc");
    True(CopilotDetector.IsCopilotSku("ABC", "WHATEVER", Array.Empty<string>(), s), "extra id");
});

Test("Opportunity classification and savings with license data", () =>
{
    var (json, lic) = SampleData.Generate(users: 80, seed: 7);
    var s = new AppSettings { ClaudeSeatMonthlyCost = 30, CopilotSeatMonthlyCost = 30 };
    var claude = ClaudeAnalyticsClient.Parse(json);
    var r = Analyzer.Analyze(claude, lic, s, "test", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 1));
    Eq(claude.Count, r.Users.Count, "all users scored");
    True(r.Users.Where(u => u.Opportunity == Opportunities.NewCopilotLicense).All(u => u.Tier == Tier.Move && u.HasCopilotLicense == false), "candidates are Move without Copilot");
    True(r.Users.Where(u => u.Opportunity == Opportunities.AlreadyOnCopilot).All(u => u.HasCopilotLicense == true), "already-on-copilot have licenses");
    Eq(4, r.Users.Count(u => u.Opportunity == Opportunities.NotInM365), "unmatched contractors");
    var e = r.Savings;
    Eq(e.CopilotLicensesNeeded, e.CopilotCoveredBySpareSeats + e.CopilotLicensesToBuy, "seat math");
    True(e.AnnualNet == e.MonthlyNet * 12, "annual = 12x monthly");
    True(r.Users.Select(u => (int)u.Tier).SequenceEqual(r.Users.Select(u => (int)u.Tier).OrderBy(t => t)), "sorted by tier");
});

Test("No license data: opportunity follows tier, license unknown", () =>
{
    var (json, _) = SampleData.Generate(users: 30);
    var r = Analyzer.Analyze(ClaudeAnalyticsClient.Parse(json), null, new AppSettings(), "t", new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1));
    True(r.Users.All(u => u.HasCopilotLicense == null), "license unknown");
    True(r.Users.Where(u => u.Tier == Tier.Move).All(u => u.Opportunity == Opportunities.NewCopilotLicense), "move -> candidate");
    Eq<decimal?>(null, r.Savings.MonthlyNet, "no costs -> no estimate");
});

Test("Pseudonymize hides names and emails everywhere", () =>
{
    var (json, lic) = SampleData.Generate(users: 20);
    var r = Analyzer.Analyze(ClaudeAnalyticsClient.Parse(json), lic, new AppSettings { PseudonymizeUsers = true }, "t", new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1));
    True(r.Users.All(u => u.Email.StartsWith("user-") && !u.DisplayName.Contains(' ')), "pseudonyms");
    var html = ReportWriter.Html(r);
    True(!html.Contains("@contoso.com"), "no emails in HTML");
});

Test("CSV escaping blocks formula injection and quotes commas", () =>
{
    Eq("'=SUM(A1)", Csv.Escape("=SUM(A1)"));
    Eq("\"a,b\"", Csv.Escape("a,b"));
    Eq("\"say \"\"hi\"\"\"", Csv.Escape("say \"hi\""));
});

Test("Excel column letters", () =>
{
    Eq("A", XlsxWriter.Col(0)); Eq("Z", XlsxWriter.Col(25)); Eq("AA", XlsxWriter.Col(26)); Eq("AD", XlsxWriter.Col(29));
});

Test("HTML report embeds data safely", () =>
{
    var (json, lic) = SampleData.Generate(users: 10);
    var r = Analyzer.Analyze(ClaudeAnalyticsClient.Parse(json), lic, new AppSettings(), "</script><b>x", new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1));
    var html = ReportWriter.Html(r);
    True(!html.Contains("/*__DATA__*/null"), "data injected");
    True(!html.Contains("</script><b>x"), "script-breaking text escaped");
});

Test("Writes all four report files", () =>
{
    var dir = Path.Combine(Path.GetTempPath(), "m2c-test-" + Guid.NewGuid().ToString("N"));
    var (json, lic) = SampleData.Generate(users: 15);
    var r = Analyzer.Analyze(ClaudeAnalyticsClient.Parse(json), lic, new AppSettings(), "t", new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1));
    var f = ReportWriter.WriteAll(r, dir);
    True(new[] { f.Html, f.Excel, f.Csv, f.Json }.All(File.Exists), "files exist");
    using (var zip = System.IO.Compression.ZipFile.OpenRead(f.Excel))
        True(zip.GetEntry("xl/worksheets/sheet2.xml") != null, "users sheet in xlsx");
    Directory.Delete(dir, true); // the workbook must be closed first on Windows
});

Test("Settings round-trip and defaults", () =>
{
    var p = Path.Combine(Path.GetTempPath(), "m2c-settings-" + Guid.NewGuid().ToString("N") + ".json");
    var s = AppSettings.LoadOrCreate(p);
    True(File.Exists(p), "created");
    True(!s.HasEntraClientId, "placeholder client id isn't valid");
    s.Rules[0].Points = 9; s.Save(p);
    Eq(9, AppSettings.LoadOrCreate(p).Rules[0].Points, "persisted");
    File.Delete(p);
});

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
