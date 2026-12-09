using MigrateToCopilot.Core;

// MigrateTo-Copilot command line. Run with --help for options.
var argv = args.ToList();
bool Has(string f) => argv.Contains(f, StringComparer.OrdinalIgnoreCase);
string? Val(string f)
{
    int i = argv.FindIndex(a => a.Equals(f, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < argv.Count ? argv[i + 1] : null;
}

if (args.Length == 0 || Has("--help") || Has("-h") || Has("/?"))
{
    Console.WriteLine("""
MigrateTo-Copilot: find Claude users who can move to Microsoft 365 Copilot.

Claude usage (pick one):
  --demo                     Use built-in sample data (fictional Contoso tenant)
  --claude-key-env NAME      Read the Claude Analytics API key from environment variable NAME
                             (default CLAUDE_ANALYTICS_API_KEY). The key is never saved.
  --claude-json PATH         Re-use a claude-activity_*.json file saved by an earlier run

Microsoft 365 licenses (optional, pick one):
  --graph                    Sign in to Microsoft 365 with a device code (needs admin consent once)
  --license-csv PATH         Import the admin center "Active users" export (no consent needed)
  --copilot-seats N          Copilot licenses purchased (needed for spare-seat math in CSV mode)

Other:
  --out FOLDER               Output folder (default: .\reports)
  --settings PATH            Settings file (default: MigrateToCopilot.settings.json next to the app)
  --days N                   Lookback days (overrides settings; default 90)
  --claude-cost N            Monthly cost per Claude seat (for savings estimate)
  --copilot-cost N           Monthly cost per Copilot license
  --pseudonymize             Replace names and emails with pseudonyms in all outputs

Examples:
  MigrateToCopilot.Cli --demo
  set CLAUDE_ANALYTICS_API_KEY=... & MigrateToCopilot.Cli --claude-key-env CLAUDE_ANALYTICS_API_KEY --license-csv users.csv --copilot-seats 300
""");
    return args.Length == 0 ? 1 : 0;
}

var settingsPath = Val("--settings") ?? Path.Combine(AppContext.BaseDirectory, AppSettings.DefaultFileName);
var settings = AppSettings.LoadOrCreate(settingsPath);
if (int.TryParse(Val("--days"), out var days)) settings.LookbackDays = days;
if (decimal.TryParse(Val("--claude-cost"), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var cc)) settings.ClaudeSeatMonthlyCost = cc;
if (decimal.TryParse(Val("--copilot-cost"), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var mc)) settings.CopilotSeatMonthlyCost = mc;
if (Has("--pseudonymize")) settings.PseudonymizeUsers = true;

var o = new RunOptions { OutputFolder = Path.GetFullPath(Val("--out") ?? "reports") };
if (Has("--demo"))
{
    o.ClaudeSource = ClaudeSourceKind.Demo;
    o.LicenseSource = LicenseSourceKind.Demo;
}
else if (Val("--claude-json") is string jp)
{
    o.ClaudeSource = ClaudeSourceKind.JsonFile;
    o.ClaudeJsonPath = jp;
}
else
{
    var envName = Val("--claude-key-env") ?? "CLAUDE_ANALYTICS_API_KEY";
    o.ClaudeApiKey = Environment.GetEnvironmentVariable(envName);
    if (string.IsNullOrWhiteSpace(o.ClaudeApiKey))
    {
        Console.Error.WriteLine($"No Claude key found in environment variable {envName}. Use --demo, --claude-json, or set the variable.");
        return 2;
    }
    o.ClaudeSource = ClaudeSourceKind.Api;
}

if (int.TryParse(Val("--copilot-seats"), out var seats)) o.CopilotSeatsPurchased = seats;
if (Val("--license-csv") is string csv)
{
    o.LicenseSource = LicenseSourceKind.Csv;
    o.LicenseCsvPath = csv;
}
else if (Has("--graph"))
{
    if (!settings.HasEntraClientId)
    {
        Console.Error.WriteLine($"Set entraClientId in {settingsPath} to your app registration's client ID first (see docs/ENTRA-SETUP.md), or use --license-csv.");
        return 2;
    }
    o.LicenseSource = LicenseSourceKind.Graph;
    var auth = new EntraAuth(settings.EntraClientId, settings.EntraTenant);
    o.GraphTokenProvider = (reports, ct) => auth.SignInDeviceCodeAsync(reports, msg => Console.WriteLine("\n" + msg + "\n"), ct);
}

try
{
    var progress = new Progress<string>(m => Console.WriteLine("  " + m));
    var (result, files) = await Pipeline.RunAsync(o, settings, progress);
    await Task.Delay(50); // let progress messages flush
    Console.WriteLine();
    Console.WriteLine($"Move {result.Users.Count(u => u.Tier == Tier.Move)} · Review {result.Users.Count(u => u.Tier == Tier.Review)} · Keep {result.Users.Count(u => u.Tier == Tier.Keep)}");
    foreach (var n in result.Notes) Console.WriteLine("Note: " + n);
    Console.WriteLine("HTML report:  " + files.Html);
    Console.WriteLine("Excel:        " + files.Excel);
    Console.WriteLine("CSV:          " + files.Csv);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Error: " + ex.Message);
    return 3;
}
