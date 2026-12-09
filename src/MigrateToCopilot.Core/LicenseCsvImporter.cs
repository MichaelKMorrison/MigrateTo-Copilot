using System.Text;

namespace MigrateToCopilot.Core;

/// <summary>
/// Imports users and licenses from a CSV, so no Microsoft Graph consent is needed.
/// Works with the "Active users" export from the Microsoft 365 admin center (Users › Active users › Export users),
/// or a simple file with Email and Licenses (or HasCopilot) columns. See docs/LICENSE-CSV.md.
/// </summary>
public static class LicenseCsvImporter
{
    private static readonly string[] EmailCols = { "User principal name", "UserPrincipalName", "UPN", "Email", "Email address", "Mail", "Sign-in name" };
    private static readonly string[] NameCols = { "Display name", "DisplayName", "Name", "Full name" };
    private static readonly string[] LicenseCols = { "Licenses", "Assigned licenses", "AssignedLicenses", "Products", "License" };
    private static readonly string[] CopilotFlagCols = { "Has Copilot", "HasCopilot", "Copilot", "Copilot license", "HasCopilotLicense" };
    private static readonly string[] DeptCols = { "Department" };
    private static readonly string[] TitleCols = { "Title", "Job title", "JobTitle" };
    private static readonly string[] BlockedCols = { "Block credential", "Sign-in blocked", "BlockCredential" };

    public static LicenseData Import(string path, CopilotDetectionSettings detect, int? copilotSeatsPurchased = null)
        => Parse(File.ReadAllText(path, Encoding.UTF8), detect, copilotSeatsPurchased, Path.GetFileName(path));

    public static LicenseData Parse(string csvText, CopilotDetectionSettings detect, int? copilotSeatsPurchased = null, string? name = null)
    {
        var rows = Csv.Read(csvText);
        if (rows.Count == 0) throw new InvalidDataException("The license CSV is empty.");
        var header = rows[0].Select(h => h.Trim().Trim('﻿')).ToList();

        int Find(string[] names) => header.FindIndex(h => names.Any(n => string.Equals(h, n, StringComparison.OrdinalIgnoreCase)));
        int iEmail = Find(EmailCols), iName = Find(NameCols), iLic = Find(LicenseCols), iFlag = Find(CopilotFlagCols),
            iDept = Find(DeptCols), iTitle = Find(TitleCols), iBlocked = Find(BlockedCols);

        if (iEmail < 0)
            throw new InvalidDataException("The license CSV needs an email column, such as \"User principal name\" or \"Email\". Found: " + string.Join(", ", header));
        if (iLic < 0 && iFlag < 0)
            throw new InvalidDataException("The license CSV needs a \"Licenses\" column (as in the admin center export) or a \"HasCopilot\" column with Yes/No values.");

        var data = new LicenseData { Source = "License CSV" + (name != null ? $" ({name})" : "") };
        foreach (var r in rows.Skip(1))
        {
            string Cell(int i) => i >= 0 && i < r.Count ? r[i].Trim() : "";
            var email = Cell(iEmail);
            if (string.IsNullOrEmpty(email)) continue;
            var licenses = iLic >= 0
                ? Cell(iLic).Split(new[] { '+', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : new List<string>();
            bool hasCopilot = iFlag >= 0 && Cell(iFlag).Length > 0
                ? IsTrue(Cell(iFlag))
                : licenses.Any(l => CopilotDetector.IsCopilotLicenseName(l, detect));
            data.Users.Add(new M365User
            {
                UserPrincipalName = email,
                Mail = email,
                DisplayName = NullIfEmpty(Cell(iName)),
                Department = NullIfEmpty(Cell(iDept)),
                JobTitle = NullIfEmpty(Cell(iTitle)),
                AccountEnabled = iBlocked < 0 || !IsTrue(Cell(iBlocked)),
                HasCopilotLicense = hasCopilot,
                Licenses = licenses,
            });
        }

        data.CopilotSeatsAssigned = data.Users.Count(u => u.HasCopilotLicense);
        data.CopilotSeatsPurchased = copilotSeatsPurchased;
        if (copilotSeatsPurchased == null)
            data.Notes.Add("Copilot seats purchased weren't provided, so spare seats can't be counted. Enter the number of Copilot licenses you own to include them.");
        if (data.Users.Count > 0 && data.CopilotSeatsAssigned == 0 && iFlag < 0)
            data.Notes.Add("No Copilot licenses were recognized in the CSV. If your license names differ, add them under copilotDetection.licenseNameContains in the settings file.");
        return data;
    }

    private static bool IsTrue(string v) =>
        v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
        v.Equals("y", StringComparison.OrdinalIgnoreCase) || v == "1";

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}

/// <summary>Minimal RFC 4180 CSV reader and writer (quoted fields, embedded commas, quotes and newlines).</summary>
public static class Csv
{
    public static List<List<string>> Read(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { }
            else if (c == '\n') { row.Add(field.ToString()); field.Clear(); rows.Add(row); row = new List<string>(); }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        rows.RemoveAll(r => r.Count == 1 && string.IsNullOrWhiteSpace(r[0]));
        return rows;
    }

    public static string Escape(string? s)
    {
        s ??= "";
        // Neutralize spreadsheet formula injection.
        if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
