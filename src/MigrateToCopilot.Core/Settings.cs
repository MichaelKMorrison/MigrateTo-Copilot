using System.Text.Json;
using System.Text.Json.Serialization;

namespace MigrateToCopilot.Core;

/// <summary>A scoring rule: if a metric meets the threshold, the user earns points toward "Keep on Claude".</summary>
public sealed class ScoringRule
{
    public string Name { get; set; } = "";
    /// <summary>A flattened Analytics API path (e.g. cowork_metrics.distinct_session_count) or a derived.* metric.</summary>
    public string Metric { get; set; } = "";
    public double Threshold { get; set; }
    public int Points { get; set; }
    /// <summary>Plain-language reason shown in the report when the rule matches.</summary>
    public string Reason { get; set; } = "";
}

public sealed class TierSettings
{
    /// <summary>Scores at or below this value are "Move".</summary>
    public int MoveMaxScore { get; set; } = 1;
    /// <summary>Scores at or below this value (and above MoveMaxScore) are "Review". Higher scores are "Keep".</summary>
    public int ReviewMaxScore { get; set; } = 4;
    /// <summary>Users below this many total messages, with no agent or code sessions, count as inactive.</summary>
    public double InactiveMaxMessages { get; set; } = 10;
    public double LightMaxMessages { get; set; } = 200;
    public double ModerateMaxMessages { get; set; } = 1000;
}

public sealed class CopilotDetectionSettings
{
    /// <summary>Service plan name prefixes that mark a SKU as Microsoft 365 Copilot (Graph mode).</summary>
    public List<string> ServicePlanPrefixes { get; set; } = new() { "M365_COPILOT" };
    /// <summary>SKU part numbers containing any of these (case-insensitive) count as Copilot (Graph mode).</summary>
    public List<string> SkuPartNumberContains { get; set; } = new() { "Microsoft_365_Copilot", "COPILOT_FOR_BUSINESS", "M365_COPILOT" };
    /// <summary>License names containing any of these count as Copilot (CSV mode).</summary>
    public List<string> LicenseNameContains { get; set; } = new() { "Microsoft 365 Copilot", "Copilot for Microsoft 365", "Copilot Business", "and Copilot" };
    /// <summary>SKU part numbers or license names containing any of these are never counted as Copilot.</summary>
    public List<string> Exclude { get; set; } = new() { "Copilot Studio", "COPILOT_STUDIO", "Copilot Chat", "Copilot Credit" };
    /// <summary>Optional explicit SKU IDs (GUIDs) to treat as Copilot. When set, they're added to the matches above.</summary>
    public List<string> ExtraSkuIds { get; set; } = new();
}

public sealed class AppSettings
{
    /// <summary>Entra app registration (public client) used for "Connect to Microsoft 365".</summary>
    public string EntraClientId { get; set; } = "00000000-0000-0000-0000-000000000000";
    /// <summary>"organizations" lets admins from any work tenant sign in. Use a tenant ID to lock it to one tenant.</summary>
    public string EntraTenant { get; set; } = "organizations";
    public bool IncludeCopilotUsage { get; set; } = true;
    public int LookbackDays { get; set; } = 90;
    /// <summary>Monthly cost per Claude seat, used for the savings estimate. 0 hides the estimate.</summary>
    public decimal ClaudeSeatMonthlyCost { get; set; }
    /// <summary>Monthly cost per Microsoft 365 Copilot license. 0 hides the estimate.</summary>
    public decimal CopilotSeatMonthlyCost { get; set; }
    public string Currency { get; set; } = "USD";
    /// <summary>Replace names and emails with stable pseudonyms in every output.</summary>
    public bool PseudonymizeUsers { get; set; }
    public TierSettings Tiers { get; set; } = new();
    public CopilotDetectionSettings CopilotDetection { get; set; } = new();
    public List<ScoringRule> Rules { get; set; } = DefaultRules();

    public static List<ScoringRule> DefaultRules() => new()
    {
        new() { Name = "Claude Code", Metric = "derived.code_sessions", Threshold = 3, Points = 5, Reason = "Uses Claude Code for software development" },
        new() { Name = "Cowork", Metric = "derived.cowork_sessions", Threshold = 3, Points = 4, Reason = "Runs multi-step Cowork agent tasks" },
        new() { Name = "Claude Science", Metric = "derived.science_sessions", Threshold = 1, Points = 4, Reason = "Uses Claude Science for research work" },
        new() { Name = "Claude Design", Metric = "derived.design_sessions", Threshold = 3, Points = 3, Reason = "Uses Claude Design" },
        new() { Name = "Skills", Metric = "derived.distinct_skills", Threshold = 2, Points = 2, Reason = "Relies on Claude skills" },
        new() { Name = "Connectors", Metric = "derived.distinct_connectors", Threshold = 2, Points = 2, Reason = "Connects Claude to other apps and data" },
        new() { Name = "Plugins", Metric = "derived.distinct_plugins", Threshold = 1, Points = 1, Reason = "Uses Claude plugins" },
        new() { Name = "Projects", Metric = "derived.projects_used", Threshold = 3, Points = 2, Reason = "Works across several Claude Projects" },
        new() { Name = "Artifacts", Metric = "derived.artifacts", Threshold = 10, Points = 1, Reason = "Builds many artifacts (documents, apps, visuals)" },
        new() { Name = "Heavy chat", Metric = "derived.chat_messages", Threshold = 1000, Points = 1, Reason = "Very heavy chat use" },
    };

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public const string DefaultFileName = "MigrateToCopilot.settings.json";

    /// <summary>Loads settings from a file, creating it with defaults if it doesn't exist.</summary>
    public static AppSettings LoadOrCreate(string path)
    {
        if (File.Exists(path))
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions) ?? new AppSettings();
            if (loaded.Rules.Count == 0) loaded.Rules = DefaultRules();
            return loaded;
        }
        var s = new AppSettings();
        try { s.Save(path); } catch { /* read-only folder: run with defaults */ }
        return s;
    }

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));

    public bool HasEntraClientId =>
        Guid.TryParse(EntraClientId, out var g) && g != Guid.Empty;
}
