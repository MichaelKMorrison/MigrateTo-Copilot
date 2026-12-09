using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MigrateToCopilot.Core;

public sealed record ReportFiles(string Html, string Excel, string Csv, string Json);

/// <summary>Writes the HTML report, Excel workbook, CSV and JSON for an analysis.</summary>
public static class ReportWriter
{
    public static ReportFiles WriteAll(AnalysisResult r, string outputFolder, string baseName = "MigrateToCopilot-Report")
    {
        Directory.CreateDirectory(outputFolder);
        var stamp = r.GeneratedUtc.ToLocalTime().ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture);
        string P(string ext) => Path.Combine(outputFolder, $"{baseName}_{stamp}.{ext}");
        var files = new ReportFiles(P("html"), P("xlsx"), P("csv"), P("json"));
        File.WriteAllText(files.Html, Html(r), new UTF8Encoding(false));
        Excel(r).Save(files.Excel);
        File.WriteAllText(files.Csv, CsvText(r), new UTF8Encoding(true));
        File.WriteAllText(files.Json, JsonSerializer.Serialize(r, JsonOpts), new UTF8Encoding(false));
        return files;
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    // ---------- CSV ----------
    public static string CsvText(AnalysisResult r)
    {
        var sb = new StringBuilder();
        var cols = new List<string> { "Email", "Display name", "Department", "Job title", "Tier", "Score", "Opportunity", "Has Copilot license",
            "Copilot last activity", "Claude last activity", "Activity level", "Primary use", "Reasons" };
        cols.AddRange(Analyzer.ReportMetrics.Select(m => m.Label));
        sb.AppendLine(string.Join(',', cols.Select(Csv.Escape)));
        foreach (var u in r.Users)
        {
            var cells = new List<string?> { u.Email, u.DisplayName, u.Department, u.JobTitle, u.Tier.ToString(), u.Score.ToString(CultureInfo.InvariantCulture),
                u.Opportunity, u.HasCopilotLicense switch { true => "Yes", false => "No", _ => "Unknown" },
                u.CopilotLastActivity, u.ClaudeLastActivity, u.ActivityLevel, u.PrimaryUse, string.Join("; ", u.Reasons) };
            cells.AddRange(Analyzer.ReportMetrics.Select(m => u.KeyMetrics.GetValueOrDefault(m.Label).ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(string.Join(',', cells.Select(Csv.Escape)));
        }
        return sb.ToString();
    }

    // ---------- Excel ----------
    public static XlsxWriter Excel(AnalysisResult r)
    {
        var x = new XlsxWriter();
        var sum = x.AddSheet("Summary");
        sum.HeaderRow = false;
        sum.Widths = new[] { 42.0, 60.0 };
        sum.Add("MigrateTo-Copilot: Claude to Microsoft 365 Copilot opportunity report");
        sum.Add("Generated", r.GeneratedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        sum.Add("Usage period", $"{r.PeriodStart} to {r.PeriodEnd}");
        sum.Add("Claude data source", r.ClaudeSource);
        sum.Add("License data source", r.LicenseSource);
        sum.Add();
        sum.Add("Claude users analyzed", r.Users.Count);
        sum.Add("Move (good Copilot candidates)", r.Users.Count(u => u.Tier == Tier.Move));
        sum.Add("Review with user", r.Users.Count(u => u.Tier == Tier.Review));
        sum.Add("Keep on Claude", r.Users.Count(u => u.Tier == Tier.Keep));
        sum.Add();
        foreach (var g in r.Users.GroupBy(u => u.Opportunity).OrderByDescending(g => g.Count()))
            sum.Add(g.Key, g.Count());
        sum.Add();
        if (r.CopilotSeatsPurchased != null) sum.Add("Copilot seats purchased", r.CopilotSeatsPurchased);
        if (r.CopilotSeatsAvailable != null) sum.Add("Copilot seats unassigned", r.CopilotSeatsAvailable);
        sum.Add("Copilot licenses needed for candidates", r.Savings.CopilotLicensesNeeded);
        sum.Add("Covered by unassigned seats", r.Savings.CopilotCoveredBySpareSeats);
        sum.Add("Copilot licenses to buy", r.Savings.CopilotLicensesToBuy);
        sum.Add("Claude seats that could be freed", r.Savings.ClaudeSeatsFreed);
        if (r.Savings.MonthlyNet != null)
        {
            sum.Add($"Estimated net monthly change ({r.Savings.Currency})", r.Savings.MonthlyNet);
            sum.Add($"Estimated net annual change ({r.Savings.Currency})", r.Savings.AnnualNet);
        }
        if (r.Notes.Count > 0) { sum.Add(); sum.Add("Notes"); foreach (var n in r.Notes) sum.Add("", n); }

        var us = x.AddSheet("Users");
        var head = new List<object?> { "Email", "Display name", "Department", "Job title", "Tier", "Score", "Opportunity", "Has Copilot license",
            "Copilot last activity", "Claude last activity", "Activity level", "Primary use", "Why" };
        head.AddRange(Analyzer.ReportMetrics.Select(m => (object?)m.Label));
        us.Add(head.ToArray());
        foreach (var u in r.Users)
        {
            var row = new List<object?> { u.Email, u.DisplayName, u.Department, u.JobTitle, u.Tier.ToString(), u.Score, u.Opportunity,
                u.HasCopilotLicense switch { true => "Yes", false => "No", _ => "Unknown" }, u.CopilotLastActivity ?? "", u.ClaudeLastActivity ?? "",
                u.ActivityLevel, u.PrimaryUse, string.Join("; ", u.Reasons) };
            row.AddRange(Analyzer.ReportMetrics.Select(m => (object?)u.KeyMetrics.GetValueOrDefault(m.Label)));
            us.Add(row.ToArray());
        }
        us.Widths = new[] { 32.0, 22, 16, 22, 9, 7, 34, 11, 13, 13, 11, 14, 60 }.Concat(Analyzer.ReportMetrics.Select(_ => 12.0)).ToArray();

        var dep = x.AddSheet("By department");
        dep.Widths = new[] { 26.0, 10, 10, 10, 10, 18, 16 };
        dep.Add("Department", "Users", "Move", "Review", "Keep", "Copilot candidates", "Already on Copilot");
        foreach (var g in r.Users.GroupBy(u => string.IsNullOrEmpty(u.Department) ? "(none)" : u.Department).OrderByDescending(g => g.Count()))
            dep.Add(g.Key, g.Count(), g.Count(u => u.Tier == Tier.Move), g.Count(u => u.Tier == Tier.Review), g.Count(u => u.Tier == Tier.Keep),
                g.Count(u => u.Opportunity == Opportunities.NewCopilotLicense), g.Count(u => u.Opportunity == Opportunities.AlreadyOnCopilot));

        var rules = x.AddSheet("Scoring rules");
        rules.Widths = new[] { 18.0, 34, 10, 8, 50, 14 };
        rules.Add("Rule", "Metric", "Threshold", "Points", "Reason shown", "Users matched");
        foreach (var rule in r.Rules)
            rules.Add(rule.Name, rule.Metric, rule.Threshold, rule.Points, rule.Reason, r.FeatureAdoption.GetValueOrDefault(rule.Name));
        rules.Add();
        rules.Add("Tier", "Score range");
        rules.Add("Move", $"0 to {r.Tiers.MoveMaxScore}, or inactive (under {r.Tiers.InactiveMaxMessages} messages)");
        rules.Add("Review", $"{r.Tiers.MoveMaxScore + 1} to {r.Tiers.ReviewMaxScore}");
        rules.Add("Keep", $"{r.Tiers.ReviewMaxScore + 1} or more");

        if (r.CopilotSkus.Count > 0)
        {
            var sk = x.AddSheet("Copilot SKUs");
            sk.Widths = new[] { 40.0, 38, 11, 11, 11 };
            sk.Add("SKU part number", "SKU ID", "Purchased", "Assigned", "Unassigned");
            foreach (var s in r.CopilotSkus) sk.Add(s.SkuPartNumber, s.SkuId, s.Purchased, s.Assigned, s.Available);
        }
        return x;
    }

    // ---------- HTML ----------
    public static string Html(AnalysisResult r)
    {
        var json = JsonSerializer.Serialize(new
        {
            r.GeneratedUtc, r.ClaudeSource, r.LicenseSource, r.PeriodStart, r.PeriodEnd, r.CopilotSeatsPurchased, r.CopilotSeatsAvailable,
            r.Savings, r.Rules, r.Tiers, r.FeatureAdoption, r.Notes, r.Pseudonymized,
            CopilotSkus = r.CopilotSkus,
            MetricLabels = Analyzer.ReportMetrics.Select(m => m.Label),
            Users = r.Users,
            HasLicenseData = r.LicenseSource != "None (Claude usage only)",
        }, JsonOpts).Replace("</", "<\\/");
        return HtmlTemplate.Page.Replace("/*__DATA__*/null", json);
    }
}
