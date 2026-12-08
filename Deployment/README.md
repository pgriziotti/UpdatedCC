# Deployment folder — file guide

This folder contains several deployment artifacts. **This version (6.0) requires single-tenant Azure AD app registrations and single-tenant Bot Service resources** — see the [Single-tenant requirement](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Single-tenant-requirement) wiki page for the full explanation, rationale, and impact if you have an older multi-tenant installation. The table below tells you which file is actually current and single-tenant-correct, and which are historical/out-of-scope.

| File | Status | Single-tenant correct? |
|---|---|---|
| `deploy.ps1` + `parameters.json` | **Recommended, actively maintained path.** | ✅ Yes — creates all app registrations as `AzureADMyOrg` (single-tenant) by default. |
| `azuredeploy.json` | Actively maintained, used by `deploy.ps1` (client-secret auth). | ✅ Yes — `msaAppType: SingleTenant` + `msaAppTenantId` set on both Bot Service resources. |
| `azuredeploywithcert.json` | Actively maintained, used by `deploy.ps1` (certificate auth). | ✅ Yes — fixed in 6.0 (previously missing `msaAppType`/`msaAppTenantId` entirely, which would have hit the same `InvalidBotCreationData`/deprecated-multitenant-bot error as the uncertified template did before its own fix). |
| `bicep/main.bicep` (+ `bicep/main.parameters.json`) | Modernized Bicep equivalent of `azuredeploy.json`, not yet wired into `deploy.ps1`. | ✅ Yes — same `msaAppType: SingleTenant` pattern. |
| `azuredeploy.legacy.json` | **Historical reference only** — the pre-modernization template, kept so `bicep/README.md`'s before/after comparison has something to point at. **Not used by any script or CI.** | ❌ No — predates the single-tenant requirement entirely. Do not deploy this file; Azure Bot Service will reject (or silently create a legacy, deprecated) multitenant bot. |
| `GCC/botazuredeploy.json`, `GCC/otherresourcesazuredeploy.json` | **Out of scope for the 6.0 modernization.** Government Community Cloud variant, not touched by `deploy.ps1`, not covered by CI. | ❌ No — same gap as the legacy template. If you need a GCC deployment, treat this as a starting point that needs the same `msaAppType`/`msaAppTenantId` fix applied manually first. |

## tl;dr

* Deploying normally? Use `deploy.ps1` — it already does the right thing.
* Deploying manually via the Azure Portal "Deploy to Azure" button or `az deployment group create`? Use `azuredeploy.json` or `azuredeploywithcert.json` directly — both are single-tenant-correct as of 6.0.
* Never deploy `azuredeploy.legacy.json` or the `GCC/` templates as-is.
