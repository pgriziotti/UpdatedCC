# .NET 8 / Modern Azure services migration guide

This page documents the end-to-end migration of this solution away from the deprecated
.NET Framework / classic Azure components (Azure Front Door classic, non-isolated Azure
Functions, `Microsoft.Azure.Cosmos.Table`, Bot Builder v3/early v4, etc.) to supported,
modern equivalents, and the real-world issues encountered and fixed while deploying and
testing a live instance end-to-end.

It is split into two parts:

* **What changed** — the infrastructure and code modernization itself (Phase 1/Phase 2).
* **What we had to fix after deploying** — issues that only showed up once the solution was
  actually running in a real tenant, including tenant-specific governance policies that are
  **not part of this repository's templates** and must be handled per-environment.

## 1. Infrastructure modernization (Bicep/ARM)

* Classic Azure Front Door (`Microsoft.Network/frontDoors`) replaced with **Azure Front Door
  Standard** (`Microsoft.Cdn/profiles` + `afdEndpoints` + `originGroups` + `routes`). The
  resulting hostname now has a random suffix (e.g. `contoso-ab12cd34ef.b01.azurefd.net`)
  instead of the classic deterministic `<name>.azurefd.net` — always read it from the
  deployment output (`appDomain`), never assume it in advance.
* Storage account upgraded to `StorageV2`, `allowSharedKeyAccess: false` (every consumer uses
  managed identity / Azure RBAC instead of account keys).
* Key Vault switched to RBAC authorization (`enableRbacAuthorization: true`) instead of
  classic access policies.
* Azure Bot Service resources now use `msaAppType: SingleTenant` + `msaAppTenantId` — **Azure
  Bot Service no longer supports creating multitenant bots**. The matching Azure AD app
  registrations for the User and Author bots must be `AzureADMyOrg` (single tenant) sign-in
  audience, or Bot Service resource creation fails.

## 2. Code modernization

* Upgraded to **.NET 8** across the Web App and all 3 Azure Functions.
* The 3 Azure Functions (Prep, Send, Data) were migrated to the **isolated worker model**
  (`dotnet-isolated`), replacing the legacy in-process model.
* Replaced `Microsoft.Azure.Cosmos.Table` with **`Azure.Data.Tables`**.
* Upgraded **Microsoft Graph SDK to v5** and **Bot Builder to 4.22.9**.
* Removed `System.Drawing.Common` (no longer supported cross-platform on .NET 8).
* CI/CD (`deploy.app.cmd`, `deploy.function.cmd`, GitHub Actions workflow) updated from
  `nuget.exe` / `MSBuild.exe` to `dotnet restore` / `dotnet publish`.

### Frontend: TeamsJS v1 → v2 migration

The React client app (`Source/CompanyCommunicator/ClientApp`) originally used
**`@microsoft/teams-js` v1.4.2** — a callback-based SDK that Microsoft Teams' modern client
(both web and, with less consistent results, desktop) no longer reliably supports.

