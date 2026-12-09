# Security and privacy

A summary for customer security reviews.

## Data flow

```
Admin PC (MigrateToCopilot.exe)
  ├─► api.anthropic.com          GET /v1/organizations/analytics/users   (Analytics API key, read:analytics)
  ├─► login.microsoftonline.com  admin sign-in (OAuth 2.0 + PKCE, delegated)
  ├─► graph.microsoft.com        GET users, subscribedSkus, Copilot usage report
  └─► local disk                 reports in the chosen output folder
```

There's no server, no telemetry and no other network traffic.

## What is read

| Source | Data | Not read |
|---|---|---|
| Claude Analytics API | Per-user activity **counts** and email address | Conversations, prompts, files, chat content |
| Microsoft Graph | UPN, mail, display name, department, job title, account enabled, assigned license IDs, tenant subscriptions, Copilot last-activity dates | Mail, files, Teams messages, Copilot prompts |

## Credentials

- **Claude API key:** typed in by the admin (or read from an environment variable on the command line), held in memory for the run, and never written to disk, settings or logs. Use a dedicated key with only `read:analytics`, and revoke it after the engagement.
- **Microsoft sign-in:** delegated permissions only, so the tool can never do more than the signed-in admin. All permissions are read-only. The access token lives in memory and isn't cached to disk, and no client secret exists.

## Outputs

Reports contain names, emails, departments and usage counts. Treat them as personnel data:

- Save them to a location with access limited to the licensing team.
- Turn on **Pseudonymize names and emails** to replace people with stable IDs (`user-1a2b3c4d`) when sharing results more widely.
- The saved `claude-activity_*.json` has the raw counts and emails; delete it when it's no longer needed.
- CSV and Excel cells that start with `=`, `+`, `-` or `@` are escaped to prevent formula injection.

## Supply chain

The core library uses only the .NET base class library: no NuGet packages. Builds run in GitHub Actions from this repository. Sign releases with your organization's code-signing certificate (see the README).
