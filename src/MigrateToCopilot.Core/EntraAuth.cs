using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MigrateToCopilot.Core;

/// <summary>
/// Delegated (signed-in admin) sign-in to Microsoft Entra ID for Microsoft Graph.
/// Uses OAuth 2.0 authorization code + PKCE with a loopback redirect (desktop app),
/// or the device code flow (command line). Tokens stay in memory and are never written to disk.
/// The app registration must be a public client with the redirect URI http://localhost.
/// </summary>
public sealed class EntraAuth
{
    public static readonly string[] Scopes =
    {
        "https://graph.microsoft.com/User.Read.All",
        "https://graph.microsoft.com/Organization.Read.All",
    };
    public const string ReportsScope = "https://graph.microsoft.com/Reports.Read.All";

    private readonly string _clientId;
    private readonly string _tenant;
    private readonly HttpClient _http;

    public EntraAuth(string clientId, string tenant, HttpClient? http = null)
    {
        _clientId = clientId;
        _tenant = string.IsNullOrWhiteSpace(tenant) ? "organizations" : tenant.Trim();
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    private string Authority => $"https://login.microsoftonline.com/{Uri.EscapeDataString(_tenant)}/oauth2/v2.0";

    public static string ScopeString(bool includeReports) =>
        string.Join(' ', includeReports ? Scopes.Append(ReportsScope) : Scopes);

    /// <summary>Opens the system browser for sign-in and waits for the redirect on a local port.</summary>
    public async Task<string> SignInInteractiveAsync(bool includeReports, CancellationToken ct = default)
    {
        int port = FreePort();
        // Entra matches loopback redirects on host and path and ignores the port, so register http://localhost.
        string redirect = $"http://localhost:{port}";
        string verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        string state = Base64Url(RandomNumberGenerator.GetBytes(16));
        string scope = ScopeString(includeReports);

        var authorizeUrl = $"{Authority}/authorize?client_id={Uri.EscapeDataString(_clientId)}&response_type=code" +
                           $"&redirect_uri={Uri.EscapeDataString(redirect)}&response_mode=query&scope={Uri.EscapeDataString(scope)}" +
                           $"&state={state}&code_challenge={challenge}&code_challenge_method=S256&prompt=select_account";

        using var listener = new HttpListener();
        listener.Prefixes.Add(redirect + "/");
        listener.Start();
        Process.Start(new ProcessStartInfo(authorizeUrl) { UseShellExecute = true });

        var ctxTask = listener.GetContextAsync();
        var done = await Task.WhenAny(ctxTask, Task.Delay(TimeSpan.FromMinutes(5), ct));
        if (done != ctxTask) throw new TimeoutException("Sign-in timed out or was cancelled.");
        var ctx = await ctxTask;
        var q = System.Web.HttpUtility.ParseQueryString(ctx.Request.Url?.Query ?? "");
        string? code = q["code"], err = q["error"], errDesc = q["error_description"];
        bool ok = code != null && q["state"] == state;

        var page = ok
            ? "<html><body style='font-family:Segoe UI,sans-serif;padding:40px'><h2>Signed in</h2><p>You can close this tab and return to MigrateTo-Copilot.</p></body></html>"
            : $"<html><body style='font-family:Segoe UI,sans-serif;padding:40px'><h2>Sign-in failed</h2><p>{WebUtility.HtmlEncode(errDesc ?? err ?? "Unknown error")}</p></body></html>";
        var bytes = Encoding.UTF8.GetBytes(page);
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.OutputStream.WriteAsync(bytes, ct);
        ctx.Response.Close();
        listener.Stop();

        if (!ok) throw new InvalidOperationException(DescribeError(err, errDesc));

        return await RedeemAsync(new Dictionary<string, string>
        {
            ["client_id"] = _clientId,
            ["grant_type"] = "authorization_code",
            ["code"] = code!,
            ["redirect_uri"] = redirect,
            ["code_verifier"] = verifier,
            ["scope"] = scope,
        }, ct);
    }

    /// <summary>Device code flow for the command line: prints a code the admin enters at microsoft.com/devicelogin.</summary>
    public async Task<string> SignInDeviceCodeAsync(bool includeReports, Action<string> showMessage, CancellationToken ct = default)
    {
        string scope = ScopeString(includeReports);
        using var resp = await _http.PostAsync($"{Authority}/devicecode",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["client_id"] = _clientId, ["scope"] = scope }), ct);
        using var dc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(DescribeError(Str(dc.RootElement, "error"), Str(dc.RootElement, "error_description")));

        showMessage(Str(dc.RootElement, "message") ?? "Follow the device sign-in instructions.");
        string deviceCode = Str(dc.RootElement, "device_code")!;
        int interval = dc.RootElement.TryGetProperty("interval", out var iv) ? iv.GetInt32() : 5;
        var deadline = DateTime.UtcNow.AddSeconds(dc.RootElement.TryGetProperty("expires_in", out var ex) ? ex.GetInt32() : 900);

        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(interval), ct);
            using var tr = await _http.PostAsync($"{Authority}/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _clientId,
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
                ["device_code"] = deviceCode,
            }), ct);
            using var tok = JsonDocument.Parse(await tr.Content.ReadAsStringAsync(ct));
            if (tr.IsSuccessStatusCode) return Str(tok.RootElement, "access_token")!;
            var e = Str(tok.RootElement, "error");
            if (e == "authorization_pending") continue;
            if (e == "slow_down") { interval += 5; continue; }
            throw new InvalidOperationException(DescribeError(e, Str(tok.RootElement, "error_description")));
        }
        throw new TimeoutException("The device code expired before sign-in finished.");
    }

    private async Task<string> RedeemAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        using var resp = await _http.PostAsync($"{Authority}/token", new FormUrlEncodedContent(form), ct);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(DescribeError(Str(doc.RootElement, "error"), Str(doc.RootElement, "error_description")));
        return Str(doc.RootElement, "access_token")!;
    }

    private static string DescribeError(string? error, string? description)
    {
        var d = description ?? "";
        if (d.Contains("AADSTS65001") || d.Contains("consent"))
            return "An administrator hasn't approved this app's read-only permissions in this tenant yet. A Global Admin or Privileged Role Admin needs to sign in once and accept the consent prompt, or use \"Import license CSV\" instead.";
        if (d.Contains("AADSTS700016"))
            return "The app registration (client ID) wasn't found. Check EntraClientId in the settings file.";
        if (d.Contains("AADSTS50011"))
            return "The app registration is missing the redirect URI http://localhost (Mobile and desktop applications platform).";
        if (d.Contains("AADSTS7000218"))
            return "The app registration must allow public client flows (Authentication › Allow public client flows = Yes).";
        return $"Microsoft sign-in failed: {error} {Firstline(d)}".Trim();
    }

    private static string Firstline(string s) => s.Split('\n')[0].Trim();
    private static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}
