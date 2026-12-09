namespace MigrateToCopilot.Core;

/// <summary>One user's Claude activity over the lookback window, flattened from the Analytics API rollup.</summary>
public sealed class ClaudeUserActivity
{
    public string UserId { get; set; } = "";
    public string Email { get; set; } = "";
    public string? LastActivityDate { get; set; }
    /// <summary>Every numeric field from the API row, keyed by its dotted path, plus derived.* metrics.</summary>
    public Dictionary<string, double> Metrics { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public double Get(string key) => Metrics.TryGetValue(key, out var v) ? v : 0;
}

public sealed class M365User
{
    public string UserPrincipalName { get; set; } = "";
    public string? Mail { get; set; }
    public string? DisplayName { get; set; }
    public string? Department { get; set; }
    public string? JobTitle { get; set; }
    public bool AccountEnabled { get; set; } = true;
    public bool HasCopilotLicense { get; set; }
    public List<string> Licenses { get; set; } = new();
}

public sealed class LicenseSku
{
    public string SkuId { get; set; } = "";
    public string SkuPartNumber { get; set; } = "";
    public int Purchased { get; set; }
    public int Assigned { get; set; }
    public bool IsCopilot { get; set; }
    public int Available => Math.Max(0, Purchased - Assigned);
}

public sealed class CopilotUsageRecord
{
    public string UserPrincipalName { get; set; } = "";
    public string? LastActivityDate { get; set; }
}

/// <summary>Microsoft 365 data from either Graph or a CSV import.</summary>
public sealed class LicenseData
{
    public string Source { get; set; } = "";
    public List<M365User> Users { get; set; } = new();
    public List<LicenseSku> Skus { get; set; } = new();
    /// <summary>Null when Copilot usage wasn't collected.</summary>
    public Dictionary<string, CopilotUsageRecord>? CopilotUsage { get; set; }
    /// <summary>Copilot seats purchased. From Graph, or entered by the user in CSV mode. Null if unknown.</summary>
    public int? CopilotSeatsPurchased { get; set; }
    public int? CopilotSeatsAssigned { get; set; }
    public List<string> Notes { get; set; } = new();

    public int? CopilotSeatsAvailable =>
        CopilotSeatsPurchased is int p ? Math.Max(0, p - (CopilotSeatsAssigned ?? Users.Count(u => u.HasCopilotLicense))) : null;
}

public enum Tier { Move, Review, Keep }

public static class Opportunities
{
    public const string NewCopilotLicense = "Copilot license candidate";
    public const string AlreadyOnCopilot = "Has Copilot: Claude seat can likely go";
    public const string ReviewWithUser = "Review with user";
    public const string KeepOnClaude = "Keep on Claude";
    public const string BothInUse = "Uses both: keep Claude";
    public const string CopilotUnused = "Copilot unused: consider reclaiming it";
    public const string NotInM365 = "Not found in Microsoft 365";
    public const string Disabled = "M365 account disabled";
}

public sealed class ScoredUser
{
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Department { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public int Score { get; set; }
    public Tier Tier { get; set; }
    public string ActivityLevel { get; set; } = "";
    public string PrimaryUse { get; set; } = "";
    public List<string> Reasons { get; set; } = new();
    public string Opportunity { get; set; } = "";
    /// <summary>Null when license data wasn't provided or the user wasn't found.</summary>
    public bool? HasCopilotLicense { get; set; }
    public string? CopilotLastActivity { get; set; }
    public string? ClaudeLastActivity { get; set; }
    public Dictionary<string, double> KeyMetrics { get; set; } = new();
}

public sealed class SavingsEstimate
{
    public int ClaudeSeatsFreed { get; set; }
    public int CopilotLicensesNeeded { get; set; }
    public int CopilotCoveredBySpareSeats { get; set; }
    public int CopilotLicensesToBuy { get; set; }
    public decimal? MonthlyNet { get; set; }
    public decimal? AnnualNet { get; set; }
    public string Currency { get; set; } = "USD";
}

public sealed class AnalysisResult
{
    public DateTime GeneratedUtc { get; set; } = DateTime.UtcNow;
    public string ClaudeSource { get; set; } = "";
    public string LicenseSource { get; set; } = "None";
    public string PeriodStart { get; set; } = "";
    public string PeriodEnd { get; set; } = "";
    public List<ScoredUser> Users { get; set; } = new();
    public List<LicenseSku> CopilotSkus { get; set; } = new();
    public int? CopilotSeatsPurchased { get; set; }
    public int? CopilotSeatsAvailable { get; set; }
    public SavingsEstimate Savings { get; set; } = new();
    public List<ScoringRule> Rules { get; set; } = new();
    public TierSettings Tiers { get; set; } = new();
    /// <summary>Share of analyzed users who used each feature (by rule name and surface).</summary>
    public Dictionary<string, int> FeatureAdoption { get; set; } = new();
    public List<string> Notes { get; set; } = new();
    public bool Pseudonymized { get; set; }
}
