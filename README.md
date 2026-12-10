# MigrateTo-Copilot

Find out which Claude users can move to Microsoft 365 Copilot without losing capability, using how they actually use Claude and the licenses they already have.

> **Requires Claude Enterprise.** The Claude Analytics API this tool reads is available only to Enterprise organizations. Team, Pro, Max and Console (API) plans aren't supported. See [Supported Claude plans](#supported-claude-plans).

**[⬇ Get the application](#get-the-application)** · [Live demo report](https://michaelkmorrison.github.io/MigrateTo-Copilot/demo/) · [Report an issue](../../issues)

MigrateTo-Copilot is a Windows tool for Microsoft 365 admins and partners. It reads per-user activity from the **Claude Enterprise Analytics API** and scores how much each person depends on Claude-specific features: Claude Code, Cowork agent tasks, skills, connectors, Projects and more. It then matches that against **Microsoft 365 license data** and sorts each person into one of three groups:

| Recommendation | Who | Typical licensing action |
|---|---|---|
| **Move** | Mostly chat, mostly inside Office apps, or inactive | Give a Copilot license (or use one they already have) and free the Claude seat |
| **Review** | Uses a few Claude-only features | Ask the user before changing anything |
| **Keep** | Developers, agent builders, heavy skill and connector users | Keep Claude; reclaim Copilot if they don't use it |

The output is an interactive HTML report, an Excel workbook, and a CSV for Power BI, plus an estimate of license savings.

![Report overview](docs/images/report.png)

**[Open the live demo report](https://michaelkmorrison.github.io/MigrateTo-Copilot/demo/)** (fictional Contoso data).

## What it reads, and what it doesn't

- **Claude:** activity *counts* per user (messages, sessions, skills used, and so on) from the Analytics API. It never reads conversation content.
- **Microsoft 365 (optional):** users, departments, license assignments, and optionally Copilot last-activity dates. Read-only.
- Everything runs on the admin's PC. Nothing is sent anywhere except the Claude and Microsoft APIs. See [docs/SECURITY.md](docs/SECURITY.md).

## Status: looking for testers

So far the tool has only run on its built-in mock/demo data, which copies the documented response format of the Claude Enterprise Analytics API. It hasn't been run against a real Claude Enterprise org yet. I'd greatly appreciate it if someone running Claude Enterprise could test it.

Your first run with a real key will confirm it end to end. If anything doesn't parse, the raw response is saved as `claude-activity_*.json` next to the report. Please send it to me, or attach it to a [GitHub issue](../../issues), to help debug the app. The file contains users' email addresses, so replace them with placeholders before sharing it.

## Get the application

The Windows .exe files aren't in the repo's code. They're attached to each [release](https://github.com/MichaelKMorrison/MigrateTo-Copilot/releases/latest) as a zip.

- **Release page:** https://github.com/MichaelKMorrison/MigrateTo-Copilot/releases/latest
- **Direct download (latest version):** https://github.com/MichaelKMorrison/MigrateTo-Copilot/releases/latest/download/MigrateToCopilot-win-x64.zip

From the release page:

1. Open the link (no GitHub sign-in needed).
2. Under **Assets**, click **MigrateToCopilot-win-x64.zip** (about 97 MB).
3. Unzip it. Inside are:
   - `MigrateToCopilot.exe`, the desktop app
   - `MigrateToCopilot.Cli.exe`, the command line tool
   - the settings file, the license CSV template and the docs

> **Windows SmartScreen warning:** the .exe files aren't code-signed yet, so Windows warns the first time you run one. Click **More info › Run anyway**. If your organization blocks unsigned apps, ask IT to allow it, or [build it from source](#building-from-source).

Release downloads don't expire. Builds of unreleased changes are under [Actions](../../actions) › a build › **Artifacts** (signed-in users only, kept for 90 days).

## Quick start

1. Download and unzip `MigrateToCopilot-win-x64.zip` (see [Get the application](#get-the-application)).
2. Run `MigrateToCopilot.exe`. It's self-contained, so no .NET install is needed.
3. Pick **Demo data** and select **Run analysis** to see a sample report.

For a real tenant:

| Step | What you need |
|---|---|
| **1. Claude usage** | A Claude **Enterprise** org, and an Analytics API key with the `read:analytics` scope, created by an org owner in claude.ai. |
| **2. Licenses** (choose one) | **Connect to Microsoft 365:** admin sign-in with one-time consent ([setup](docs/ENTRA-SETUP.md)).<br>**Import license CSV:** the admin center's *Active users* export, with no consent needed ([format](docs/LICENSE-CSV.md)).<br>**Skip:** Claude usage only. |
| **3. Options** | Monthly seat costs (for the savings estimate), output folder, pseudonymization. |

The Claude API key stays in memory and is never saved. Each run also saves the raw Claude usage as `claude-activity_*.json`, so you can re-run with different rules without calling the API again.

## Command line

`MigrateToCopilot.Cli.exe` does the same thing in scripts:

```powershell
MigrateToCopilot.Cli --demo
$env:CLAUDE_ANALYTICS_API_KEY = "<key>"
MigrateToCopilot.Cli --license-csv users.csv --copilot-seats 300 --claude-cost 30 --copilot-cost 30
MigrateToCopilot.Cli --graph --out C:\Reports          # device-code sign-in to Microsoft 365
MigrateToCopilot.Cli --claude-json claude-activity_20260910-20261208.json --license-csv users.csv
```

Run `MigrateToCopilot.Cli --help` for all options.

## Tuning the scoring

Rules, thresholds, Copilot license detection and costs live in `MigrateToCopilot.settings.json` next to the .exe. It's created on first run; a copy is in [samples/](samples/MigrateToCopilot.settings.json). In the app, **Edit scoring rules…** opens it. See [docs/SCORING.md](docs/SCORING.md) for how scores work and every metric you can use.

## Building from source

Requires the .NET 8 SDK on Windows.

```powershell
dotnet build MigrateToCopilot.sln -c Release
dotnet run --project tests/MigrateToCopilot.Tests             # tests
dotnet publish src/MigrateToCopilot.App -c Release -r win-x64 -o out/app   # single .exe
```

The core library has **no third-party dependencies**: Graph calls, Entra sign-in (OAuth 2.0 with PKCE), CSV and Excel output are all plain .NET, which keeps security reviews short.

GitHub Actions builds, tests and packages on every push. To sign the executables, add `SIGNING_CERT_BASE64` and `SIGNING_CERT_PASSWORD` repository secrets. Publish a release on GitHub (or push a `v*` tag) and the build attaches the .exe zip to it.

| Folder | Contents |
|---|---|
| `src/MigrateToCopilot.Core` | API clients, CSV import, scoring, report writers |
| `src/MigrateToCopilot.App` | Windows desktop app (WinForms) |
| `src/MigrateToCopilot.Cli` | Command line tool |
| `tests/MigrateToCopilot.Tests` | Dependency-free test runner |
| `docs/` | Setup, scoring and security notes |

## Supported Claude plans

| Claude plan | Supported | Why |
|---|---|---|
| **Enterprise** | ✅ Yes | The Analytics API (`/v1/organizations/analytics/users`) is available to Enterprise organizations, with a `read:analytics` key created by an org owner. |
| **Team** | ❌ No | Team organizations can't use the Analytics API or the Admin API. |
| **Pro / Max** (individual) | ❌ No | Individual plans have no organization-wide admin analytics. |
| **Console (API)** | ❌ No | Console organizations have Claude Code analytics only, with no per-user chat or Cowork activity. |
| **Claude through AWS, Google Cloud or Microsoft Foundry** | ❌ No | Usage is reported by the cloud provider, not the Claude Analytics API. |

Without an Enterprise org, you can still run the **Demo data** mode to see how the tool and its report work.

## Limits

- Usage counts show *how* people use Claude, not how valuable the work is. Confirm Review and borderline Move users with the people themselves before changing licenses.
- Claude and Microsoft 365 accounts are matched by email. Users with different addresses show as *Not found in Microsoft 365*.
- Copilot features differ by license and change often. Check that the capabilities a group relies on are available in the customer's Copilot plan.
- The Analytics API data lags about a day.
