using System.Diagnostics;
using MigrateToCopilot.Core;

namespace MigrateToCopilot.App;

/// <summary>Single-window desktop UI. Built in code (no designer file) to keep the project small and reviewable.</summary>
internal sealed class MainForm : Form
{
    private readonly string _settingsPath;
    private AppSettings _settings;

    // 1. Claude usage
    private readonly RadioButton _rbApi = new() { Text = "Claude Analytics API", AutoSize = true, Checked = true };
    private readonly RadioButton _rbJson = new() { Text = "Saved Claude activity file (.json)", AutoSize = true };
    private readonly RadioButton _rbDemo = new() { Text = "Demo data (fictional company)", AutoSize = true };
    private readonly TextBox _apiKey = new() { UseSystemPasswordChar = true, Width = 360, PlaceholderText = "Analytics API key with read:analytics scope" };
    private readonly NumericUpDown _days = new() { Minimum = 7, Maximum = 366, Value = 90, Width = 70 };
    private readonly TextBox _jsonPath = new() { Width = 360, ReadOnly = true };
    private readonly Button _jsonBrowse = new() { Text = "Browse…", AutoSize = true };

    // 2. Microsoft 365 licenses
    private readonly RadioButton _rbGraph = new() { Text = "Connect to Microsoft 365 (admin sign-in, read-only)", AutoSize = true };
    private readonly RadioButton _rbCsv = new() { Text = "Import license CSV (no consent needed)", AutoSize = true, Checked = true };
    private readonly RadioButton _rbNone = new() { Text = "Skip: Claude usage only", AutoSize = true };
    private readonly CheckBox _copilotUsage = new() { Text = "Include Copilot usage (needs Reports.Read.All)", AutoSize = true, Checked = true };
    private readonly Label _graphStatus = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly TextBox _csvPath = new() { Width = 360, ReadOnly = true };
    private readonly Button _csvBrowse = new() { Text = "Browse…", AutoSize = true };
    private readonly LinkLabel _csvHelp = new() { Text = "How to export it", AutoSize = true };
    private readonly CheckBox _seatsKnown = new() { Text = "Copilot licenses purchased:", AutoSize = true };
    private readonly NumericUpDown _seats = new() { Minimum = 0, Maximum = 1_000_000, Width = 90, Enabled = false };
    private readonly Label _demoLicNote = new() { Text = "Demo mode uses a sample Microsoft 365 tenant.", AutoSize = true, ForeColor = Color.DimGray, Visible = false };

    // 3. Options
    private readonly NumericUpDown _claudeCost = Money();
    private readonly NumericUpDown _copilotCost = Money();
    private readonly TextBox _currency = new() { Width = 50 };
    private readonly CheckBox _pseudo = new() { Text = "Pseudonymize names and emails in the reports", AutoSize = true };
    private readonly TextBox _outFolder = new() { Width = 360 };
    private readonly Button _outBrowse = new() { Text = "Browse…", AutoSize = true };
    private readonly Button _editRules = new() { Text = "Edit scoring rules…", AutoSize = true };

