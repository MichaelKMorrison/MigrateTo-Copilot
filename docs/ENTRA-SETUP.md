# Setting up "Connect to Microsoft 365"

"Connect to Microsoft 365" reads licenses directly from Microsoft Graph. It needs an **app registration** in Microsoft Entra ID. You only create it once: as a partner you can register one multi-tenant app in your own tenant and use it with every customer. If you'd rather not, use **Import license CSV** instead; it needs no consent.

## 1. Create the app registration (once)

1. Go to **Microsoft Entra admin center › Applications › App registrations › New registration**.
2. **Name:** `MigrateTo-Copilot`
3. **Supported account types:**
   - *Accounts in any organizational directory (multitenant)* to use it with customer tenants, or
   - *Accounts in this organizational directory only* for a single tenant (then set `entraTenant` to your tenant ID).
4. **Redirect URI:** platform **Public client/native (mobile & desktop)**, value `http://localhost`. (After registration this appears under **Authentication** as the *Mobile and desktop applications* platform.)
5. Select **Register** and copy the **Application (client) ID**.
6. Under **Authentication**, set **Allow public client flows** to **Yes**. The command line's device-code sign-in needs this.
7. Under **API permissions › Add a permission › Microsoft Graph › Delegated permissions**, add:

| Permission | Why |
|---|---|
| `User.Read.All` | Users, departments, and which licenses each person has |
| `Organization.Read.All` | The tenant's subscriptions: how many Copilot seats were bought and how many are free |
| `Reports.Read.All` | *Optional.* Copilot last-activity dates, to spot unused Copilot licenses |

No client secret or certificate is needed. The app is a public client and only acts as the signed-in admin.

## 2. Point the tool at it

Open `MigrateToCopilot.settings.json` next to the .exe (in the app: **Edit scoring rules…**) and set:

```json
"entraClientId": "<Application (client) ID>",
"entraTenant": "organizations"
```

Ship that settings file next to the .exe for your customers.

## 3. Consent in each customer tenant (once per tenant)

The first time an admin from a customer tenant signs in, Microsoft asks for consent. A **Global Administrator** or **Privileged Role Administrator** must accept it for the organization. After that, any admin with a suitable role can run the tool:

- **Users and licenses:** Global Reader, User Administrator, or License Administrator.
- **Copilot usage:** Reports Reader, Global Reader, or Usage Summary Reports Reader.

Alternatively, a Global Admin can pre-approve with this URL:

```
https://login.microsoftonline.com/<customer-tenant-id>/adminconsent?client_id=<client-id>
```

## What the tool does with Graph

Only these read requests:

- `GET /v1.0/subscribedSkus`
- `GET /v1.0/users?$select=userPrincipalName,mail,displayName,department,jobTitle,accountEnabled,assignedLicenses`
- `GET /v1.0/copilot/reports/getMicrosoft365CopilotUsageUserDetail(period='D90')`, falling back to the `/beta/reports/...` path (only when Copilot usage is turned on)

The access token is held in memory for the run and never written to disk.

## Common errors

| Message | Fix |
|---|---|
| An administrator hasn't approved this app's permissions | Have a Global Admin sign in once and accept the consent prompt, or use the admin consent URL above. |
| App registration wasn't found | Check `entraClientId`, and that the app is multi-tenant if you're signing in to a customer tenant. |
| Missing redirect URI | Add `http://localhost` under the Mobile and desktop applications platform. |
| Copilot usage: user names are hidden | In the Microsoft 365 admin center: **Settings › Org settings › Services › Reports**, clear *Display concealed user, group, and site names*. |
