using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MigrateToCopilot.Core;

/// <summary>
/// Reads per-user activity from the Claude Enterprise Analytics API
/// (GET /v1/organizations/analytics/users) in date-range rollup mode: one row per user.
/// Needs an Analytics API key with the read:analytics scope.
/// </summary>
public sealed class ClaudeAnalyticsClient
{
    public const string Endpoint = "https://api.anthropic.com/v1/organizations/analytics/users";
    public const string ApiVersion = "2026-10-21";
    private readonly HttpClient _http;
    private readonly string _apiKey;

    public ClaudeAnalyticsClient(string apiKey, HttpClient? http = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("A Claude Analytics API key is required.", nameof(apiKey));
        _apiKey = apiKey.Trim();
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    /// <summary>Fetches the raw rollup rows (one JSON object per user). Returns the full JSON array text for saving.</summary>
    public async Task<string> FetchRollupJsonAsync(DateOnly start, DateOnly endExclusive, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var rows = new List<JsonElement>();
        string? cursor = null;
        int page = 0;
        do
        {
            var url = $"{Endpoint}?starting_date={start:yyyy-MM-dd}&ending_date={endExclusive:yyyy-MM-dd}&limit=1000";
            if (cursor != null) url += "&page=" + Uri.EscapeDataString(cursor);
            using var doc = await SendWithRetryAsync(url, ct);
            foreach (var row in doc.RootElement.GetProperty("data").EnumerateArray())
                rows.Add(row.Clone());
            cursor = doc.RootElement.TryGetProperty("next_page", out var np) && np.ValueKind == JsonValueKind.String ? np.GetString() : null;
            page++;
            progress?.Report($"Claude: read page {page} ({rows.Count} users so far)");
        } while (!string.IsNullOrEmpty(cursor));

        return JsonSerializer.Serialize(rows);
    }

    private async Task<JsonDocument> SendWithRetryAsync(string url, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            req.Headers.Add("anthropic-version", ApiVersion);
            using var resp = await _http.SendAsync(req, ct);
            if (resp.IsSuccessStatusCode)
                return JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));

            var body = await resp.Content.ReadAsStringAsync(ct);
            bool retryable = resp.StatusCode == (HttpStatusCode)429 || (int)resp.StatusCode >= 500;
            if (retryable && attempt < 5)
            {
                var wait = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, attempt));
                await Task.Delay(wait, ct);
                continue;
            }
            throw new InvalidOperationException(resp.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Claude rejected the API key (401). Check the key and that it was created for this organization.",
                HttpStatusCode.Forbidden => "The Claude API key isn't allowed to read analytics (403). It needs the read:analytics scope, and the org must be on Claude Enterprise.",
                _ => $"Claude Analytics API returned {(int)resp.StatusCode}: {Truncate(body, 300)}"
            });
        }
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    /// <summary>Parses rollup rows (the JSON array saved by FetchRollupJsonAsync, or a full API response) into activity records.</summary>
    public static List<ClaudeUserActivity> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var rows = root.ValueKind == JsonValueKind.Array ? root : root.GetProperty("data");
        var result = new List<ClaudeUserActivity>();
        foreach (var row in rows.EnumerateArray())
        {
            if (!row.TryGetProperty("user", out var user) || user.ValueKind != JsonValueKind.Object) continue; // grouped rows
            var a = new ClaudeUserActivity
            {
                UserId = user.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                Email = (user.TryGetProperty("email_address", out var em) ? em.GetString() ?? "" : "").Trim(),
                LastActivityDate = row.TryGetProperty("last_activity_date", out var la) && la.ValueKind == JsonValueKind.String ? la.GetString() : null,
            };
            Flatten(row, "", a.Metrics);
            Derive(a.Metrics);
            result.Add(a);
        }
        return result;
    }

    private static void Flatten(JsonElement el, string prefix, Dictionary<string, double> into)
    {
        foreach (var p in el.EnumerateObject())
        {
            if (p.Name == "user") continue;
            var key = prefix.Length == 0 ? p.Name : prefix + "." + p.Name;
            switch (p.Value.ValueKind)
            {
                case JsonValueKind.Number: into[key] = p.Value.GetDouble(); break;
                case JsonValueKind.Object: Flatten(p.Value, key, into); break;
            }
        }
    }

    private static readonly string[] OfficeApps = { "excel", "outlook", "powerpoint", "word" };

    /// <summary>Adds derived.* metrics that combine fields across surfaces. Documented in docs/SCORING.md.</summary>
    public static void Derive(Dictionary<string, double> m)
    {
        double G(string k) => m.TryGetValue(k, out var v) ? v : 0;
        double Office(string field) => OfficeApps.Sum(app => G($"office_metrics.{app}.{field}"));

        m["derived.chat_messages"] = G("chat_metrics.message_count");
        m["derived.chat_conversations"] = G("chat_metrics.distinct_conversation_count");
        m["derived.code_sessions"] = G("claude_code_metrics.core_metrics.distinct_session_count");
        m["derived.code_commits"] = G("claude_code_metrics.core_metrics.commit_count");
        m["derived.code_pull_requests"] = G("claude_code_metrics.core_metrics.pull_request_count");
        m["derived.code_lines_added"] = G("claude_code_metrics.core_metrics.lines_of_code.added_count");
        m["derived.cowork_sessions"] = G("cowork_metrics.distinct_session_count");
        m["derived.cowork_actions"] = G("cowork_metrics.action_count");
        m["derived.cowork_messages"] = G("cowork_metrics.message_count");
        m["derived.design_sessions"] = G("design_metrics.distinct_session_count");
        m["derived.science_sessions"] = G("science_metrics.distinct_session_count");
        m["derived.office_sessions"] = Office("distinct_session_count");
        m["derived.office_messages"] = Office("message_count");
        m["derived.distinct_skills"] = G("chat_metrics.distinct_skills_used_count") + G("cowork_metrics.distinct_skills_used_count") + Office("distinct_skills_used_count");
        m["derived.distinct_connectors"] = G("chat_metrics.distinct_connectors_used_count") + G("cowork_metrics.distinct_connectors_used_count") + Office("distinct_connectors_used_count");
        m["derived.distinct_plugins"] = G("cowork_metrics.distinct_plugins_used_count");
        m["derived.projects_used"] = G("chat_metrics.distinct_projects_used_count");
        m["derived.artifacts"] = G("chat_metrics.distinct_artifacts_created_count") + G("cowork_metrics.artifacts_created_count");
        m["derived.web_searches"] = G("web_search_count");
        m["derived.total_messages"] = G("chat_metrics.message_count") + G("cowork_metrics.message_count") + G("design_metrics.message_count")
                                      + Office("message_count") + G("science_metrics.message_count");
        m["derived.total_sessions"] = m["derived.code_sessions"] + m["derived.cowork_sessions"] + m["derived.design_sessions"]
                                      + m["derived.science_sessions"] + m["derived.office_sessions"];
    }
}