    // Run
    private readonly Button _run = new() { Text = "Run analysis", AutoSize = true, Height = 34, Font = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold) };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly Button _openReport = new() { Text = "Open report", AutoSize = true, Enabled = false };
    private readonly Button _openExcel = new() { Text = "Open Excel", AutoSize = true, Enabled = false };
    private readonly Button _openFolder = new() { Text = "Open folder", AutoSize = true, Enabled = false };

    private CancellationTokenSource? _cts;
    private ReportFiles? _files;

    public MainForm()
    {
        Text = "MigrateTo-Copilot: Claude to Microsoft 365 Copilot";
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 760);
        Size = new Size(880, 860);

        _settingsPath = ResolveSettingsPath();
        _settings = AppSettings.LoadOrCreate(_settingsPath);
        BuildLayout();
        LoadFromSettings();
        WireEvents();
        UpdateEnabled();
    }

    private static NumericUpDown Money() => new() { Minimum = 0, Maximum = 10_000, DecimalPlaces = 2, Increment = 1, Width = 90 };

    /// <summary>Next to the .exe if that folder is writable, otherwise %APPDATA%\MigrateToCopilot.</summary>
    private static string ResolveSettingsPath()
    {
        var local = Path.Combine(AppContext.BaseDirectory, AppSettings.DefaultFileName);
        if (File.Exists(local)) return local;
        try
        {
            var probe = Path.Combine(AppContext.BaseDirectory, ".write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return local;
        }
        catch
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MigrateToCopilot");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, AppSettings.DefaultFileName);
        }
    }

    // ---------- Layout ----------
    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12), AutoScroll = true };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        // 1. Claude
        var g1 = Group("1. Claude usage");
        var f1 = Stack();
        f1.Controls.Add(_rbApi);
        f1.Controls.Add(Row(Indent(), new Label { Text = "API key:", AutoSize = true, Margin = LabelMargin }, _apiKey,
            new Label { Text = "Days:", AutoSize = true, Margin = LabelMargin }, _days));
        f1.Controls.Add(Row(Indent(), Hint("Create the key in claude.ai › Organization settings (Claude Enterprise, owner only). It's kept in memory and never saved.")));
        f1.Controls.Add(_rbJson);
        f1.Controls.Add(Row(Indent(), _jsonPath, _jsonBrowse));
        f1.Controls.Add(_rbDemo);
        g1.Controls.Add(f1);
        root.Controls.Add(g1);

        // 2. Licenses
        var g2 = Group("2. Microsoft 365 licenses");
        var f2 = Stack();
        f2.Controls.Add(_demoLicNote);
        f2.Controls.Add(_rbGraph);
        f2.Controls.Add(Row(Indent(), _copilotUsage));
        f2.Controls.Add(Row(Indent(), _graphStatus));
        f2.Controls.Add(_rbCsv);
        f2.Controls.Add(Row(Indent(), _csvPath, _csvBrowse, _csvHelp));
        f2.Controls.Add(_rbNone);
        f2.Controls.Add(Row(_seatsKnown, _seats, Hint("Read automatically when connected to Microsoft 365; enter it for CSV.")));
        g2.Controls.Add(f2);
        root.Controls.Add(g2);

        // 3. Options
        var g3 = Group("3. Options");
        var f3 = Stack();
        f3.Controls.Add(Row(new Label { Text = "Monthly cost per seat: Claude", AutoSize = true, Margin = LabelMargin }, _claudeCost,
            new Label { Text = "Copilot", AutoSize = true, Margin = LabelMargin }, _copilotCost,
            new Label { Text = "Currency", AutoSize = true, Margin = LabelMargin }, _currency,
            Hint("Leave at 0 to skip the savings estimate.")));
        f3.Controls.Add(Row(new Label { Text = "Save reports to:", AutoSize = true, Margin = LabelMargin }, _outFolder, _outBrowse));
        f3.Controls.Add(Row(_pseudo, _editRules));
        g3.Controls.Add(f3);
        root.Controls.Add(g3);

        root.Controls.Add(Row(_run, _cancel));

        var logBox = new GroupBox { Text = "Progress", Dock = DockStyle.Fill, Padding = new Padding(8), MinimumSize = new Size(0, 140) };
        logBox.Controls.Add(_log);
        root.Controls.Add(logBox);

        root.Controls.Add(Row(_openReport, _openExcel, _openFolder));
    }

    private static readonly Padding LabelMargin = new(3, 7, 3, 3);
    private static GroupBox Group(string text) => new() { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Padding = new Padding(10, 6, 10, 8) };
    private static FlowLayoutPanel Stack() => new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
        p.Controls.AddRange(controls);
        return p;
    }
    private static Control Indent() => new Panel { Width = 18, Height = 1 };
    private static Label Hint(string t) => new() { Text = t, AutoSize = true, ForeColor = Color.DimGray, Margin = LabelMargin, MaximumSize = new Size(560, 0) };

    // ---------- Settings ----------
    private void LoadFromSettings()
    {
        _days.Value = Math.Clamp(_settings.LookbackDays, 7, 366);
        _claudeCost.Value = Math.Clamp(_settings.ClaudeSeatMonthlyCost, 0, 10_000);
        _copilotCost.Value = Math.Clamp(_settings.CopilotSeatMonthlyCost, 0, 10_000);
        _currency.Text = _settings.Currency;
        _pseudo.Checked = _settings.PseudonymizeUsers;
        _copilotUsage.Checked = _settings.IncludeCopilotUsage;
        _outFolder.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MigrateToCopilot Reports");
        _graphStatus.Text = _settings.HasEntraClientId
            ? "Uses app registration " + _settings.EntraClientId
            : "Not set up yet: add your app registration's client ID to the settings file (see docs/ENTRA-SETUP.md).";
    }

    private void SaveToSettings()
    {
        _settings.LookbackDays = (int)_days.Value;
        _settings.ClaudeSeatMonthlyCost = _claudeCost.Value;
        _settings.CopilotSeatMonthlyCost = _copilotCost.Value;
        _settings.Currency = string.IsNullOrWhiteSpace(_currency.Text) ? "USD" : _currency.Text.Trim().ToUpperInvariant();
        _settings.PseudonymizeUsers = _pseudo.Checked;
        _settings.IncludeCopilotUsage = _copilotUsage.Checked;
        try { _settings.Save(_settingsPath); } catch { /* not fatal */ }
    }

    // ---------- Events ----------
    private void WireEvents()
    {
        foreach (var rb in new[] { _rbApi, _rbJson, _rbDemo, _rbGraph, _rbCsv, _rbNone })
            rb.CheckedChanged += (_, _) => UpdateEnabled();
        _seatsKnown.CheckedChanged += (_, _) => _seats.Enabled = _seatsKnown.Checked;

        _jsonBrowse.Click += (_, _) => Pick(_jsonPath, "Claude activity (*.json)|*.json|All files (*.*)|*.*");
        _csvBrowse.Click += (_, _) => Pick(_csvPath, "CSV files (*.csv)|*.csv|All files (*.*)|*.*");
        _outBrowse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _outFolder.Text, ShowNewFolderButton = true };
            if (d.ShowDialog(this) == DialogResult.OK) _outFolder.Text = d.SelectedPath;
        };
        _csvHelp.LinkClicked += (_, _) => MessageBox.Show(this,
            "In the Microsoft 365 admin center, go to Users › Active users, then select Export users.\n\n" +
            "The export includes each user's principal name, department and licenses. MigrateTo-Copilot recognizes Microsoft 365 Copilot licenses by name.\n\n" +
            "You can also use any CSV with an Email column and a HasCopilot column (Yes/No).",
            "License CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
        _editRules.Click += (_, _) =>
        {
            SaveToSettings();
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_settingsPath}\"") { UseShellExecute = true });
            MessageBox.Show(this, "Save the file in Notepad, then run the analysis again. The new rules are read on each run.", "Scoring rules");
        };
        _run.Click += async (_, _) => await RunAsync();
        _cancel.Click += (_, _) => _cts?.Cancel();
        _openReport.Click += (_, _) => Open(_files?.Html);
        _openExcel.Click += (_, _) => Open(_files?.Excel);
        _openFolder.Click += (_, _) => Open(_files != null ? Path.GetDirectoryName(_files.Html) : null);
        FormClosing += (_, _) => SaveToSettings();
    }

    private void Pick(TextBox target, string filter)
    {
        using var d = new OpenFileDialog { Filter = filter };
        if (d.ShowDialog(this) == DialogResult.OK) target.Text = d.FileName;
    }

    private static void Open(string? path)
    {
        if (!string.IsNullOrEmpty(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void UpdateEnabled()
    {
        _apiKey.Enabled = _days.Enabled = _rbApi.Checked;
        _jsonPath.Enabled = _jsonBrowse.Enabled = _rbJson.Checked;
        bool demo = _rbDemo.Checked;
        _demoLicNote.Visible = demo;
        foreach (var c in new Control[] { _rbGraph, _rbCsv, _rbNone, _copilotUsage, _graphStatus, _csvPath, _csvBrowse, _csvHelp, _seatsKnown })
            c.Enabled = !demo;
        if (!demo)
        {
            _copilotUsage.Enabled = _graphStatus.Enabled = _rbGraph.Checked;
            _csvPath.Enabled = _csvBrowse.Enabled = _csvHelp.Enabled = _rbCsv.Checked;
        }
        _seats.Enabled = !demo && _seatsKnown.Checked;
    }

    // ---------- Run ----------
    private async Task RunAsync()
    {
        var o = new RunOptions { OutputFolder = _outFolder.Text.Trim() };
        if (string.IsNullOrEmpty(o.OutputFolder)) { Warn("Choose a folder to save the reports in."); return; }

        if (_rbApi.Checked)
        {
            if (string.IsNullOrWhiteSpace(_apiKey.Text)) { Warn("Enter the Claude Analytics API key, or choose demo data."); return; }
            o.ClaudeSource = ClaudeSourceKind.Api;
            o.ClaudeApiKey = _apiKey.Text.Trim();
        }
        else if (_rbJson.Checked)
        {
            if (!File.Exists(_jsonPath.Text)) { Warn("Choose a saved Claude activity .json file."); return; }
            o.ClaudeSource = ClaudeSourceKind.JsonFile;
            o.ClaudeJsonPath = _jsonPath.Text;
        }
        else
        {
            o.ClaudeSource = ClaudeSourceKind.Demo;
            o.LicenseSource = LicenseSourceKind.Demo;
        }

        if (!_rbDemo.Checked)
        {
            if (_rbGraph.Checked)
            {
                if (!_settings.HasEntraClientId)
                {
                    Warn("\"Connect to Microsoft 365\" needs an Entra app registration. Add its client ID as entraClientId in the settings file (Edit scoring rules… opens it), or use Import license CSV.");
                    return;
                }
                o.LicenseSource = LicenseSourceKind.Graph;
                var auth = new EntraAuth(_settings.EntraClientId, _settings.EntraTenant);
                o.GraphTokenProvider = (reports, ct) =>
                {
                    Log("A browser window will open. Sign in with an admin account for the customer's tenant.");
                    return auth.SignInInteractiveAsync(reports, ct);
                };
            }
            else if (_rbCsv.Checked)
            {
                if (!File.Exists(_csvPath.Text)) { Warn("Choose the license CSV file."); return; }
                o.LicenseSource = LicenseSourceKind.Csv;
                o.LicenseCsvPath = _csvPath.Text;
            }
            if (_seatsKnown.Checked) o.CopilotSeatsPurchased = (int)_seats.Value;
        }

        SaveToSettings();
        _settings = AppSettings.LoadOrCreate(_settingsPath); // pick up any manual rule edits

        _cts = new CancellationTokenSource();
        SetBusy(true);
        _log.Clear();
        var progress = new Progress<string>(Log);
        try
        {
            var (result, files) = await Pipeline.RunAsync(o, _settings, progress, _cts.Token);
            _files = files;
            Log("");
            Log($"Done. Move {result.Users.Count(u => u.Tier == Tier.Move)} · Review {result.Users.Count(u => u.Tier == Tier.Review)} · Keep {result.Users.Count(u => u.Tier == Tier.Keep)}");
            foreach (var n in result.Notes) Log("Note: " + n);
            _openReport.Enabled = _openExcel.Enabled = _openFolder.Enabled = true;
            Open(files.Html);
        }
        catch (OperationCanceledException) { Log("Cancelled."); }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "MigrateTo-Copilot", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
            _cts.Dispose();
            _cts = null;
        }
    }

    private void SetBusy(bool busy)
    {
        _run.Enabled = !busy;
        _cancel.Enabled = busy;
        UseWaitCursor = busy;
        _cancel.UseWaitCursor = false;
    }

    private void Log(string line) => _log.AppendText((_log.TextLength > 0 ? Environment.NewLine : "") + line);
    private void Warn(string msg) => MessageBox.Show(this, msg, "MigrateTo-Copilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
