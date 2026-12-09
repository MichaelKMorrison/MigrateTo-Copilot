using System.Text.Json;

namespace MigrateToCopilot.Core;

/// <summary>
/// Synthetic demo data in the exact shape the Analytics API returns, plus a matching tenant.
/// Fictional company (Contoso) and people; safe to show customers.
/// </summary>
public static class SampleData
{
    private static readonly string[] First = { "Avery", "Blake", "Casey", "Devon", "Emerson", "Finley", "Gray", "Harper", "Indigo", "Jordan", "Kai", "Logan", "Morgan", "Noel", "Oakley", "Parker", "Quinn", "Reese", "Sage", "Taylor", "Uma", "Vale", "Wren", "Xen", "Yael", "Zion" };
    private static readonly string[] Last = { "Adams", "Brooks", "Chen", "Diaz", "Ellis", "Fischer", "Garcia", "Hughes", "Ito", "Jensen", "Khan", "Lopez", "Meyer", "Nakamura", "Okafor", "Patel", "Quist", "Rossi", "Silva", "Tran" };

    private sealed record Persona(string Name, string Dept, string Title, double Weight, Func<Random, Dictionary<string, object>> Make);

    private static int R(Random r, int lo, int hi) => r.Next(lo, hi + 1);

    private static readonly Persona[] Personas =
    {
        new("Light chat", "Sales", "Account Executive", 0.24, r => Row(r, chat: R(r, 15, 180))),
        new("Office-centric", "Finance", "Financial Analyst", 0.14, r => Row(r, chat: R(r, 5, 60), office: R(r, 60, 400))),
        new("Inactive", "Operations", "Coordinator", 0.12, r => Row(r, chat: R(r, 0, 6))),
        new("Heavy chat", "Marketing", "Content Strategist", 0.10, r => Row(r, chat: R(r, 400, 1400), projects: R(r, 1, 4), artifacts: R(r, 2, 14), skills: R(r, 0, 2))),
        new("Power user", "Strategy", "Senior Consultant", 0.10, r => Row(r, chat: R(r, 300, 900), projects: R(r, 3, 8), artifacts: R(r, 8, 30), skills: R(r, 2, 6), connectors: R(r, 2, 5), cowork: R(r, 0, 4))),
        new("Agent builder", "Operations", "Process Lead", 0.09, r => Row(r, chat: R(r, 100, 400), cowork: R(r, 4, 30), skills: R(r, 1, 5), connectors: R(r, 1, 4), plugins: R(r, 0, 3))),
        new("Developer", "Engineering", "Software Engineer", 0.15, r => Row(r, chat: R(r, 40, 300), code: R(r, 8, 90), skills: R(r, 0, 3))),
        new("Designer", "Product", "Product Designer", 0.04, r => Row(r, chat: R(r, 60, 250), design: R(r, 3, 20), artifacts: R(r, 5, 20))),
        new("Researcher", "R&D", "Research Scientist", 0.02, r => Row(r, chat: R(r, 100, 500), science: R(r, 1, 10), projects: R(r, 1, 5))),
    };

    private static Dictionary<string, object> Row(Random r, int chat = 0, int office = 0, int projects = 0, int artifacts = 0, int skills = 0,
        int connectors = 0, int cowork = 0, int plugins = 0, int code = 0, int design = 0, int science = 0)
    {
        int Office(int share) => office * share / 100;
        Dictionary<string, object> App(int share) => new()
        {
            ["connectors_used_count"] = 0, ["distinct_connectors_used_count"] = 0,
            ["distinct_session_count"] = Office(share) / 6, ["distinct_skills_used_count"] = 0,
            ["message_count"] = Office(share), ["skills_used_count"] = 0,
        };
        return new()
        {
            ["chat_metrics"] = new Dictionary<string, object>
            {
                ["connectors_used_count"] = connectors * 4, ["distinct_artifacts_created_count"] = artifacts,
                ["distinct_connectors_used_count"] = Math.Min(connectors, 3), ["distinct_conversation_count"] = chat / 7,
                ["distinct_files_uploaded_count"] = chat / 25, ["distinct_projects_created_count"] = Math.Max(0, projects - 1),
                ["distinct_projects_used_count"] = projects, ["distinct_shared_artifacts_viewed_count"] = artifacts / 3,
                ["distinct_skills_used_count"] = Math.Min(skills, 3), ["message_count"] = chat,
                ["shared_conversations_viewed_count"] = chat / 50, ["thinking_message_count"] = chat / 4,
            },
            ["claude_code_metrics"] = new Dictionary<string, object>
            {
                ["core_metrics"] = new Dictionary<string, object>
                {
                    ["artifacts_created_count"] = 0, ["commit_count"] = code * 2, ["distinct_session_count"] = code,
                    ["lines_of_code"] = new Dictionary<string, object> { ["added_count"] = code * 180, ["removed_count"] = code * 60 },
                    ["pull_request_count"] = code / 3,
                },
                ["tool_actions"] = new Dictionary<string, object>
                {
                    ["edit_tool"] = new Dictionary<string, object> { ["accepted_count"] = code * 9, ["rejected_count"] = code },
                },
            },
            ["cowork_metrics"] = new Dictionary<string, object>
            {
                ["action_count"] = cowork * 14, ["artifacts_created_count"] = cowork / 2, ["connectors_used_count"] = cowork * 2,
                ["dispatch_turn_count"] = cowork / 2, ["distinct_connectors_used_count"] = Math.Max(0, connectors - 2),
                ["distinct_plugins_used_count"] = plugins, ["distinct_session_count"] = cowork,
                ["distinct_skills_used_count"] = Math.Max(0, skills - 3), ["message_count"] = cowork * 6,
                ["skills_used_count"] = skills * 2, ["file_edit_count"] = cowork * 3,
            },
            ["design_metrics"] = new Dictionary<string, object>
            {
                ["distinct_projects_created_count"] = design / 4, ["distinct_projects_used_count"] = design / 3,
                ["distinct_session_count"] = design, ["message_count"] = design * 8,
            },
            ["office_metrics"] = new Dictionary<string, object>
            {
                ["excel"] = App(45), ["outlook"] = App(25), ["powerpoint"] = App(15), ["word"] = App(15),
            },
            ["science_metrics"] = new Dictionary<string, object>
            {
                ["delegation_count"] = science * 2, ["distinct_session_count"] = science, ["message_count"] = science * 15,
                ["remote_compute_job_count"] = science, ["skills_used_count"] = science,
            },
            ["web_search_count"] = chat / 10,
        };
    }

