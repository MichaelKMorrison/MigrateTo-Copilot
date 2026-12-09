using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MigrateToCopilot.Core;

/// <summary>
/// Reads license and user data from Microsoft Graph. Read-only: it only issues GET requests.
/// Permissions: User.Read.All, Organization.Read.All, and optionally Reports.Read.All for Copilot usage.
/// </summary>
public sealed class GraphLicenseClient
{
    private const string Base = "https://graph.microsoft.com";
    private readonly HttpClient _http;
    private readonly string _token;
    private readonly CopilotDetectionSettings _detect;

    public GraphLicenseClient(string accessToken, CopilotDetectionSettings detect, HttpClient? http = null)
    {
        _token = accessToken;
        _detect = detect;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
    }

    public async Task<LicenseData> LoadAsync(bool includeCopilotUsage, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var data = new LicenseData { Source = "Microsoft Graph" };

        progress?.Report("Microsoft 365: reading subscriptions");
        var skus = new List<(LicenseSku sku, List<string> plans)>();
        foreach (var s in await GetAllAsync($"{Base}/v1.0/subscribedSkus", ct))
        {
            var sku = new LicenseSku
            {
                SkuId = s.GetProperty("skuId").GetString() ?? "",
                SkuPartNumber = s.GetProperty("skuPartNumber").GetString() ?? "",
                Assigned = s.TryGetProperty("consumedUnits", out var cu) ? cu.GetInt32() : 0,
                Purchased = s.TryGetProperty("prepaidUnits", out var pu) && pu.TryGetProperty("enabled", out var en) ? en.GetInt32() : 0,
            };
            var plans = s.TryGetProperty("servicePlans", out var sp)
                ? sp.EnumerateArray().Select(p => p.TryGetProperty("servicePlanName", out var n) ? n.GetString() ?? "" : "").ToList()
                : new List<string>();
            sku.IsCopilot = CopilotDetector.IsCopilotSku(sku.SkuId, sku.SkuPartNumber, plans, _detect);
            skus.Add((sku, plans));
        }
        data.Skus = skus.Select(x => x.sku).ToList();
        var copilotSkuIds = new HashSet<string>(data.Skus.Where(s => s.IsCopilot).Select(s => s.SkuId), StringComparer.OrdinalIgnoreCase);
        var skuNames = data.Skus.ToDictionary(s => s.SkuId, s => s.SkuPartNumber, StringComparer.OrdinalIgnoreCase);
        if (copilotSkuIds.Count > 0)
        {
            data.CopilotSeatsPurchased = data.Skus.Where(s => s.IsCopilot).Sum(s => s.Purchased);
            data.CopilotSeatsAssigned = data.Skus.Where(s => s.IsCopilot).Sum(s => s.Assigned);
        }
        else
        {
            data.CopilotSeatsPurchased = 0;
            data.CopilotSeatsAssigned = 0;
            data.Notes.Add("No Microsoft 365 Copilot subscription was found in this tenant. If that's wrong, add its SKU ID under copilotDetection.extraSkuIds in the settings file.");
        }

        progress?.Report("Microsoft 365: reading users and license assignments");
        int n = 0;
        foreach (var u in await GetAllAsync($"{Base}/v1.0/users?$select=userPrincipalName,mail,displayName,department,jobTitle,accountEnabled,assignedLicenses&$top=999", ct,
                     onPage: c => progress?.Report($"Microsoft 365: read {c} users")))
        {
            var assigned = u.TryGetProperty("assignedLicenses", out var al)
                ? al.EnumerateArray().Select(x => x.GetProperty("skuId").GetString() ?? "").ToList()
                : new List<string>();
            data.Users.Add(new M365User
            {
                UserPrincipalName = Str(u, "userPrincipalName") ?? "",
                Mail = Str(u, "mail"),
                DisplayName = Str(u, "displayName"),
                Department = Str(u, "department"),
                JobTitle = Str(u, "jobTitle"),
                AccountEnabled = !u.TryGetProperty("accountEnabled", out var ae) || ae.ValueKind != JsonValueKind.False,
                HasCopilotLicense = assigned.Any(copilotSkuIds.Contains),
                Licenses = assigned.Select(id => skuNames.TryGetValue(id, out var nm) ? nm : id).ToList(),
            });
            n++;
        }

        if (includeCopilotUsage)
        {
            progress?.Report("Microsoft 365: reading Copilot usage (last 90 days)");
            try
            {
                data.CopilotUsage = await GetCopilotUsageAsync(ct);
                if (data.CopilotUsage.Count > 0 && data.CopilotUsage.Keys.All(k => !k.Contains('@')))
                {
                    data.Notes.Add("Copilot usage reports have user names hidden in this tenant, so usage couldn't be matched to people. A Global Admin can show names under Settings › Org settings › Services › Reports in the Microsoft 365 admin center.");
                    data.CopilotUsage = null;
                }
            }
            catch (Exception ex)
            {
                data.Notes.Add("Copilot usage wasn't collected: " + ex.Message);
                data.CopilotUsage = null;
            }
        }
        return data;
    }

