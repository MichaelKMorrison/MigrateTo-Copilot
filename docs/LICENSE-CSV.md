# License CSV format

"Import license CSV" works without any Microsoft Graph consent. Two formats are accepted.

## Option A: Microsoft 365 admin center export (recommended)

1. Microsoft 365 admin center › **Users › Active users**.
2. Select **Export users** and save the CSV.
3. In the tool, choose **Import license CSV**, select the file, and enter **Copilot licenses purchased** (from **Billing › Licenses**) so unassigned seats are counted.

The tool reads these columns: `User principal name`, `Display name`, `Department`, `Title`, `Licenses`, `Block credential`. `Licenses` lists names joined with `+`, such as `Microsoft 365 E5+Microsoft 365 Copilot`.

A user counts as having Copilot when a license name contains any entry in `copilotDetection.licenseNameContains`, unless it also matches `copilotDetection.exclude`. By default, Copilot Studio, Copilot Chat and Copilot Credits are excluded. If your tenant shows different names, adjust both lists in the settings file.

## Option B: Simple file

Any CSV with an email column and a Copilot flag:

```csv
Email,Display name,Department,HasCopilot
ann.lee@contoso.com,Ann Lee,Sales,No
raj.patel@contoso.com,Raj Patel,Finance,Yes
```

A template is in [samples/license-template.csv](../samples/license-template.csv).

Recognized column names (case-insensitive):

| Field | Accepted headers |
|---|---|
| Email (required) | User principal name, UserPrincipalName, UPN, Email, Email address, Mail, Sign-in name |
| Copilot | HasCopilot, Has Copilot, Copilot, Copilot license (Yes/No, True/False, 1/0), **or** a Licenses column |
| Name | Display name, DisplayName, Name, Full name |
| Department | Department |
| Title | Title, Job title, JobTitle |
| Blocked | Block credential, Sign-in blocked |

Claude users are matched to rows by email, ignoring case.