    /// <summary>Returns (Analytics API JSON rows, tenant license data) for the demo.</summary>
    public static (string ClaudeJson, LicenseData Licenses) Generate(int users = 160, int seed = 42, DateOnly? periodEnd = null)
    {
        var rnd = new Random(seed);
        var end = periodEnd ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = new List<Dictionary<string, object>>();
        var lic = new LicenseData
        {
            Source = "Demo tenant (Contoso)",
            CopilotUsage = new Dictionary<string, CopilotUsageRecord>(StringComparer.OrdinalIgnoreCase),
        };
        var used = new HashSet<string>();
        int copilotAssigned = 0;

        for (int i = 0; i < users; i++)
        {
            var p = Pick(rnd);
            string email;
            do { email = $"{First[rnd.Next(First.Length)]}.{Last[rnd.Next(Last.Length)]}".ToLowerInvariant(); } while (!used.Add(email));
            var display = string.Join(' ', email.Split('.').Select(x => char.ToUpper(x[0]) + x[1..]));
            email += "@contoso.com";

            var row = p.Make(rnd);
            bool active = ((Dictionary<string, object>)row["chat_metrics"])["message_count"] is int c && c > 0;
            row["user"] = new Dictionary<string, object> { ["type"] = "user", ["id"] = $"user_demo{i:D4}", ["email_address"] = email };
            row["last_activity_date"] = active ? end.AddDays(-rnd.Next(1, 40)).ToString("yyyy-MM-dd") : null!;
            rows.Add(row);

            // About a quarter of users already hold a Copilot license.
            bool hasCopilot = rnd.NextDouble() < 0.25;
            if (hasCopilot) copilotAssigned++;
            lic.Users.Add(new M365User
            {
                UserPrincipalName = email, Mail = email, DisplayName = display, Department = p.Dept, JobTitle = p.Title,
                HasCopilotLicense = hasCopilot,
                Licenses = hasCopilot ? new() { "Microsoft 365 E5", "Microsoft 365 Copilot" } : new() { "Microsoft 365 E5" },
            });
            if (hasCopilot)
                lic.CopilotUsage[email] = new CopilotUsageRecord
                {
                    UserPrincipalName = email,
                    LastActivityDate = rnd.NextDouble() < 0.6 ? end.AddDays(-rnd.Next(1, 25)).ToString("yyyy-MM-dd") : null,
                };
        }

        // A few Claude users with no M365 match (contractors using another address).
        for (int i = 0; i < 4; i++)
        {
            var row = Row(rnd, chat: rnd.Next(20, 200));
            row["user"] = new Dictionary<string, object> { ["type"] = "user", ["id"] = $"user_ext{i}", ["email_address"] = $"contractor{i + 1}@fabrikam.example" };
            row["last_activity_date"] = end.AddDays(-rnd.Next(1, 30)).ToString("yyyy-MM-dd");
            rows.Add(row);
        }

        int purchased = copilotAssigned + 25;
        lic.Skus.Add(new LicenseSku { SkuId = "639dec6b-bb19-468b-871c-c5c441c4b0cb", SkuPartNumber = "Microsoft_365_Copilot", Purchased = purchased, Assigned = copilotAssigned, IsCopilot = true });
        lic.Skus.Add(new LicenseSku { SkuId = "06ebc4ee-1bb5-47dd-8120-11324bc54e06", SkuPartNumber = "SPE_E5", Purchased = users + 20, Assigned = users });
        lic.CopilotSeatsPurchased = purchased;
        lic.CopilotSeatsAssigned = copilotAssigned;
        return (JsonSerializer.Serialize(rows), lic);
    }

    private static Persona Pick(Random r)
    {
        double x = r.NextDouble() * Personas.Sum(p => p.Weight);
        foreach (var p in Personas) { if ((x -= p.Weight) <= 0) return p; }
        return Personas[0];
    }
}