    private async Task<Dictionary<string, CopilotUsageRecord>> GetCopilotUsageAsync(CancellationToken ct)
    {
        // v1.0 under /copilot/reports first; fall back to the long-standing beta path.
        string[] urls =
        {
            $"{Base}/v1.0/copilot/reports/getMicrosoft365CopilotUsageUserDetail(period='D90')?$format=application/json",
            $"{Base}/beta/reports/getMicrosoft365CopilotUsageUserDetail(period='D90')?$format=application/json",
        };
        Exception? last = null;
        foreach (var url in urls)
        {
            try
            {
                var rows = await GetAllAsync(url, ct);
                var dict = new Dictionary<string, CopilotUsageRecord>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in rows)
                {
                    var upn = Str(r, "userPrincipalName");
                    if (string.IsNullOrEmpty(upn)) continue;
                    var last1 = Str(r, "lastActivityDate");
                    dict[upn] = new CopilotUsageRecord { UserPrincipalName = upn, LastActivityDate = string.IsNullOrEmpty(last1) ? null : last1 };
                }
                return dict;
            }
            catch (GraphException ex) when (ex.Status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                last = ex;
            }
        }
        throw last ?? new InvalidOperationException("Copilot usage report unavailable.");
    }

    private async Task<List<JsonElement>> GetAllAsync(string url, CancellationToken ct, Action<int>? onPage = null)
    {
        var all = new List<JsonElement>();
        string? next = url;
        while (next != null)
        {
            using var doc = await GetJsonAsync(next, ct);
            var root = doc.RootElement;
            if (root.TryGetProperty("value", out var v))
                foreach (var e in v.EnumerateArray()) all.Add(e.Clone());
            next = root.TryGetProperty("@odata.nextLink", out var nl) ? nl.GetString() : null;
            onPage?.Invoke(all.Count);
        }
        return all;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            using var resp = await _http.SendAsync(req, ct);
            if (resp.IsSuccessStatusCode)
                return JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if ((resp.StatusCode == (HttpStatusCode)429 || (int)resp.StatusCode >= 500) && attempt < 5)
            {
                await Task.Delay(resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, attempt)), ct);
                continue;
            }
            var body = await resp.Content.ReadAsStringAsync(ct);
            throw new GraphException(resp.StatusCode, resp.StatusCode switch
            {
                HttpStatusCode.Forbidden => "Microsoft Graph denied access (403). The signed-in account needs an admin role that can read users and licenses (for example Global Reader), and the app's permissions need admin consent. Copilot usage also needs Reports Reader or Global Reader.",
                HttpStatusCode.Unauthorized => "The Microsoft sign-in expired or was rejected (401). Sign in again.",
                _ => $"Microsoft Graph returned {(int)resp.StatusCode}: {(body.Length > 300 ? body[..300] : body)}",
            });
        }
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

public sealed class GraphException : Exception
{
    public HttpStatusCode Status { get; }
    public GraphException(HttpStatusCode status, string message) : base(message) => Status = status;
}

public static class CopilotDetector
{
    public static bool IsCopilotSku(string skuId, string partNumber, IEnumerable<string> servicePlans, CopilotDetectionSettings s)
    {
        if (s.ExtraSkuIds.Any(id => string.Equals(id, skuId, StringComparison.OrdinalIgnoreCase))) return true;
        if (s.Exclude.Any(x => partNumber.Contains(x, StringComparison.OrdinalIgnoreCase))) return false;
        if (s.SkuPartNumberContains.Any(x => partNumber.Contains(x, StringComparison.OrdinalIgnoreCase))) return true;
        return servicePlans.Any(p => s.ServicePlanPrefixes.Any(pre => p.StartsWith(pre, StringComparison.OrdinalIgnoreCase)));
    }

    public static bool IsCopilotLicenseName(string name, CopilotDetectionSettings s)
    {
        if (s.Exclude.Any(x => name.Contains(x, StringComparison.OrdinalIgnoreCase))) return false;
        return s.LicenseNameContains.Any(x => name.Contains(x, StringComparison.OrdinalIgnoreCase));
    }
}