**Symptom:** tabs and dialogs (the "Company Communicator" tab, "New message", "Manage
Groups", etc.) got stuck on an infinite loading spinner, because:

* TeamsJS v1's silent SSO flow (`microsoftTeams.authentication.getAuthToken`) relies on a
  hidden iframe reading a third-party cookie — modern browsers (Edge/Chrome) block
  third-party cookies in cross-origin iframes by default, so the hidden iframe never gets a
  response and the callback is simply never invoked (no success, no failure — nothing).
* Because the old code used callback-based `.then()`/no-`.catch()` chains with no fallback
  path, a stuck/failed network or auth call left the component's `loading`/`loader` state
  `true` forever.

**Fix:** migrated the whole client app to **`@microsoft/teams-js` v2.19.0** (pinned to a
version that does not bundle a vendored `uuid` ESM build incompatible with CRA 4 / webpack 4
— newer 2.x versions do, see "Dependency drift" below):

* `microsoftTeams.initialize()` / `getContext(callback)` → `await app.initialize()` /
  `await app.getContext()`.
* `microsoftTeams.authentication.getAuthToken({ successCallback, failureCallback })` →
  `await microsoftTeams.authentication.getAuthToken()` wrapped in `try/catch`.
* `microsoftTeams.settings.*` (configurable tab) → `microsoftTeams.pages.config.*`.
* `microsoftTeams.tasks.startTask`/`submitTask` (dialogs/task modules) →
  `microsoftTeams.dialog.url.open`/`submit`. A small helper,
  `src/apis/teamsDialogHelper.ts`, bridges the old flat `{ url, title, height, width,
  fallbackUrl }` shape used throughout the codebase to the v2 `UrlDialogInfo` shape, to avoid
  rewriting every call site.
* Added defensive `.catch()` handlers around `getAppSettings()` calls (`config.tsx`,
  `newMessage.tsx`, `tabContainer.tsx`, `sendConfirmationTaskModule.tsx`) so a failed
  settings call can no longer leave a spinner stuck forever — it now fails gracefully instead.

### Dependency drift (no committed `package-lock.json`)

This project's `ClientApp` has never committed a `package-lock.json`, so every fresh
`npm install` re-resolves every floating caret (`^x.y.z`) dependency range against whatever
is currently published on the npm registry at install time. Landing the TeamsJS v2 migration
surfaced three dependency-drift issues that are worth knowing about if you hit similar CI/Kudu
build failures in the future:

* `@microsoft/teams-js@2.59.0` (latest 2.x at the time) vendors a modern `uuid` ESM build
  (using optional chaining, `?.`) inside its own `dist` folder, which CRA 4's webpack 4
  cannot parse (`Module parse failed: Unexpected token`). **Pinned to `2.19.0`** (exact
  version, no caret), which uses the same Promise-based v2 API but does not bundle this
  dependency.
* `tslint` / `tslint-microsoft-contrib` were unused dev dependencies (no `lint` script
  referenced them) whose peer dependency on `typescript ^2/^3` caused an `npm ERESOLVE`
  conflict once `typescript` was bumped to `^4.9.5` (required for optional chaining used by
  the new TeamsJS v2 `Context` shape). **Removed** rather than worked around with
  `--legacy-peer-deps` (that flag changes dependency resolution for the whole tree and
  reintroduced a different, worse bug below).
  Note: `typescript` itself was bumped from the originally pinned `3.5.1` because TS 3.5 does
  not support the `?.` (optional chaining) syntax needed to read the new, more deeply nested
  TeamsJS v2 `Context` object.
* `office-ui-fabric-react`'s own dependency on `@uifabric/utilities` (`^6.39.3`) resolved to
  `7.38.2` pulled in transitively, which broke an `autobind` import used internally by
  `FloatingPicker` (`Attempted import error: 'autobind' is not exported`). Fixed with an npm
  **`overrides`** entry in `package.json` pinning `@uifabric/utilities` to `6.39.3`.

**Takeaway:** if a future `npm install` in CI/Kudu starts failing for a reason unrelated to
your own change, suspect dependency drift first — check what actually got resolved
(`node_modules/<pkg>/package.json`) vs. what you expect, before assuming the code itself is
broken.

### Leftover temporary hack reintroducing the bug it meant to avoid

`newMessage.tsx` contained a leftover "temporary fix to bypass Front Door" that rewrote the
API base URL for that component only, from the Front Door hostname to the raw
`*.azurewebsites.net` hostname. In this deployment that hostname does not resolve
(`net::ERR_NAME_NOT_RESOLVED`), so every call from "New message" failed immediately — and
because the accompanying `catch` block referenced the (never assigned, since the request
never succeeded) `response` variable, it also threw `Cannot read properties of undefined
(reading 'data')`, leaving the component's loader stuck forever. **Removed the hack**
(restored the normal Front-Door-relative base URL used by every other component) and fixed
the `catch` block to log the error instead of touching the undefined variable. If you see an
unexplained infinite spinner on a single tab/dialog while others work fine, grep the
component for any hardcoded hostname overrides before assuming it is a TeamsJS/auth problem.

## 3. Teams app manifest schema updates

* `supportsChannelFeatures` must be set at the **manifest root** (not inside
  `configurableTabs`), as a **string** `"tier1"` (not an array), and requires
  **manifest schema v1.25 or later** (`$schema`/`manifestVersion`). Using it on an older
  schema version (even v1.17) fails validation with "the schema does not allow additional
  properties".
* `packageName` was **deprecated in schema v1.17** (the same release that introduced the
  "shared/private channels" feature) — remove it from manifests that target v1.17+, or
  Teams rejects the upload with "has not been defined and the schema does not allow
  additional properties".
* A generic Teams Admin Center upload error ("We can't upload the app. Try again.") with no
  further detail can simply mean the admin-side app catalog upload path behaves differently
  from uploading directly into a team/channel — if TAC gives you a non-specific error, try
  uploading the same, unmodified package directly into a team instead.

## 4. Azure AD app registration ("Expose an API") on a Front Door custom domain

Many tenants enforce a security policy that blocks setting a custom **Application ID URI**
(`api://<hostname>`) unless the hostname is a *tenant-verified custom domain* — which a Front
Door Standard hostname (`*.azurefd.net`) never is. Symptom:
`identifierUris must contain a tenant verified domain`.

**Fix:** set `requestedAccessTokenVersion: 2` on the app registration (Entra ID App
Manifest, or `az ad app update --id <appId> --set api.requestedAccessTokenVersion=2`)
**before** attempting to set the Application ID URI. `deploy.ps1`'s `ADAppUpdate` function
now does this automatically, in its own call, ahead of `--identifier-uris`.

## 5. Tenant governance policies forcing network lockdown (environment-specific)

**This is the most important issue to be aware of, and it is explicitly *not* something this
repository's Bicep/ARM templates can fully solve on their own**, because it depends on
policies defined at the **management group** level of the specific tenant/subscription you
deploy into — not on anything in this repository.

### Symptom

After a successful ARM/Bicep deployment, the Web App fails to start with **HTTP 500.30**, and
the Kudu log stream shows:

```
Azure.RequestFailedException: 403 Forbidden AuthorizationFailure
```
on a `TableClient.CreateIfNotExists` call (or similar), even though:
* The Storage Table Data Contributor / equivalent RBAC role **is** correctly assigned to the
  Web App's managed identity.
* `allowSharedKeyAccess: false` and managed identity auth are correctly configured.

This 403 is misleading — it looks like an RBAC/permissions problem, but the request is
actually being **blocked at the network layer before RBAC is even evaluated**.

### Root cause

Some tenants have an **Azure Policy assigned at the management group level** (in this
project's tenant, an assignment named `MCAPSGovDeployPolicies`, with policies like
`StorageAccount_PublicNetwork_Modify` and `KeyVault_PublicNetwork_Modify`) that has a
**"modify" effect**: it silently forces `publicNetworkAccess` to `Disabled` on **every**
storage account and Key Vault created in the tenant, **regardless of what the Bicep/ARM
template explicitly requests**. You will not see any deployment error — the resource
provisions successfully, with the wrong network setting quietly applied afterwards by the
policy engine.

Affected resources in this solution:
* The **storage account** (blocks the Web App and Functions from creating/reading tables).
* The **Key Vault** (blocks `@Microsoft.KeyVault(SecretUri=...)` app setting references from
  resolving — shows as "Key Vault reference was not able to be resolved because site was
  denied access to Key Vault reference's vault" in the Web App/Function App's "Environment
  variables" blade).

### How to diagnose it yourself

1. `az storage account show --name <name> --query publicNetworkAccess` (or the equivalent
   Key Vault command) — if it reports `Disabled` even though the template requests
   `Enabled`, this policy is active in your tenant.
2. `az policy state list --resource <resourceId>` — look for a policy named
   `*_PublicNetwork_Modify` reporting `Compliant` (compliant here means "the modify effect
   has already forced the setting", not "everything is fine").

### Fix (must be done per-environment, cannot be baked into the shared template)

Create a **policy exemption** scoped to the specific resource, under the **Waiver** category,
referencing the policy assignment that is forcing the setting:

```powershell
az policy exemption create `
  --name "cc-storage-public-network-exemption" `
  --scope <storageAccountResourceId> `
  --policy-assignment <policyAssignmentId-from-az-policy-state-list> `
  --exemption-category Waiver `
  --display-name "Company Communicator - temporary public network access"

az storage account update --name <name> --resource-group <rg> --public-network-access Enabled
```

Repeat the same two steps for the Key Vault, with its own resource ID.

> This exemption is scoped to your subscription/tenant's management group policy assignment
> and must be recreated for **every new resource group** you deploy this solution into within
> a governed tenant — it is not part of, and cannot be made part of, this repository's
> templates, since the templates have no way to know in advance whether a given tenant has
> this kind of policy, nor permission to manage policy exemptions at the management group
> level during an ordinary resource-group-scoped deployment.

As of this migration, `main.bicep` and `azuredeploy.json` **do** explicitly declare
`publicNetworkAccess: 'Enabled'` and `networkAcls.defaultAction: 'Allow'` on the storage
account, so that in tenants **without** this kind of governance policy, the deployment works
correctly out of the box with no manual steps. In a governed tenant like the one used for
this migration, the policy exemption above is still required on top.

## 6. Key Vault secret version pinning breaks after manually regenerating a secret

`main.bicep`/`azuredeploy.json` write Key Vault references using
**`secretUriWithVersion`** (e.g.
`@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/<name>/<version-guid>)`),
which pins the app setting to the exact secret version that existed **at deployment time**.

If you later regenerate an app registration's client secret manually from the Azure portal
(for example, because a secret was exposed and needs rotating) **and** update the Key Vault
secret with the new value as a new version, the Web App / Function App setting still points
at the **old, now-invalid** version GUID. Symptom in the application logs:

```
AADSTS7000215: Invalid client secret provided. Ensure the secret being sent in the request is
the client secret value, not the client secret ID, for a secret added to app '<appId>'.
```

This will specifically break any Microsoft Graph on-behalf-of call that needs this
credential (in this solution, the `/api/groupdata/*` endpoints protected by
`MSGraphGroupDataPolicy`), returning an unhelpful generic HTTP 500 to the client.

### Fix

1. Add the new secret value as a **new version** of the existing Key Vault secret (do not
   delete the old version immediately, in case of rollback).
2. Update the app setting's `SecretUri` to **drop the trailing version GUID**, e.g.:
   ```
   @Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/<name>)
   ```
   A version-less reference always resolves to the latest **enabled** version automatically,
   so this only needs to be done once — any future secret rotation then "just works" without
   touching app settings again.
3. Restart the Web App / Function App that references it.

This affected **both** the Web App (`AzureAd:ClientSecret` / `GraphAppPassword`) and the
`*-prep-function` (`GraphAppPassword`) in this solution — the `*-function` (send) and
`*-data-function` do not use the Graph app credential and were unaffected.

> If you lack write access to the Key Vault to add a new secret version, check whether your
> account has an RBAC role assignment on the vault at all (`Key Vault Secrets Officer` or
> higher) — Key Vaults using RBAC authorization (as this one does) do not grant portal access
> to secrets just because you are a subscription Owner/Contributor; you need an explicit role
> assignment scoped to the vault.

## 7. `deploy.ps1` modernization

The PowerShell E2E deployment script (`Deployment/deploy.ps1`) was updated to reflect the
fixes above and to stop depending on the retired **AzureAD PowerShell module**:

* All Azure AD application creation/update logic now uses pure `az ad app` CLI calls plus
  `az rest` Microsoft Graph `PATCH` calls (for operations `az ad app update` cannot express
  directly, such as creating the `access_as_user` delegated scope and pre-authorizing the
  Teams desktop/web clients) instead of `Get-AzureADApplication` /
  `Set-AzureADMSApplication`.
* The User, Author, and Graph app registrations are now explicitly created with
  `--sign-in-audience AzureADMyOrg` (single-tenant), matching the `msaAppType: SingleTenant`
  Bot Service resources in the templates.
* `api.requestedAccessTokenVersion=2` is now set before `--identifier-uris`, to avoid the
  "tenant verified domain" error described in section 4.
* ID token issuance (`web.implicitGrantSettings.enableIdTokenIssuance`) is now set
  explicitly instead of relying on an undocumented default, since `signin-simple-end.tsx`
  depends on it to read the `id_token` from the redirect URL fragment.
* Removed a dependency on the external `jq` CLI tool (never installed/checked by the script)
  in favor of native PowerShell `ConvertFrom-Json`/`ConvertTo-Json`.

This script still cannot (and should not try to) detect or remediate the tenant governance
policy issue in section 5 — that remains a manual, per-environment step documented above.

## 8. Kudu deployment failures: dotnet workload check timeout and Always On drift

Two distinct, unrelated issues surfaced the morning after this migration session, both
manifesting as the same Kudu error message: **"Thread was being aborted."** (twice), with the
custom deployment (`deploy.app.cmd`/`deploy.function.cmd`) ending in a generic "Deployment
Failed." If you see this exact message, check both of the following before assuming it is a
new code regression.

### 8.1 `dotnet restore`/`dotnet publish` hanging on the workload-update check

**Symptom:** the deployment log shows the normal `dotnet` first-run banner, then:

```
An issue was encountered verifying workloads. For more information, run "dotnet workload update".
Thread was being aborted.
Thread was being aborted.
```

immediately after — before any real NuGet restore or build output appears.

**Root cause:** `dotnet restore`/`dotnet publish` silently reach out to NuGet to check
whether installed workload manifests are up to date. On Kudu's deployment container this
network call can hang or be slow enough to be killed mid-flight.

**Fix:** set `DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true` (plus `DOTNET_NOLOGO`,
`DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_SKIP_FIRST_TIME_EXPERIENCE` for good measure) in both
`deploy.app.cmd` and `deploy.function.cmd`, before any `dotnet restore`/`dotnet publish` call.
Already applied in this repository.

### 8.2 Long builds (the Web App's CRA/webpack React build especially) get killed mid-build if "Always On" is off

**Symptom:** after fixing 8.1, the deployment log progresses much further (NuGet restore
succeeds, `npm install` succeeds, `react-scripts build` starts) but then goes quiet for many
minutes and is eventually killed with the same `Thread was being aborted.` message, roughly
15–20 minutes into the deployment.

**Root cause:** this is **not** a Kudu command-idle-timeout issue (`SCM_COMMAND_IDLE_TIMEOUT`
does not fix it) — it is IIS recycling the App Service's worker process because **"Always
On" is disabled**, which happens automatically after a period of inactivity on an app that
hasn't received a real HTTP request recently. A long-running Kudu deployment on an
Always-On-disabled app can get its underlying process recycled mid-build.

`main.bicep`/`azuredeploy.json` already set `alwaysOn: !isSharedPlan` correctly (`true` for
every App Service Plan tier except `Free`/`Shared`) — **this was not a template bug**. The
actual cause in this environment was **configuration drift**: the live App Service Plan had
been changed to the `Basic (B1)` SKU (likely manually, from the portal, to reduce cost during
testing) without going back through a template redeployment, and at some point `alwaysOn` had
been left/set to `false` directly on the Web App and all 3 Function Apps, independently of
what the template specifies.

**Fix:** re-enable Always On directly on all 4 apps:

```powershell
az webapp config set --name <app-name> --resource-group <rg> --always-on true
```

**Takeaway:** whenever live App Service settings (SKU, Always On, etc.) are changed manually
outside of a template redeployment — including just to save cost during testing — re-check
that dependent settings like `alwaysOn` stay consistent with what the app actually needs.
A `Basic` or higher SKU supports Always On and should have it enabled for apps that run
non-trivial Kudu deployments (like this one's React build step), regardless of how the SKU
was provisioned.
