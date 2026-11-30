# Company Communicator - Bicep infrastructure (Fase 1 della migrazione)

Questo template sostituisce `Deployment/azuredeploy.json` (ARM/JSON) con un equivalente
**Bicep**, aggiornato per rimuovere le dipendenze da componenti Azure deprecati o in via di
dismissione. L'hosting resta su **Windows** (App Service Plan e Function Apps), come da
decisione del team.

## Cosa è cambiato rispetto al template legacy

| Area | Prima | Dopo | Perché |
|---|---|---|---|
| Storage Account | `kind: "Storage"` (classic) | `kind: "StorageV2"` | Lo storage account "classic" è legacy: niente nuove funzionalità, prestazioni/SLA inferiori. |
| Key Vault | Access Policies | **Azure RBAC** (`enableRbacAuthorization: true`) + role assignment `Key Vault Secrets User` per ciascuna app/function | Modello raccomandato da Microsoft; le access policies sono il modello legacy. |
| Azure Front Door | `Microsoft.Network/frontDoors` (classic, SKU implicita) | `Microsoft.Cdn/profiles` SKU `Standard_AzureFrontDoor` (afdEndpoint/originGroup/origin/route) | **Il Front Door classico è in dismissione** e non è più raccomandato per nuovi deployment. |
| Runtime Web/Function App | `netFrameworkVersion: v6.0` | `netFrameworkVersion: v8.0` | .NET 6 è a fine supporto; allineato all'upgrade codice (Fase 2). |
| Node (build client React) | `WEBSITE_NODE_DEFAULT_VERSION: 16.13.0` | `~20` | Node 16 è EOL. |
| apiVersion delle risorse | Perlopiù 2015-2017 | Versioni GA correnti (2022-2024) | Le vecchie apiVersion sono deprecate/in sola lettura dai nuovi tool. |
| Bug nel JSON originale | Virgola mancante tra `REACT_APP_HEADERIMAGE` e `ImageUploadBlobStorage` (righe 667-668 di `azuredeploy.json`) | Risolto | Il file JSON originale non è valido così com'è. |
| Bot Service creation | Nessun `msaAppType` (default legacy "Multitenant") | `msaAppType: SingleTenant` + `msaAppTenantId` | Scoperto durante il primo test di deploy: **"Multitenant bot creation is deprecated"** (InvalidBotCreationData). Richiede che le app registration User bot / Author bot siano impostate su "single tenant" (AzureADMyOrg) invece di multitenant. |
| Storage auth per le Function App | `AzureWebJobsStorage`/`AzureWebJobsDashboard` con connection string basata su account key | `AzureWebJobsStorage__accountName` (identity-based) + ruoli RBAC Blob/Queue/Table Data Contributor | Scoperto durante il deploy: il tenant applica una policy che disabilita l'autenticazione via chiave sullo storage account ("Key based authentication is not permitted on this storage account"). Il modello identity-based è comunque la pratica raccomandata da Microsoft. |

## Nota importante: `StorageAccountConnectionString` è vuoto di proposito

Il codice applicativo attuale (`CompanyCommunicator.Common`) usa ancora l'SDK legacy
`Microsoft.Azure.Cosmos.Table`, che **non supporta l'autenticazione tramite managed identity** -
solo account key o SAS. Con lo storage account configurato `allowSharedKeyAccess: false` (sia
per policy del tenant sia per scelta deliberata di sicurezza), questo SDK **non potrà funzionare**
finché non verrà sostituito con `Azure.Data.Tables` (già pianificato nel todo
`code-table-sdk-upgrade` della Fase 2). Fino ad allora l'appsetting `StorageAccountConnectionString`
resta vuoto in tutte e 4 le app: l'infrastruttura si distribuisce correttamente, ma il codice
attuale (se distribuito) non riuscirà a leggere/scrivere le tabelle di storage.

## Nota importante su Azure Front Door Standard

A differenza del Front Door classico (hostname deterministico `<nome>.azurefd.net`), **Front
Door Standard/Premium genera un hostname con suffisso casuale** (es.
`<nome>-xxxxxxxx.z01.azurefd.net`), noto solo a endpoint creato. Il template lo risolve con
l'operatore di dereferenziazione sicura di Bicep (`.?`) in modo che la Web App riceva
automaticamente il dominio corretto in CORS e `AzureAd:ApplicationIdURI` nello stesso
deployment. In alternativa, per ambienti di produzione, valutare l'opzione
`customDomainOption = 'Custom domain name (recommended)'` con un dominio personalizzato e
certificato gestito.

## Cosa NON è stato ancora cambiato (volutamente)

`FUNCTIONS_WORKER_RUNTIME` resta `dotnet` (modello in-process) nelle 3 Function App: va
aggiornato a `dotnet-isolated` **in sincrono con la migrazione del codice** (Fase 2 del piano),
non prima, altrimenti le function attuali (ancora in-process) smetterebbero di funzionare.

## Come validare/distribuire

Questo ambiente di sviluppo non ha Azure CLI/Bicep CLI installati: il file non è stato
compilato automaticamente. Prima di distribuirlo in qualsiasi ambiente:

```powershell
az bicep build --file main.bicep
az deployment group validate -g <resource-group> --template-file main.bicep --parameters main.parameters.json
az deployment group what-if   -g <resource-group> --template-file main.bicep --parameters main.parameters.json
```

Si raccomanda di distribuire prima su un **resource group "sandbox"** usabile e getta, per
validare l'intera infrastruttura prima di toccare quella reale (vedi todo
`infra-deploy-sandbox`).

## Ambito non coperto in questo passaggio

- `Deployment/GCC/botazuredeploy.json` e `Deployment/GCC/otherresourcesazuredeploy.json`
  (varianti Government Community Cloud) non sono state convertite: stessi princìpi di
  modernizzazione andranno applicati separatamente.
- `Deployment/azuredeploywithcert.json` (variante con certificato) idem.
