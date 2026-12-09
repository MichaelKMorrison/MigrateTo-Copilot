namespace MigrateToCopilot.Core;

public enum ClaudeSourceKind { Api, JsonFile, Demo }
public enum LicenseSourceKind { None, Graph, Csv, Demo }

/// <summary>Everything one run needs. Shared by the desktop app and the command line.</summary>
public sealed class RunOptions
{
    public ClaudeSourceKind ClaudeSource { get; set; } = ClaudeSourceKind.Demo;
    /// <summary>Held in memory only; never written to disk.</summary>
    public string? ClaudeApiKey { get; set; }
    public string? ClaudeJsonPath { get; set; }
    public LicenseSourceKind LicenseSource { get; set; } = LicenseSourceKind.None;
    public string? LicenseCsvPath { get; set; }
    public int? CopilotSeatsPurchased { get; set; }
    /// <summary>Returns a Microsoft Graph access token (interactive in the app, device code on the command line).</summary>
    public Func<bool, CancellationToken, Task<string>>? GraphTokenProvider { get; set; }
    public string OutputFolder { get; set; } = "";
    /// <summary>Save the raw Claude rollup JSON so the analysis can be re-run offline.</summary>
    public bool SaveClaudeJson { get; set; } = true;
}

public static class Pipeline
{
    public static async Task<(AnalysisResult Result, ReportFiles Files)> RunAsync(RunOptions o, AppSettings s, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var endExclusive = DateOnly.FromDateTime(DateTime.UtcNow); // today is excluded; data lags ~1 day
        var start = endExclusive.AddDays(-Math.Clamp(s.LookbackDays, 7, 366));
        string claudeJson, claudeLabel;
        LicenseData? demoLicenses = null;

        switch (o.ClaudeSource)
        {
            case ClaudeSourceKind.Api:
                progress?.Report($"Claude: reading usage from {start:yyyy-MM-dd} to {endExclusive.AddDays(-1):yyyy-MM-dd}");
                claudeJson = await new ClaudeAnalyticsClient(o.ClaudeApiKey ?? "").FetchRollupJsonAsync(start, endExclusive, progress, ct);
                claudeLabel = "Claude Enterprise Analytics API";
                if (o.SaveClaudeJson)
                {
                    Directory.CreateDirectory(o.OutputFolder);
                    var p = Path.Combine(o.OutputFolder, $"claude-activity_{start:yyyyMMdd}-{endExclusive.AddDays(-1):yyyyMMdd}.json");
                    await File.WriteAllTextAsync(p, claudeJson, ct);
                    progress?.Report("Claude: saved raw usage to " + Path.GetFileName(p));
                }
                break;
            case ClaudeSourceKind.JsonFile:
                claudeJson = await File.ReadAllTextAsync(o.ClaudeJsonPath ?? throw new ArgumentException("Choose a Claude activity JSON file."), ct);
                claudeLabel = "Saved Claude activity file (" + Path.GetFileName(o.ClaudeJsonPath) + ")";
                break;
            default:
                progress?.Report("Demo: generating sample data for a fictional company (Contoso)");
                (claudeJson, demoLicenses) = SampleData.Generate(periodEnd: endExclusive.AddDays(-1));
                claudeLabel = "Demo data (fictional)";
                break;
        }

        var claude = ClaudeAnalyticsClient.Parse(claudeJson);
        progress?.Report($"Claude: {claude.Count} users with activity data");

        LicenseData? lic = null;
        switch (o.LicenseSource)
        {
            case LicenseSourceKind.Graph:
                if (o.GraphTokenProvider == null) throw new InvalidOperationException("Microsoft 365 sign-in isn't available.");
                progress?.Report("Microsoft 365: signing in");
                var token = await o.GraphTokenProvider(s.IncludeCopilotUsage, ct);
                lic = await new GraphLicenseClient(token, s.CopilotDetection).LoadAsync(s.IncludeCopilotUsage, progress, ct);
                if (o.CopilotSeatsPurchased is int manual) lic.CopilotSeatsPurchased = manual;
                break;
            case LicenseSourceKind.Csv:
                lic = LicenseCsvImporter.Import(o.LicenseCsvPath ?? throw new ArgumentException("Choose a license CSV file."), s.CopilotDetection, o.CopilotSeatsPurchased);
                break;
            case LicenseSourceKind.Demo:
                lic = demoLicenses ?? SampleData.Generate().Licenses;
                break;
        }
        if (lic != null) progress?.Report($"Microsoft 365: {lic.Users.Count} users, {lic.Users.Count(u => u.HasCopilotLicense)} with Copilot");

        var result = Analyzer.Analyze(claude, lic, s, claudeLabel, start, endExclusive);
        progress?.Report($"Scored {result.Users.Count} users: {result.Users.Count(u => u.Tier == Tier.Move)} Move, " +
                         $"{result.Users.Count(u => u.Tier == Tier.Review)} Review, {result.Users.Count(u => u.Tier == Tier.Keep)} Keep");
        var files = ReportWriter.WriteAll(result, o.OutputFolder);
        progress?.Report("Reports written to " + o.OutputFolder);
        return (result, files);
    }
}
