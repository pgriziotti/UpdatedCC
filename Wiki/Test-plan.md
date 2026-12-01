# Company Communicator — Test Plan (.NET 8 / Modern Azure migration)

This test plan validates that the migrated solution (.NET 8, Azure Front Door Standard,
isolated-worker Functions, Azure.Data.Tables, Graph SDK v5, Bot Builder 4.22.9, TeamsJS v2)
is fully functional end-to-end, across both a brand-new deployment and the currently running
environment.

Companion reading: `Wiki/Dotnet8-azure-modernization-guide.md` (what changed and why) and
`Wiki/Deployment-guide.md` / `Wiki/Deployment-guide-powershell.md` (step-by-step deployment
instructions this plan assumes you have available).

Legend: **[E2E-NEW]** = only applicable when testing a fresh deployment from scratch.
**[LIVE]** = applicable to the already-running environment (or any existing deployment).
No tag = applicable to both.

---

## Phase 0 — Fresh deployment from scratch **[E2E-NEW]**

Goal: prove the Bicep/ARM templates and `deploy.ps1` can stand up a fully working instance in
a brand-new resource group, with no manual fix-ups required beyond the documented,
environment-specific governance-policy exemptions (see migration guide §5).

### 0.1 Prerequisites
- [ ] Choose a **new** resource group name / base resource name not previously used in this
      tenant (avoids the `RoleAssignmentUpdateNotPermitted` issue in Troubleshooting.md #2).
- [ ] Confirm `az`, PowerShell 7+, and the `Az` + `WriteAscii` PowerShell modules are
      available (or let `deploy.ps1` install them on first run).
- [ ] Have ready: subscription ID, subscription tenant ID, target tenant ID (if different),
      your own Azure AD object ID, a semicolon-delimited list of author UPNs, company
      name/website/privacy/terms URLs.
- [ ] Decide in advance: will this tenant have the same governance policies encountered in
      this migration (a management-group-level policy assignment forcing
      `publicNetworkAccess: Disabled` on storage/Key Vault, and `disableLocalAuth: true` on
      Service Bus)? If testing against a
      **different**, less-restricted tenant, items in section 0.4 may be unnecessary — note
      which governance behavior was actually observed.

### 0.2 Run `deploy.ps1` end-to-end **[E2E-NEW]**
- [ ] Fill in `Deployment/parameters.json` with real values (never commit this file with
      real secrets/IDs).
- [ ] Run `Deployment/deploy.ps1` from an elevated PowerShell session.
- [ ] Verify it creates/updates 3 Azure AD app registrations (User, Author, Graph/API) —
      confirm each is **single-tenant** (`AzureADMyOrg` sign-in audience), not multi-tenant.
- [ ] Verify the ARM/Bicep deployment (`azuredeploy.json` via `az deployment group create`)
      completes without manual intervention, and that `deploy.ps1` successfully reads
      `keyVaultName` and `appDomain` from the deployment output.
- [ ] Verify `ADAppUpdate` completes all of: required Graph API permission assignment, admin
      consent, `requestedAccessTokenVersion=2`, Application ID URI (`api://<appDomain>`),
      redirect URI (`/signin-simple-end`), ID token issuance enabled, optional claims, the
      `access_as_user` scope, and pre-authorization of the standard Teams desktop/web client
      IDs — all without any `jq`/AzureAD-module errors.
– [ ] Verify the script generates both `CC-authors.zip` and `CC-users.zip` manifest packages
      at the end, and opens the `Manifest` folder.

### 0.3 Validate the raw infrastructure **[E2E-NEW]**
- [ ] Web App, 3 Function Apps, Storage Account (StorageV2), Service Bus namespace (Basic),
      Key Vault (RBAC-enabled), App Service Plan, Bot Service (×2: user + author,
      `msaAppType: SingleTenant`), Front Door Standard profile/endpoint/origin/route — all
      provisioned.
- [ ] Confirm `allowSharedKeyAccess: false` on the storage account and that the Web App /
      Functions authenticate via managed identity (not an account key) for Blob/Table access.
- [ ] Confirm the storage account role assignments exist for all 4 apps
      (`Storage Table Data Contributor`, `Storage Blob Data Contributor`, `Storage Queue Data
      Contributor` as applicable — see `main.bicep` role assignment resources).
- [ ] Confirm the Service Bus namespace role assignments (`Azure Service Bus Data Owner`)
      exist for all 4 apps, and that app settings use
      `ServiceBusConnection__fullyQualifiedNamespace` (identity-based), **not** a
      `ServiceBusConnection` SAS connection string.
- [ ] Confirm Key Vault secrets exist for User/Author/Graph app passwords, Service Bus
      connection (legacy, may be unused now), and App Insights key, each referenced from app
      settings via a **versionless** `@Microsoft.KeyVault(SecretUri=...)` reference (no
      trailing version GUID) if the template has been updated per §6 of the migration guide,
      or a versioned reference if not yet updated (note which).

### 0.4 Tenant governance policy check **[E2E-NEW]**
Run these checks regardless of whether you expect governance policies to be present — a
silent policy lockdown is the single most time-consuming failure mode encountered in this
migration, and it produces misleading RBAC/auth-looking errors rather than obvious ones.

- [ ] `az storage account show --name <name> --query publicNetworkAccess` → expect `Enabled`.
      If `Disabled`, see migration guide §5 for the policy exemption fix.
- [ ] `az keyvault show --name <name> --query properties.publicNetworkAccess` → expect
      `Enabled`. If `Disabled`, same fix, scoped to the Key Vault.
- [ ] `az servicebus namespace show --name <name> --query disableLocalAuth` → expect
      irrelevant if using identity-based connections (§0.3), but if the template still uses
      SAS connection strings, expect `false`; if `true`, that confirms the environment has
      this governance policy and the identity-based connection fix (migration guide, "Use
      identity-based Service Bus connections" fix) is required.
- [ ] If any of the above is locked down unexpectedly, run
      `az policy state list --resource <resourceId>` and look for a `*_Modify` policy
      reporting `Compliant` under a management-group-level assignment — confirms the root
      cause before you spend time on RBAC/network troubleshooting instead.

### 0.5 Web App cold start **[E2E-NEW]**
- [ ] Browse to `https://<appDomain>` directly (outside Teams) — expect a blank/white page
      with a clean browser console (no errors) once JS loads; this is expected since the
      Teams SDK `app.initialize()` never resolves outside a Teams host.
- [ ] Check Kudu log stream / downloaded logs for a clean startup (no `500.30`, no
      `Azure.RequestFailedException: 403 Forbidden`, no `AADSTS7000215`, no `LocalAuthDisabled`).
- [ ] Confirm all 8 expected tables exist in the storage account (`az storage table list
      --account-name <name> --auth-mode login`): `AppConfig`, `SentNotificationData`,
      `UserData`, `TeamData`, `GroupAssociationData`, `ExportData`, `ChannelData`,
      `NotificationData` (plus the 3 Durable Task Hub tables created by the Prep Function).

### 0.6 Package and install the Teams apps **[E2E-NEW]**
- [ ] Open the generated `CC-authors.zip`/`CC-users.zip` (or `manifest_users.compiled.json` /
      `manifest_authors.compiled.json` if hand-compiled) — confirm manifest schema is
      `1.25`+ (or whatever version is current at test time) and includes
      `supportsChannelFeatures: "tier1"` at the manifest **root**, not inside
      `configurableTabs`, and that `packageName` is **absent** (deprecated since v1.17+).
- [ ] Install the Authors app directly into a test team (Team → Manage team → Apps → Upload
      a custom app) — confirm no schema validation errors.
- [ ] Install the Users app the same way, or via Teams Admin Center → Manage apps if testing
      that path — if Teams Admin Center gives an unhelpful generic "We can't upload the app"
      error, retry via direct team upload as a diagnostic step (see migration guide §3).

---

## Phase 1 — Core Teams app load & navigation (applies to any deployment)

- [ ] **[Teams web + Teams desktop]** Open the "Company Communicator" tab inside a team
      where the Authors app is installed — confirm it loads the Sent/Draft/Scheduled message
      list view (`TabContainer`/`Messages`/`DraftMessages`/`ScheduledMessages`) without an
      infinite spinner, on **both** clients.
- [ ] Confirm the tab visually matches the active Teams theme (light / dark / high contrast)
      — check background, text contrast, and control styling consistently across the whole
      tab, not just isolated controls.
- [ ] Click **New message** — confirm the dialog opens and loads the compose form (not stuck
      on loading) on both Teams web and Teams desktop.
- [ ] Click **Manage Groups** — confirm the dialog opens, loads content, and the **page
      background correctly matches the active theme** (regression check for the
      hardcoded-white-background bug fixed in this migration).
- [ ] Open DevTools (Teams web: F12) while performing the above — confirm no
      `net::ERR_NAME_NOT_RESOLVED`, no uncaught `TypeError`, no failed `/api/*` calls with
      status 500/401/403 appear in Network/Console during normal navigation.

---

## Phase 2 — Message composition (Authors)

### 2.1 Core fields
- [ ] Enter a Title, Summary, and Author name — confirm the adaptive card preview updates
      live.
- [ ] Set an image via **file upload** — confirm it resizes/compresses (expect roughly
      400×100 or similar per `setDefaultCard`/`handleImageSelection` logic) and displays in
      the live preview.
- [ ] Set an image via **URL** instead — confirm the preview updates and the file-upload
      field is mutually exclusive or correctly overridden.
- [ ] Trigger the "image too large" validation by uploading/pasting an oversized image —
      confirm a clear error message, not a silent failure or crash.
- [ ] Add 1, then up to the maximum number of action buttons — confirm the UI prevents
      adding more than the supported maximum, and each button requires both a title and a
      valid HTTPS URL.
- [ ] Toggle the **Important/priority** flag (if present in your build) — confirm it's
      reflected in the preview/outgoing payload.
- [ ] If `ImageUploadBlobStorage` is **enabled** (`AppSettingsController`/`BotOptions`):
      upload an image via file picker and confirm it is stored in Azure Blob Storage (not
      inlined as base64) and that the generated URL is a time-limited SAS URL (confirm it
      stops working after the configured expiry, or at least that an expiry is present).
  - [ ] If `ImageUploadBlobStorage` is **disabled** (default): confirm the image is instead
        embedded as a base64 data URI directly in the adaptive card payload, and that the
        existing "image too large" validation (above) is the only size guard in this mode.

### 2.2 Audience targeting — test each option independently
- [ ] **Send to the general channel of specific teams**: select one, then multiple teams;
      confirm the selected list respects `MaxNumberOfTeams` and shows a clear error if
      exceeded.
- [ ] **Send in chat to members of the following teams**: select a team roster; confirm
      member resolution works (this exercises `SyncTeamMembersActivity`/`SyncTeamsActivity`).
- [ ] **Send in chat to everyone**: confirm the warning/note text is shown, and (in a test
      tenant only, with a small user base) confirm it actually reaches the whole tenant user
      list via the `SyncAllUsersActivity` recipient path.
- [ ] **Send in chat to members of the following M365 groups, Distribution groups or
      Security groups**:
  - [ ] Search with 1–2 characters — confirm the UI enforces the 3-character minimum (or
        shows the correct "type more" message) rather than erroring.
  - [ ] Search with 3+ characters matching a real M365 group, a distribution list, and a
        security group — confirm each type is found and selectable (regression test for the
        OData filter syntax bug fixed in this migration — the `c+eq+'Unified'` → `c eq
        'Unified'` fix). Prior to the fix, this exact action produced a React error boundary
        ("Ooops! An unexpected error seems to have occurred") and a server-side HTTP 500.
  - [ ] Select a group whose membership has hidden-membership visibility — confirm it is
        excluded or handled per `IsHiddenMembership()` logic, not silently included.
- [ ] **Send in chat to a list of users provided in a valid CSV file**: upload a correctly
      formatted CSV of UPNs — confirm parsing succeeds and invalid/non-existent UPNs are
      ignored rather than blocking the whole send (per documented behavior).
- [ ] If `TargetingEnabled` is configured: log in as a non-master-admin author and confirm
      only the Groups-targeting option is available (or whatever restricted subset the
      config implies); log in as a `MasterAdminUpns` user and confirm all targeting options
      are available.

### 2.3 Scheduling and draft lifecycle
- [ ] Enable **Scheduled Send**, pick a date/time less than 30 minutes in the future —
      confirm the "must be at least 30 minutes in the future" validation blocks the save.
- [ ] Pick a valid future date/time — confirm **Schedule** succeeds and the message appears
      under "Scheduled messages".
- [ ] **Save as draft** without scheduling — confirm it appears under "Draft messages".
- [ ] Re-open a saved draft — confirm every field (title, image, summary, author, buttons,
      selected audience, schedule state) is restored correctly.
- [ ] Duplicate a draft (if supported via the overflow menu) — confirm a new, independent
      draft is created.
- [ ] Delete a draft and a scheduled message — confirm each disappears from its respective
      list and (for scheduled) does not get sent later.
- [ ] From a scheduled message, use **Send now** (bypass schedule) if available — confirm it
      transitions immediately to the send pipeline.

---

## Phase 3 — Send confirmation & delivery pipeline (end-to-end)

This is the most important functional path, and the one that surfaced the two backend bugs
fixed during this migration session (`ArgumentNullException: Value cannot be null (Parameter
'logger')` in `PrepareToSendFunction`/`ExportFunction`, and the Service Bus SAS-auth failure).

- [ ] Click through to the **Send confirmation** review step — confirm it summarizes the
      selected audience and message content accurately before the final send action.
- [ ] Submit the send. In the Sent messages list, confirm the row initially shows
      **"Queued..."**, then transitions away from Queued within a reasonable time (not stuck
      indefinitely — this was the exact symptom of both backend bugs fixed in this session).
- [ ] While the send is in progress, inspect Application Insights (`union traces, exceptions
      | where cloud_RoleName has "prep" or cloud_RoleName has "send"`) for any
      `ArgumentNullException`, `UnauthorizedAccessException`
      (`LocalAuthDisabled`/`invalid_client`), or unhandled exceptions. None should appear
      post-fix.
- [ ] Confirm the message is actually delivered to recipients for each targeting mode tested
      in Phase 2.2 (at least one real recipient per mode, in a safe test tenant/team).
- [ ] Verify recipients who did not already have the User app installed receive it
      automatically, if `ProactivelyInstallUserApp` is enabled.
- [ ] Open the Sent message's **status details** (View status): confirm succeeded / failed /
      throttled counts are populated and consistent with the actual test audience size.
- [ ] Trigger **Export** on a sent message — confirm the "export queued" chat notification
      arrives, and the resulting file download link / OneDrive upload consent flow completes,
      and the exported data matches the real per-recipient delivery status.
- [ ] If supported, **cancel an in-progress or scheduled send** — confirm it stops further
      delivery and the status reflects "canceled"/similar.

---

## Phase 4 — Recipient (User app) experience

- [ ] Confirm a test recipient who receives a broadcast sees a correctly rendered adaptive
      card (title, image, summary, author, buttons) in their personal chat with the bot.
- [ ] Click an action button in the received card — confirm it opens the configured URL.
- [ ] If read-tracking is enabled (`DisableReadTracking: false`), confirm the message's
      status view later reflects that this recipient's message was read/acknowledged.
- [ ] Confirm the User app tab (if it exposes one) loads correctly and respects theme, same
      as Phase 1 checks for the Authors app.

---

## Phase 5 — Authorization & access control

- [ ] As a UPN **not** present in `AuthorizedCreatorUpns` (and with
      `DisableCreatorUpnCheck: false`), confirm the Authors experience is blocked/forbidden
      appropriately.
- [ ] As an authorized UPN, confirm full access to compose/send.
- [ ] Re-verify the Graph-backed endpoints (`/api/groupdata/*`) succeed for an authorized
      user — this exercises the On-Behalf-Of flow and the Graph app client secret fixed in
      this session (regression test for the `AADSTS7000215: Invalid client secret provided`
      failure mode, and the Key Vault version-pinning root cause behind it).
- [ ] If you manually rotate the Graph app's client secret during this test cycle,
      specifically re-verify: add a new Key Vault secret version, confirm the app setting
      uses the versionless `SecretUri` form (no trailing GUID) so it resolves automatically,
      and restart the Web App + Prep Function — then re-run the groups search test (2.2) and
      confirm no `invalid_client` errors reappear.

---

## Phase 6 — Localization

- [ ] Switch the Teams client display language to at least one non-default supported locale
      (per `SupportedCultures`, e.g. `fr-FR` or `de-DE`).
- [ ] Reload the Authors tab and the New message dialog — confirm UI strings are translated,
      not falling back to raw localization keys or English in a non-English session.
- [ ] Confirm date/time pickers for scheduling behave correctly under a non-US locale.

### 6.1 Italian (`it-IT`) — added this migration cycle, needs a first real QA pass
- [ ] Switch Teams display language to Italian and reload the Authors tab (or append
      `?locale=it-IT` directly if testing outside Teams) — confirm every string in the tab
      list, New message dialog, Send confirmation, Status view, and Manage Groups dialog is
      translated (no raw `i18next` keys, no English fallback) against
      `locales/it-IT/translation.json` (136/136 keys present, parity-checked against
      `en-US`).
- [ ] **String-length / layout regression pass (Italian translations run longer than
      English for several UI-visible strings)** — specifically re-check these elements
      visually, since Fluent UI buttons/tabs auto-size but a narrow Teams task-module dialog
      has limited horizontal room:
  - [ ] The 3 tab titles together ("Bozze messaggi" / "Messaggi pianificati" / "Messaggi
        inviati") — confirm none wraps or gets clipped when all three sit side-by-side in
        the tab bar, especially at a narrower Teams window width.
  - [ ] The wizard footer buttons **Indietro**/**Avanti** (Back/Next, +100%/+50% chars vs
        English) in the New message dialog — confirm the button row doesn't wrap awkwardly.
  - [ ] **Visualizza stato** (View status, +45%) and **Nuovo messaggio** (New message, +36%)
        — confirm no truncation in the messages list action area.
  - [ ] The **(+) Add button** tooltip ("Aggiungi", +167% vs "Add") is NOT a layout risk —
        it's an icon-only circular button (`title` attribute = tooltip text only, no visible
        button label), skip visual concern here, just confirm the tooltip text itself reads
        correctly on hover.
- [ ] `appsettings.json`'s `i18n.SupportedCultures` was updated to `en-US,it-IT` for this
      cycle — confirm no other previously-working locale regressed (the other 11 real locale
      folders predate this change and were already working via the client-side
      `?locale=` query param independent of this server-side setting; this list was already
      out of sync with the full `/locales` folder before this change — not a new issue, but
      worth a quick smoke check on one other locale, e.g. `fr-FR`, to confirm the shared
      i18n pipeline wasn't broken by this edit).

---

## Phase 7 — Non-functional / regression checks specific to this migration

- [ ] **Browser compatibility**: repeat Phase 1–3 critical paths on both Teams web (Edge/
      Chrome) and Teams desktop client — the TeamsJS v1→v2 migration was specifically needed
      because modern browsers' third-party-cookie blocking broke the old SDK's silent SSO in
      Teams web; confirm there is no regression there and that desktop client behavior
      matches.
- [ ] **CI/CD build**: confirm `Build and Test` GitHub Actions workflow is green on `main`
      after any further change, including the `npm install` step (watch for dependency-drift
      issues — pinned `@microsoft/teams-js@2.19.0`, `office-ui-fabric-react@6.188.1`, and the
      `@uifabric/utilities` override — see migration guide "Dependency drift" section) and
      the "Publish web app" `npm run build` step (webpack 4 / CRA 4 compatibility).
- [ ] **Kudu deploy**: after a push to `main`, manually trigger a Kudu sync (per this
      environment's process) on the Web App and all 3 Function Apps; confirm each restarts
      cleanly with no `deploy.app.cmd`/`deploy.function.cmd` errors (OpenSSL/webpack legacy
      provider flags, `dotnet publish` steps).
- [ ] **Secret rotation resilience**: confirm that regenerating any of the 3 app registration
      secrets, followed by adding a new Key Vault secret **version** (not touching the app
      setting, which should already be versionless per the fix in this migration), requires
      only an app/function restart — no app setting edits — to pick up the new secret.
- [ ] **Telemetry / Application Insights** (see `Wiki/Telemetry.md`): after exercising Phases
      1–4, open the App Insights resource linked to the Web App and confirm `requests`,
      `dependencies`, and bot activity events are populated; run `exceptions | where
      cloud_RoleName has "companycommunicator"` and confirm it is empty (or only contains
      already-understood, non-blocking entries) after a clean test pass — a non-empty,
      unexplained result here is a signal to re-check Phase 3's targeted query before
      declaring the pass successful.
- [ ] **Known limitations are not bugs** (see `Wiki/Known-limitations.md`) — do not file these
      as regressions if observed: (1) the Authors/compose tab is not supported on Teams
      mobile — expected, desktop-only by design; (2) the adaptive card does not support
      right-to-left layout even though the rest of the UI is localized — expected.

---

## Appendix: Quick reference — known root causes fixed in this migration cycle

Useful when a test fails and you need to recognize a previously-fixed bug class quickly
rather than re-diagnosing from scratch (full detail in
`Wiki/Dotnet8-azure-modernization-guide.md`):

| Symptom | Root cause | Fix location |
|---|---|---|
| Teams tab/dialog stuck on infinite loading spinner (Teams web especially) | TeamsJS v1 silent SSO broken by third-party cookie blocking | TeamsJS v2 migration, all ClientApp components |
| "New message" infinite spinner specifically, others fine | Leftover hardcoded `azurewebsites.net` hostname override in `newMessage.tsx` | `newMessage.tsx` base URL fix |
| React error boundary / HTTP 500 when searching M365/DL/security groups | OData filter used literal `+` instead of spaces | `GroupsService.cs` `SearchM365GroupsAsync` |
| `ArgumentNullException: Value cannot be null (Parameter 'logger')` crashing Prep Function / Export | Untyped `ILogger` not resolved for Durable Functions "client" functions in isolated worker | `PrepareToSendFunction.cs`, `ExportFunction.cs` → `ILogger<T>` |
| Message stuck on "Queued..." forever | Either of the two issues above, or Service Bus SAS auth disabled by tenant policy | Identity-based `ServiceBusConnection__fullyQualifiedNamespace` |
| `AADSTS7000215: Invalid client secret provided` on Graph calls | Key Vault secret reference pinned to a stale version GUID after manual secret rotation | Versionless `SecretUri` app setting |
| `403 Forbidden AuthorizationFailure` on storage table creation at Web App startup (HTTP 500.30) | Tenant governance policy force-disabling `publicNetworkAccess` on storage account | Policy exemption + explicit `publicNetworkAccess: Enabled` in template |
| Key Vault reference shows "AccessToKeyVaultDenied" in Environment variables blade | Same governance policy, applied to Key Vault instead of storage | Policy exemption + explicit `publicNetworkAccess: Enabled` on Key Vault |
| Teams manifest upload fails: "has not been defined and the schema does not allow additional properties" (packageName) | `packageName` deprecated since manifest schema v1.17 | Removed from manifest |
| Teams manifest upload fails: "supportsChannelFeatures=tier1" validation error | Property must be manifest-root string on schema v1.25+, not inside `configurableTabs` as an array | Manifest root-level fix |
| "identifierUris must contain a tenant verified domain" when exposing an API | Front Door hostname is not a tenant-verified custom domain | `requestedAccessTokenVersion=2` set before `--identifier-uris` |
| "We can't upload the app" generic error in Teams Admin Center | Unclear — workaround is uploading directly into a team instead | N/A (environment/TAC-specific) |
| `npm install`/`npm run build` CI failures unrelated to your own change | Dependency drift — no committed `package-lock.json` | Pin exact versions / `overrides` in `package.json` |
