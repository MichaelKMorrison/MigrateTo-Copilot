using System.Security.Cryptography;
using System.Text;

namespace MigrateToCopilot.Core;

/// <summary>Scores each Claude user and joins the result with Microsoft 365 license data.</summary>
public static class Analyzer
{
    /// <summary>Metrics carried into the report for every user (label → metric key).</summary>
    public static readonly (string Label, string Key)[] ReportMetrics =
    {
        ("Total messages", "derived.total_messages"),
        ("Chat messages", "derived.chat_messages"),
        ("Conversations", "derived.chat_conversations"),
        ("Projects used", "derived.projects_used"),
        ("Artifacts", "derived.artifacts"),
        ("Skills (distinct)", "derived.distinct_skills"),
        ("Connectors (distinct)", "derived.distinct_connectors"),
        ("Plugins (distinct)", "derived.distinct_plugins"),
        ("Claude Code sessions", "derived.code_sessions"),
        ("Commits", "derived.code_commits"),
        ("Pull requests", "derived.code_pull_requests"),
        ("Cowork sessions", "derived.cowork_sessions"),
        ("Cowork actions", "derived.cowork_actions"),
        ("Office add-in sessions", "derived.office_sessions"),
        ("Design sessions", "derived.design_sessions"),
        ("Science sessions", "derived.science_sessions"),
        ("Web searches", "derived.web_searches"),
    };

    public static AnalysisResult Analyze(List<ClaudeUserActivity> claude, LicenseData? licenses, AppSettings settings,
                                         string claudeSource, DateOnly start, DateOnly endExclusive)
    {
        var result = new AnalysisResult
        {
            ClaudeSource = claudeSource,
            LicenseSource = licenses?.Source ?? "None (Claude usage only)",
            PeriodStart = start.ToString("yyyy-MM-dd"),
            PeriodEnd = endExclusive.AddDays(-1).ToString("yyyy-MM-dd"),
            Rules = settings.Rules,
            Tiers = settings.Tiers,
            Pseudonymized = settings.PseudonymizeUsers,
        };

        // Index M365 users by UPN and mail.
        var byEmail = new Dictionary<string, M365User>(StringComparer.OrdinalIgnoreCase);
        if (licenses != null)
        {
            foreach (var u in licenses.Users)
            {
                if (!string.IsNullOrEmpty(u.UserPrincipalName)) byEmail.TryAdd(u.UserPrincipalName, u);
                if (!string.IsNullOrEmpty(u.Mail)) byEmail.TryAdd(u.Mail!, u);
            }
            result.Notes.AddRange(licenses.Notes);
            result.CopilotSkus = licenses.Skus.Where(s => s.IsCopilot).ToList();
            result.CopilotSeatsPurchased = licenses.CopilotSeatsPurchased;
            result.CopilotSeatsAvailable = licenses.CopilotSeatsAvailable;
        }

        foreach (var a in claude.Where(a => !string.IsNullOrEmpty(a.Email)))
        {
            var s = Score(a, settings);
            M365User? m = null;
            if (licenses != null && byEmail.TryGetValue(a.Email, out var found)) m = found;

            s.DisplayName = m?.DisplayName ?? a.Email.Split('@')[0];
            s.Department = m?.Department ?? "";
            s.JobTitle = m?.JobTitle ?? "";
            s.HasCopilotLicense = m?.HasCopilotLicense;
            if (m != null && licenses?.CopilotUsage != null)
            {
                if (licenses.CopilotUsage.TryGetValue(m.UserPrincipalName, out var cu) ||
                    (m.Mail != null && licenses.CopilotUsage.TryGetValue(m.Mail, out cu)))
                    s.CopilotLastActivity = cu.LastActivityDate;
            }
            s.Opportunity = Classify(s, licenses, m, endExclusive);
            result.Users.Add(s);
        }

        result.Users = result.Users
            .OrderBy(u => u.Tier).ThenBy(u => u.Score).ThenBy(u => u.KeyMetrics.GetValueOrDefault("Total messages"))
            .ToList();

        // Feature adoption: how many users met each rule.
        foreach (var r in settings.Rules)
            result.FeatureAdoption[r.Name] = result.Users.Count(u => u.Reasons.Contains(r.Reason));

        result.Savings = EstimateSavings(result, settings);

        if (licenses != null)
        {
            int unmatched = result.Users.Count(u => u.Opportunity == Opportunities.NotInM365);
            if (unmatched > 0)
                result.Notes.Add($"{unmatched} Claude user(s) didn't match a Microsoft 365 account by email. They may use a different address in Claude, or be guests or contractors.");
        }
        if (settings.PseudonymizeUsers) Pseudonymize(result);
        return result;
    }

    public static ScoredUser Score(ClaudeUserActivity a, AppSettings settings)
    {
        var s = new ScoredUser { Email = a.Email, ClaudeLastActivity = a.LastActivityDate };
        foreach (var rule in settings.Rules)
        {
            if (a.Get(rule.Metric) >= rule.Threshold && rule.Threshold > 0)
            {
                s.Score += rule.Points;
                s.Reasons.Add(rule.Reason);
            }
        }

        double total = a.Get("derived.total_messages");
        // Code, Cowork, Design and Science sessions carry far more work than a chat message, so each counts as ~20 messages.
        double activity = total + 20 * (a.Get("derived.code_sessions") + a.Get("derived.cowork_sessions") + a.Get("derived.design_sessions") + a.Get("derived.science_sessions"));
        var t = settings.Tiers;
        bool inactive = total < t.InactiveMaxMessages && a.Get("derived.code_sessions") == 0 && a.Get("derived.cowork_sessions") == 0;
        s.ActivityLevel = inactive ? "Inactive" : activity <= t.LightMaxMessages ? "Light" : activity <= t.ModerateMaxMessages ? "Moderate" : "Heavy";

        s.Tier = inactive ? Tier.Move
            : s.Score <= t.MoveMaxScore ? Tier.Move
            : s.Score <= t.ReviewMaxScore ? Tier.Review
            : Tier.Keep;

        if (inactive) s.Reasons.Insert(0, "Little or no Claude activity in the period");
        else if (s.Reasons.Count == 0)
            s.Reasons.Add(a.Get("derived.office_messages") > a.Get("derived.chat_messages")
                ? "Mostly uses Claude inside Office apps, where Copilot overlaps"
                : "Mostly chat (Q&A, drafting, summaries), where Copilot overlaps");

        s.PrimaryUse = PrimaryUse(a, inactive);
        foreach (var (label, key) in ReportMetrics) s.KeyMetrics[label] = a.Get(key);
        return s;
    }

    private static string PrimaryUse(ClaudeUserActivity a, bool inactive)
    {
        if (inactive) return "None";
        // Weight sessions as ~20 messages so agent and code work isn't drowned out by chat volume.
        var candidates = new (string Name, double Weight)[]
        {
            ("Chat", a.Get("derived.chat_messages")),
            ("Claude Code", a.Get("derived.code_sessions") * 20),
            ("Cowork", a.Get("derived.cowork_sessions") * 20 + a.Get("derived.cowork_messages")),
            ("Office add-ins", a.Get("derived.office_messages")),
            ("Design", a.Get("derived.design_sessions") * 20),
            ("Science", a.Get("derived.science_sessions") * 20),
        };
        return candidates.OrderByDescending(c => c.Weight).First().Name;
    }

    private static string Classify(ScoredUser s, LicenseData? licenses, M365User? m, DateOnly periodEnd)
    {
        if (licenses == null)
            return s.Tier switch
            {
                Tier.Move => Opportunities.NewCopilotLicense,
                Tier.Review => Opportunities.ReviewWithUser,
                _ => Opportunities.KeepOnClaude,
            };
        if (m == null) return Opportunities.NotInM365;
        if (!m.AccountEnabled) return Opportunities.Disabled;

        switch (s.Tier)
        {
            case Tier.Move:
                return m.HasCopilotLicense ? Opportunities.AlreadyOnCopilot : Opportunities.NewCopilotLicense;
            case Tier.Review:
                return Opportunities.ReviewWithUser;
            default:
                if (!m.HasCopilotLicense) return Opportunities.KeepOnClaude;
                if (licenses.CopilotUsage == null) return Opportunities.BothInUse;
                bool usedRecently = DateOnly.TryParse(s.CopilotLastActivity, out var d) && d >= periodEnd.AddDays(-30);
                return usedRecently ? Opportunities.BothInUse : Opportunities.CopilotUnused;
        }
    }

    private static SavingsEstimate EstimateSavings(AnalysisResult r, AppSettings settings)
    {
        var e = new SavingsEstimate { Currency = settings.Currency };
        e.ClaudeSeatsFreed = r.Users.Count(u => u.Tier == Tier.Move && u.Opportunity is Opportunities.NewCopilotLicense or Opportunities.AlreadyOnCopilot);
        e.CopilotLicensesNeeded = r.Users.Count(u => u.Opportunity == Opportunities.NewCopilotLicense);
        e.CopilotCoveredBySpareSeats = Math.Min(e.CopilotLicensesNeeded, r.CopilotSeatsAvailable ?? 0);
        e.CopilotLicensesToBuy = e.CopilotLicensesNeeded - e.CopilotCoveredBySpareSeats;
        int copilotReclaimable = r.Users.Count(u => u.Opportunity == Opportunities.CopilotUnused);

        if (settings.ClaudeSeatMonthlyCost > 0 || settings.CopilotSeatMonthlyCost > 0)
        {
            e.MonthlyNet = e.ClaudeSeatsFreed * settings.ClaudeSeatMonthlyCost
                         - e.CopilotLicensesToBuy * settings.CopilotSeatMonthlyCost
                         + copilotReclaimable * settings.CopilotSeatMonthlyCost;
            e.AnnualNet = e.MonthlyNet * 12;
        }
        return e;
    }

    private static void Pseudonymize(AnalysisResult r)
    {
        foreach (var u in r.Users)
        {
            var id = "user-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(u.Email.ToLowerInvariant())))[..8].ToLowerInvariant();
            u.Email = id;
            u.DisplayName = id;
            u.JobTitle = "";
        }
    }
}
