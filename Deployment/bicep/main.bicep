// =============================================================================
// Company Communicator - infrastructure (modernized)
// Replaces Deployment/azuredeploy.json.
//
// Modernization changes vs. the legacy ARM template:
//  - Hosting kept on WINDOWS App Service / Function plans (per decision).
//  - Storage account kind upgraded from legacy "Storage" to "StorageV2".
//  - Key Vault switched from access policies to Azure RBAC
//    (enableRbacAuthorization: true) with explicit role assignments.
//  - All apiVersions bumped to current GA versions.
//  - netFrameworkVersion bumped to v8.0 (paired with the .NET 8 code upgrade).
//  - Classic Azure Front Door (Microsoft.Network/frontDoors) replaced with
//    Azure Front Door Standard (Microsoft.Cdn/profiles) - classic Front Door
//    is retiring and no longer recommended for new deployments.
//  - WEBSITE_NODE_DEFAULT_VERSION bumped from the EOL Node 16 to Node 20 LTS,
//    used only by Kudu/build tooling for the React client app.
//  - Fixed a JSON syntax bug present in the legacy template (missing comma
//    between REACT_APP_HEADERIMAGE and ImageUploadBlobStorage app settings).
//  - Bot Service creation switched to msaAppType: SingleTenant (classic
//    "Multitenant" bot creation is deprecated/rejected by Azure Bot Service).
//  - Storage account: allowSharedKeyAccess disabled (tenant policy baseline);
//    the 3 Function Apps authenticate to storage via managed identity
//    (AzureWebJobsStorage__accountName) instead of an account-key connection
//    string, with Blob/Queue/Table Data Contributor role assignments added.
//  - FUNCTIONS_WORKER_RUNTIME switched to "dotnet-isolated" for all 3 Function
//    Apps now that their code has been migrated off the in-process model
//    (Phase 2 complete - see Source/CompanyCommunicator.*.Func Program.cs).
// =============================================================================

targetScope = 'resourceGroup'

@minLength(1)
@description('The base name to use for the resources that will be provisioned.')
param baseResourceName string

@minLength(36)
@maxLength(36)
@description('The client ID of the user bot Azure AD app.')
param userClientId string

@secure()
@minLength(1)
@description('The client secret of the user bot Azure AD app.')
param userClientSecret string

@minLength(36)
@maxLength(36)
@description('The client ID of the author bot Azure AD app.')
param authorClientId string

@secure()
@minLength(1)
@description('The client secret of the author bot Azure AD app.')
param authorClientSecret string

@minLength(36)
@maxLength(36)
@description('The client ID of the Microsoft Graph Azure AD app.')
param graphAppId string

@secure()
@minLength(1)
@description('The client secret of the Microsoft Graph Azure AD app.')
param graphAppSecret string

@minLength(1)
@description('Semicolon-delimited list of the user principal names (UPNs) allowed to send messages.')
param senderUPNList string

@description('If proactive app installation should be enabled.')
param proactivelyInstallUserApp bool = true

@minLength(1)
@description('User app external ID.')
param userAppExternalId string = '148a66bb-e83d-425a-927d-09f4299a9274'

@allowed([
  'ar-SA'
  'de-DE'
  'en-US'
  'es-ES'
  'fr-FR'
  'he-IL'
  'ja-JP'
  'ko-KR'
  'pt-BR'
  'ru-RU'
  'zh-CN'
  'zh-TW'
])
@description('Default culture.')
param defaultCulture string = 'en-US'

@minLength(1)
@description('Comma-delimited list of the supported cultures.')
param supportedCultures string = 'ar-SA,de-DE,en-US,es-ES,fr-FR,he-IL,ja-JP,ko-KR,pt-BR,ru-RU,zh-CN,zh-TW'

@description('If false, hides and blocks the "Send to the General channel of specific teams" audience option.')
param enableSendToTeams bool = true

@description('If false, hides and blocks the "Send in chat to members of the following teams" audience option.')
param enableSendToRosters bool = true

@description('If false, hides and blocks the "Send in chat to everyone" audience option.')
param enableSendToAllUsers bool = true

@description('If false, hides and blocks the "Send in chat to members of M365/Distribution/Security groups" audience option.')
param enableSendToGroups bool = true

@description('If false, hides and blocks the "Send in chat to a CSV list of users" audience option.')
param enableSendToCsv bool = true

@description('If false, hides and blocks the "Export detailed results" feature.')
param enableExportReport bool = true

@allowed([
  'Custom domain name (recommended)'
  'Azure Front Door'
])
@description('How the app will be hosted on a domain that is not *.azurewebsites.net. Azure Front Door (Standard) is an easy option that the template can set up automatically, but it comes with ongoing monthly costs.')
param customDomainOption string = 'Azure Front Door'

@minLength(1)
@description('The app (and bot) display name.')
param appDisplayName string = 'Company Communicator'

@minLength(1)
@description('The app (and bot) description.')
param appDescription string = 'Broadcast messages to multiple teams and people in one go'

@minLength(1)
@description('The link to the icon for the app. It must resolve to a PNG file.')
param appIconUrl string = 'https://raw.githubusercontent.com/pgriziotti/company-communicator-reloaded/main/Manifest/color.png'

@minLength(1)
@description('The header banner text.')
param headerText string = 'Company Communicator'

@minLength(1)
@description('The link to the logo for the app. It must resolve to a PNG file.')
param headerLogoUrl string = 'https://raw.githubusercontent.com/pgriziotti/company-communicator-reloaded/main/Source/CompanyCommunicator/ClientApp/src/assets/Images/mslogo.png'

@minLength(1)
@maxLength(36)
@description('The ID of the tenant to which the app will be deployed.')
param tenantId string = subscription().tenantId

@allowed([
  'Basic'
  'Standard'
  'Premium'
])
@description('The pricing tier for the hosting plan.')
param hostingPlanSku string = 'Standard'

@allowed([
  '1'
  '2'
  '3'
])
@description('The size of the hosting plan (small, medium, or large).')
param hostingPlanSize string = '2'

@description('Location for all resources.')
param location string = resourceGroup().location

@description('The URL to the GitHub repository to deploy.')
param gitRepoUrl string = 'https://github.com/pgriziotti/company-communicator-reloaded.git'

@description('The branch of the GitHub repository to deploy.')
param gitBranch string = 'main'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param serviceBusWebAppRoleNameGuid string = '958380b3-630d-4823-b933-f59d92cdcada'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param serviceBusPrepFuncRoleNameGuid string = 'ce6ca916-08e9-4639-bfbe-9d098baf42ca'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param serviceBusSendFuncRoleNameGuid string = '960365a2-c7bf-4ff3-8887-efa86fe4a163'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param serviceBusDataFuncRoleNameGuid string = 'd42703bc-421d-4d98-bc4d-cd2bb16e5b0a'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param storageAccountWebAppRoleNameGuid string = 'edd0cc48-2cf7-490e-99e8-131311e42030'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param storageAccountPrepFuncRoleNameGuid string = '9332a9e9-93f4-48d9-8121-d279f30a732e'

@minLength(1)
@description('A GUID used to identify the role assignment. Default value.')
param storageAccountDataFuncRoleNameGuid string = '5b67af51-4a98-47e1-9d22-745069f51a13'

@minLength(1)
@description('A GUID used to identify the Key Vault Secrets User role assignment for the web app. Default value.')
param keyVaultWebAppRoleNameGuid string = '3b4f6a2b-3b7b-4e36-9c6b-6b7e2f6f5a11'

@minLength(1)
@description('A GUID used to identify the Key Vault Secrets User role assignment for the prep function. Default value.')
param keyVaultPrepFuncRoleNameGuid string = '7a7d9f0e-6c3a-4a2a-8b3b-2e6a9c4d7b22'

@minLength(1)
@description('A GUID used to identify the Key Vault Secrets User role assignment for the send function. Default value.')
param keyVaultSendFuncRoleNameGuid string = '1c2e8b4d-9a5f-4d6e-9b1a-5f3c7e8d2a33'

@minLength(1)
@description('A GUID used to identify the Key Vault Secrets User role assignment for the data function. Default value.')
param keyVaultDataFuncRoleNameGuid string = '9e5a3c1f-2d8b-4f7a-b6c4-8a1d5e9f3b44'

@description('Enable Azure Blob Storage image upload.')
param imageUploadBlobStorage bool = false

@description('Azure Blob SAS Token duration, in hours.')
param imageUploadBlobStorageSasDurationHours int = 1

@description('Enables targeting mode.')
param targetingEnabled bool = false

@minLength(1)
@description('Semicolon-delimited list of the master admins (UPNs) allowed to setup and configure targeting mode.')
param masterAdminUpns string

// -----------------------------------------------------------------------
// Variables
// -----------------------------------------------------------------------

var botName = baseResourceName
var authorBotName = '${baseResourceName}-author'
var botAppName = baseResourceName
var botAppDomain = '${botAppName}.azurewebsites.net'
var botAppUrl = 'https://${botAppDomain}'
var hostingPlanName = baseResourceName
var storageAccountName = uniqueString(resourceGroup().id, baseResourceName)
var appInsightsName = baseResourceName
var prepFunctionAppName = '${baseResourceName}-prep-function'
var sendFunctionAppName = '${baseResourceName}-function'
var dataFunctionAppName = '${baseResourceName}-data-function'
var serviceBusNamespaceName = baseResourceName
var serviceBusSendQueueName = 'company-communicator-send'
var serviceBusDataQueueName = 'company-communicator-data'
var serviceBusPrepareToSendQueueName = 'company-communicator-prep'
var serviceBusExportQueueName = 'company-communicator-export'
var defaultSASKeyName = 'RootManageSharedAccessKey'

var sharedSkus = [
  'Free'
  'Shared'
]
var isSharedPlan = contains(sharedSkus, hostingPlanSku)
var skuFamily = (hostingPlanSku == 'Shared') ? 'D' : take(hostingPlanSku, 1)
var useFrontDoor = (customDomainOption == 'Azure Front Door')
var frontDoorProfileName = baseResourceName
var frontDoorEndpointName = toLower(baseResourceName)
// IMPORTANT: unlike the classic Front Door resource (where the frontend hostname was
// deterministic - "<name>.azurefd.net"), Front Door Standard/Premium endpoints always get
// an auto-generated random suffix (e.g. "<name>-<hash>.z01.azurefd.net") that is only known
// once the afdEndpoint resource has actually been created. We read it back with the safe
// dereference operator (.?) so this template still compiles/deploys when useFrontDoor=false,
// in which case frontDoorDomain resolves to an empty string.
var frontDoorDomain = frontDoorEndpoint.?properties.hostName ?? ''

var i18nDefaultCulture = defaultCulture
var i18nSupportedCultures = supportedCultures

// Built-in role definition IDs
var azureServiceBusDataOwnerRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '090c5cfd-751d-490a-894a-3ce6f1109419')
var storageBlobDataContributorRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'ba92f5b4-2d11-453d-a403-e96b0029c9fe')
var storageQueueDataContributorRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '974c5e8b-45b9-4653-ba55-5f855dd0fb88')
var storageTableDataContributorRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3')
var keyVaultSecretsUserRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')

var keyVaultName = '${botAppName}vault'
var keyVaultUrl = 'https://${keyVaultName}.vault.azure.net'

var serviceBusSecretName = '${keyVaultName}ServiceBusConnectionString'
var appInsightsSecretName = '${keyVaultName}AppInsightsKey'
var userAppSecretName = '${keyVaultName}UserAppPassword'
var authorAppSecretName = '${keyVaultName}AuthorAppPassword'
var graphAppSecretName = '${keyVaultName}GraphAppPassword'

var netFrameworkVersion = 'v8.0'

// -----------------------------------------------------------------------
// Storage account (upgraded to StorageV2)
// -----------------------------------------------------------------------
resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: storageAccountName
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
    // Many tenants now enforce an Azure Policy that disables storage account key-based
    // authentication by default. Embrace that instead of fighting it: every consumer of this
    // storage account (the 3 Function Apps) authenticates via managed identity / Azure RBAC.
    allowSharedKeyAccess: false
    // Explicitly request public network access so the Web App and Functions (which reach
    // the storage account over the public endpoint using managed identity, not a private
    // endpoint/VNet) can create tables and read/write data. Some tenants have a governance
    // policy (e.g. a management-group-level "modify" policy) that forces this to Disabled
    // regardless of what the template requests - if so, a policy exemption scoped to this
    // storage account is required on top of this template (see the deployment wiki).
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      defaultAction: 'Allow'
    }
  }
}

// -----------------------------------------------------------------------
// Service Bus namespace + queues
// -----------------------------------------------------------------------
resource serviceBusNamespace 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' = {
  name: serviceBusNamespaceName
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
}

resource serviceBusSendQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: serviceBusSendQueueName
  properties: {
    lockDuration: 'PT5M'
    maxSizeInMegabytes: 1024
    requiresDuplicateDetection: false
    requiresSession: false
    defaultMessageTimeToLive: 'P14D'
    deadLetteringOnMessageExpiration: false
    enableBatchedOperations: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    maxDeliveryCount: 10
    status: 'Active'
    enablePartitioning: false
    enableExpress: false
  }
}

resource serviceBusDataQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: serviceBusDataQueueName
  properties: {
    lockDuration: 'PT5M'
    maxSizeInMegabytes: 1024
    requiresDuplicateDetection: false
    requiresSession: false
    defaultMessageTimeToLive: 'P14D'
    deadLetteringOnMessageExpiration: false
    enableBatchedOperations: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    maxDeliveryCount: 10
    status: 'Active'
    enablePartitioning: false
    enableExpress: false
  }
}

resource serviceBusPrepareToSendQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: serviceBusPrepareToSendQueueName
  properties: {
    lockDuration: 'PT5M'
    maxSizeInMegabytes: 1024
    requiresDuplicateDetection: false
    requiresSession: false
    defaultMessageTimeToLive: 'P14D'
    deadLetteringOnMessageExpiration: false
    enableBatchedOperations: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    maxDeliveryCount: 10
    status: 'Active'
    enablePartitioning: false
    enableExpress: false
  }
}

resource serviceBusExportQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBusNamespace
  name: serviceBusExportQueueName
  properties: {
    lockDuration: 'PT5M'
    maxSizeInMegabytes: 1024
    requiresDuplicateDetection: false
    requiresSession: false
    defaultMessageTimeToLive: 'P14D'
    deadLetteringOnMessageExpiration: false
    enableBatchedOperations: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    maxDeliveryCount: 10
    status: 'Active'
    enablePartitioning: false
    enableExpress: false
  }
}

// -----------------------------------------------------------------------
// App Service plan (Windows) shared by the web app and the 3 function apps
// -----------------------------------------------------------------------
resource hostingPlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: hostingPlanName
  location: location
  properties: {
    numberOfWorkers: 1
  }
  sku: {
    name: isSharedPlan ? '${skuFamily}1' : '${skuFamily}${hostingPlanSize}'
    tier: hostingPlanSku
    size: '${skuFamily}${hostingPlanSize}'
    family: skuFamily
    capacity: 0
  }
}

// -----------------------------------------------------------------------
// Application Insights
// -----------------------------------------------------------------------
resource appInsights 'Microsoft.Insights/components@2020-02-02-preview' = {
  name: appInsightsName
  location: location
  kind: 'web'
  tags: {
    'hidden-link:${resourceGroup().id}/providers/Microsoft.Web/sites/${botAppName}': 'Resource'
  }
  properties: {
    Application_Type: 'web'
    Request_Source: 'rest'
  }
}

// -----------------------------------------------------------------------
// Bot Services (author + user) - MsTeamsChannel
// -----------------------------------------------------------------------
resource authorBot 'Microsoft.BotService/botServices@2022-09-15' = {
  name: authorBotName
  location: 'global'
  sku: {
    name: 'F0'
  }
  kind: 'azurebot'
  properties: {
    displayName: '${appDisplayName}-author'
    description: appDescription
    iconUrl: appIconUrl
    msaAppId: authorClientId
    // Multitenant bot creation is deprecated by Azure Bot Service; the backing Azure AD app
    // registration must be single-tenant (AzureADMyOrg) and match msaAppTenantId below.
    msaAppType: 'SingleTenant'
    msaAppTenantId: tenantId
    endpoint: '${botAppUrl}/api/messages/author'
    developerAppInsightKey: appInsights.properties.InstrumentationKey
  }
}

resource authorBotTeamsChannel 'Microsoft.BotService/botServices/channels@2022-09-15' = {
  parent: authorBot
  name: 'MsTeamsChannel'
  location: 'global'
  sku: {
    name: 'F0'
  }
  properties: {
    channelName: 'MsTeamsChannel'
    location: 'global'
    properties: {
      isEnabled: true
    }
  }
}

resource userBot 'Microsoft.BotService/botServices@2022-09-15' = {
  name: botName
  location: 'global'
  sku: {
    name: 'F0'
  }
  kind: 'azurebot'
  properties: {
    displayName: appDisplayName
    description: appDescription
    iconUrl: appIconUrl
    msaAppId: userClientId
    // Multitenant bot creation is deprecated by Azure Bot Service; the backing Azure AD app
    // registration must be single-tenant (AzureADMyOrg) and match msaAppTenantId below.
    msaAppType: 'SingleTenant'
    msaAppTenantId: tenantId
    endpoint: '${botAppUrl}/api/messages/user'
    developerAppInsightKey: appInsights.properties.InstrumentationKey
  }
}

resource userBotTeamsChannel 'Microsoft.BotService/botServices/channels@2022-09-15' = {
  parent: userBot
  name: 'MsTeamsChannel'
  location: 'global'
  sku: {
    name: 'F0'
  }
  properties: {
    channelName: 'MsTeamsChannel'
    location: 'global'
    properties: {
      isEnabled: true
    }
  }
}

// -----------------------------------------------------------------------
// Web app (bot)
// -----------------------------------------------------------------------
resource botApp 'Microsoft.Web/sites@2023-12-01' = {
  name: botAppName
  location: location
  kind: 'app'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: hostingPlan.id
    enabled: true
    reserved: false
    clientAffinityEnabled: true
    clientCertEnabled: false
    hostNamesDisabled: false
    containerSize: 0
    dailyMemoryTimeQuota: 0
    httpsOnly: true
    siteConfig: {
      ftpsState: 'Disabled'
      alwaysOn: !isSharedPlan
      cors: {
        supportCredentials: true
        allowedOrigins: [
          'https://${frontDoorDomain}'
        ]
      }
      metadata: [
        {
          name: 'CURRENT_STACK'
          value: 'dotnet'
        }
      ]
      netFrameworkVersion: netFrameworkVersion
    }
  }
  dependsOn: [
    serviceBusSendQueue
    serviceBusDataQueue
    serviceBusPrepareToSendQueue
    serviceBusExportQueue
  ]
}

resource botAppSettings 'Microsoft.Web/sites/config@2023-12-01' = {
  parent: botApp
  name: 'appsettings'
  properties: {
    PROJECT: 'Source/CompanyCommunicator/Microsoft.Teams.Apps.CompanyCommunicator.csproj'
    SITE_ROLE: 'app'
    'i18n:DefaultCulture': i18nDefaultCulture
    'i18n:SupportedCultures': i18nSupportedCultures
    ProactivelyInstallUserApp: string(proactivelyInstallUserApp)
    UserAppExternalId: userAppExternalId
    TenantId: tenantId
    'AzureAd:TenantId': tenantId
    'AzureAd:ClientId': graphAppId
    'AzureAd:ClientSecret': '@Microsoft.KeyVault(SecretUri=${graphAppSecret_kv.properties.secretUriWithVersion})'
    'AzureAd:ApplicationIdURI': useFrontDoor ? 'api://${frontDoorDomain}' : ''
    UserAppId: userClientId
    UserAppPassword: '@Microsoft.KeyVault(SecretUri=${userAppSecret_kv.properties.secretUriWithVersion})'
    AuthorAppId: authorClientId
    AuthorAppPassword: '@Microsoft.KeyVault(SecretUri=${authorAppSecret_kv.properties.secretUriWithVersion})'
    GraphAppId: graphAppId
    GraphAppPassword: '@Microsoft.KeyVault(SecretUri=${graphAppSecret_kv.properties.secretUriWithVersion})'
    // NOTE: the storage account has shared-key auth disabled (allowSharedKeyAccess: false).
    // The current app code (Microsoft.Azure.Cosmos.Table SDK) cannot authenticate without an
    // account key, so this is left empty until Phase 2 migrates to Azure.Data.Tables, which
    // supports TokenCredential / managed identity (see UseManagedIdentity + StorageAccountName
    // below, already wired for that purpose).
    StorageAccountConnectionString: ''
    // Identity-based Service Bus connection (same reasoning as AzureWebJobsStorage__accountName
    // below): some tenants enforce a policy that disables SAS/local auth on Service Bus
    // namespaces (disableLocalAuth=true), which breaks the classic connection-string-based
    // ServiceBusConnection setting with "LocalAuthDisabled: SAS authentication has been
    // disabled for the namespace". The Service Bus triggers/bindings support identity-based
    // connections via the "<ConnectionName>__fullyQualifiedNamespace" setting, resolved using
    // the app's managed identity (which already holds the "Azure Service Bus Data Owner" role
    // assigned below). This works in both governed and ungoverned tenants.
    ServiceBusConnection__fullyQualifiedNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    ServiceBusNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    StorageAccountName: storageAccountName
    UseManagedIdentity: 'true'
    AllowedTenants: tenantId
    DisableTenantFilter: 'false'
    AuthorizedCreatorUpns: senderUPNList
    UseCertificate: 'false'
    DisableAuthentication: 'false'
    DisableCreatorUpnCheck: 'false'
    WEBSITE_LOAD_CERTIFICATES: '*'
    APPINSIGHTS_INSTRUMENTATIONKEY: '@Microsoft.KeyVault(SecretUri=${appInsightsSecret_kv.properties.secretUriWithVersion})'
    WEBSITE_NODE_DEFAULT_VERSION: '~20'
    'KeyVault:Url': keyVaultUrl
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH: 'false'
    REACT_APP_HEADERTEXT: headerText
    REACT_APP_HEADERIMAGE: headerLogoUrl
    ImageUploadBlobStorage: string(imageUploadBlobStorage)
    ImageUploadBlobStorageSasDurationHours: string(imageUploadBlobStorageSasDurationHours)
    TargetingEnabled: string(targetingEnabled)
    MasterAdminUpns: masterAdminUpns
    EnableSendToTeams: string(enableSendToTeams)
    EnableSendToRosters: string(enableSendToRosters)
    EnableSendToAllUsers: string(enableSendToAllUsers)
    EnableSendToGroups: string(enableSendToGroups)
    EnableSendToCsv: string(enableSendToCsv)
    EnableExportReport: string(enableExportReport)
  }
}

resource botAppSourceControl 'Microsoft.Web/sites/sourcecontrols@2023-12-01' = if (!empty(gitRepoUrl)) {
  parent: botApp
  name: 'web'
  properties: {
    repoUrl: gitRepoUrl
    branch: gitBranch
    isManualIntegration: true
  }
  dependsOn: [
    botAppSettings
  ]
}

// -----------------------------------------------------------------------
// Prep function app
// -----------------------------------------------------------------------
resource prepFunctionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: prepFunctionAppName
  location: location
  kind: 'functionapp'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: hostingPlan.id
    clientAffinityEnabled: false
    httpsOnly: true
    siteConfig: {
      ftpsState: 'Disabled'
      alwaysOn: !isSharedPlan
      netFrameworkVersion: netFrameworkVersion
    }
  }
  dependsOn: [
    serviceBusSendQueue
    serviceBusDataQueue
    serviceBusPrepareToSendQueue
    serviceBusExportQueue
  ]
}

resource prepFunctionAppSettings 'Microsoft.Web/sites/config@2023-12-01' = {
  parent: prepFunctionApp
  name: 'appsettings'
  properties: {
    PROJECT: 'Source\\CompanyCommunicator.Prep.Func\\Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.csproj'
    SITE_ROLE: 'function'
    'i18n:DefaultCulture': i18nDefaultCulture
    'i18n:SupportedCultures': i18nSupportedCultures
    ProactivelyInstallUserApp: string(proactivelyInstallUserApp)
    UserAppExternalId: userAppExternalId
    TenantId: tenantId
    UserAppId: userClientId
    UserAppPassword: '@Microsoft.KeyVault(SecretUri=${userAppSecret_kv.properties.secretUriWithVersion})'
    AuthorAppId: authorClientId
    AuthorAppPassword: '@Microsoft.KeyVault(SecretUri=${authorAppSecret_kv.properties.secretUriWithVersion})'
    GraphAppId: graphAppId
    GraphAppPassword: '@Microsoft.KeyVault(SecretUri=${graphAppSecret_kv.properties.secretUriWithVersion})'
    StorageAccountConnectionString: ''
    ServiceBusConnection__fullyQualifiedNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    ServiceBusNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    StorageAccountName: storageAccountName
    UseManagedIdentity: 'true'
    UseCertificate: 'false'
    WEBSITE_LOAD_CERTIFICATES: '*'
    APPINSIGHTS_INSTRUMENTATIONKEY: '@Microsoft.KeyVault(SecretUri=${appInsightsSecret_kv.properties.secretUriWithVersion})'
    'KeyVault:Url': keyVaultUrl
    // Identity-based Functions storage connection (storage account has allowSharedKeyAccess:
    // false). Requires Storage Blob/Queue/Table Data Contributor role assignments on this
    // Function App's managed identity (see role assignments section below).
    AzureWebJobsStorage__accountName: storageAccountName
    // Flipped to isolated worker (Phase 2 code migration complete).
    FUNCTIONS_EXTENSION_VERSION: '~4'
    FUNCTIONS_WORKER_RUNTIME: 'dotnet-isolated'
    // WEBSITE_CONTENTAZUREFILECONNECTIONSTRING / WEBSITE_CONTENTSHARE deliberately omitted:
    // they are only needed on Consumption/Elastic Premium plans; this Function App runs on a
    // Dedicated (Windows App Service) plan and does not use an Azure Files content share.
    AzureFunctionsJobHost__extensions__durableTask__maxConcurrentOrchestratorFunctions: '3'
    AzureFunctionsJobHost__extensions__durableTask__maxConcurrentActivityFunctions: '10'
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH: 'false'
    WEBSITE_NODE_DEFAULT_VERSION: '~20'
  }
}

resource prepFunctionAppSourceControl 'Microsoft.Web/sites/sourcecontrols@2023-12-01' = if (!empty(gitRepoUrl)) {
  parent: prepFunctionApp
  name: 'web'
  properties: {
    repoUrl: gitRepoUrl
    branch: gitBranch
    isManualIntegration: true
  }
  dependsOn: [
    prepFunctionAppSettings
  ]
}

// -----------------------------------------------------------------------
// Send function app
// -----------------------------------------------------------------------
resource sendFunctionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: sendFunctionAppName
  location: location
  kind: 'functionapp'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: hostingPlan.id
    clientAffinityEnabled: false
    httpsOnly: true
    siteConfig: {
      ftpsState: 'Disabled'
      alwaysOn: !isSharedPlan
      netFrameworkVersion: netFrameworkVersion
    }
  }
  dependsOn: [
    serviceBusSendQueue
    serviceBusDataQueue
    serviceBusPrepareToSendQueue
    serviceBusExportQueue
  ]
}

resource sendFunctionAppSettings 'Microsoft.Web/sites/config@2023-12-01' = {
  parent: sendFunctionApp
  name: 'appsettings'
  properties: {
    PROJECT: 'Source\\CompanyCommunicator.Send.Func\\Microsoft.Teams.Apps.CompanyCommunicator.Send.Func.csproj'
    SITE_ROLE: 'function'
    'i18n:DefaultCulture': i18nDefaultCulture
    'i18n:SupportedCultures': i18nSupportedCultures
    ProactivelyInstallUserApp: string(proactivelyInstallUserApp)
    TenantId: tenantId
    UserAppId: userClientId
    UserAppPassword: '@Microsoft.KeyVault(SecretUri=${userAppSecret_kv.properties.secretUriWithVersion})'
    StorageAccountConnectionString: ''
    ServiceBusConnection__fullyQualifiedNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    ServiceBusNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    StorageAccountName: storageAccountName
    UseManagedIdentity: 'true'
    UseCertificate: 'false'
    MaxNumberOfAttempts: '5'
    WEBSITE_LOAD_CERTIFICATES: '*'
    APPINSIGHTS_INSTRUMENTATIONKEY: '@Microsoft.KeyVault(SecretUri=${appInsightsSecret_kv.properties.secretUriWithVersion})'
    'KeyVault:Url': keyVaultUrl
    AzureWebJobsStorage__accountName: storageAccountName
    // Flipped to isolated worker (Phase 2 code migration complete).
    FUNCTIONS_EXTENSION_VERSION: '~4'
    FUNCTIONS_WORKER_RUNTIME: 'dotnet-isolated'
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH: 'false'
    WEBSITE_NODE_DEFAULT_VERSION: '~20'
  }
}

resource sendFunctionAppSourceControl 'Microsoft.Web/sites/sourcecontrols@2023-12-01' = if (!empty(gitRepoUrl)) {
  parent: sendFunctionApp
  name: 'web'
  properties: {
    repoUrl: gitRepoUrl
    branch: gitBranch
    isManualIntegration: true
  }
  dependsOn: [
    sendFunctionAppSettings
  ]
}

// -----------------------------------------------------------------------
// Data function app
// -----------------------------------------------------------------------
resource dataFunctionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: dataFunctionAppName
  location: location
  kind: 'functionapp'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: hostingPlan.id
    clientAffinityEnabled: false
    httpsOnly: true
    siteConfig: {
      ftpsState: 'Disabled'
      alwaysOn: !isSharedPlan
      netFrameworkVersion: netFrameworkVersion
    }
  }
  dependsOn: [
    serviceBusSendQueue
    serviceBusDataQueue
    serviceBusPrepareToSendQueue
    serviceBusExportQueue
  ]
}

resource dataFunctionAppSettings 'Microsoft.Web/sites/config@2023-12-01' = {
  parent: dataFunctionApp
  name: 'appsettings'
  properties: {
    PROJECT: 'Source\\CompanyCommunicator.Data.Func\\Microsoft.Teams.Apps.CompanyCommunicator.Data.Func.csproj'
    SITE_ROLE: 'function'
    'i18n:DefaultCulture': i18nDefaultCulture
    'i18n:SupportedCultures': i18nSupportedCultures
    ProactivelyInstallUserApp: string(proactivelyInstallUserApp)
    TenantId: tenantId
    UserAppId: userClientId
    UserAppPassword: '@Microsoft.KeyVault(SecretUri=${userAppSecret_kv.properties.secretUriWithVersion})'
    AuthorAppId: authorClientId
    AuthorAppPassword: '@Microsoft.KeyVault(SecretUri=${authorAppSecret_kv.properties.secretUriWithVersion})'
    StorageAccountConnectionString: ''
    ServiceBusConnection__fullyQualifiedNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    ServiceBusNamespace: '${serviceBusNamespaceName}.servicebus.windows.net'
    StorageAccountName: storageAccountName
    UseManagedIdentity: 'true'
    UseCertificate: 'false'
    WEBSITE_LOAD_CERTIFICATES: '*'
    APPINSIGHTS_INSTRUMENTATIONKEY: '@Microsoft.KeyVault(SecretUri=${appInsightsSecret_kv.properties.secretUriWithVersion})'
    'KeyVault:Url': keyVaultUrl
    AzureWebJobsStorage__accountName: storageAccountName
    // Flipped to isolated worker (Phase 2 code migration complete).
    FUNCTIONS_EXTENSION_VERSION: '~4'
    FUNCTIONS_WORKER_RUNTIME: 'dotnet-isolated'
    CleanUpScheduleTriggerTime: '30 23 * * *'
    CleanUpFile: '1'
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH: 'false'
    WEBSITE_NODE_DEFAULT_VERSION: '~20'
  }
}

resource dataFunctionAppSourceControl 'Microsoft.Web/sites/sourcecontrols@2023-12-01' = if (!empty(gitRepoUrl)) {
  parent: dataFunctionApp
  name: 'web'
  properties: {
    repoUrl: gitRepoUrl
    branch: gitBranch
    isManualIntegration: true
  }
  dependsOn: [
    dataFunctionAppSettings
  ]
}

// -----------------------------------------------------------------------
// Key Vault (RBAC authorization model - no access policies)
// -----------------------------------------------------------------------
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  tags: {
    displayName: 'KeyVault'
  }
  properties: {
    tenantId: tenantId
    sku: {
      name: 'standard'
      family: 'A'
    }
    enableSoftDelete: true
    enableRbacAuthorization: true
    enabledForDeployment: false
    enabledForDiskEncryption: false
    enabledForTemplateDeployment: true
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

resource serviceBusSecret_kv 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: serviceBusSecretName
  properties: {
    value: listKeys('${serviceBusNamespace.id}/authorizationRules/${defaultSASKeyName}', '2022-10-01-preview').primaryConnectionString
    attributes: {
      enabled: true
    }
  }
}

resource userAppSecret_kv 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: userAppSecretName
  properties: {
    value: userClientSecret
    attributes: {
      enabled: true
    }
  }
}

resource authorAppSecret_kv 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: authorAppSecretName
  properties: {
    value: authorClientSecret
    attributes: {
      enabled: true
    }
  }
}

resource graphAppSecret_kv 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: graphAppSecretName
  properties: {
    value: graphAppSecret
    attributes: {
      enabled: true
    }
  }
}

resource appInsightsSecret_kv 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: appInsightsSecretName
  properties: {
    value: appInsights.properties.InstrumentationKey
    attributes: {
      enabled: true
    }
  }
}

// -----------------------------------------------------------------------
// Role assignments: Service Bus Data Owner (web app + 3 function apps)
// -----------------------------------------------------------------------
resource serviceBusWebAppRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: serviceBusWebAppRoleNameGuid
  scope: serviceBusNamespace
  properties: {
    roleDefinitionId: azureServiceBusDataOwnerRoleId
    principalId: botApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource serviceBusPrepFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: serviceBusPrepFuncRoleNameGuid
  scope: serviceBusNamespace
  properties: {
    roleDefinitionId: azureServiceBusDataOwnerRoleId
    principalId: prepFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource serviceBusSendFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: serviceBusSendFuncRoleNameGuid
  scope: serviceBusNamespace
  properties: {
    roleDefinitionId: azureServiceBusDataOwnerRoleId
    principalId: sendFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource serviceBusDataFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: serviceBusDataFuncRoleNameGuid
  scope: serviceBusNamespace
  properties: {
    roleDefinitionId: azureServiceBusDataOwnerRoleId
    principalId: dataFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// -----------------------------------------------------------------------
// Role assignments: Storage Blob Data Contributor (web app, prep + data func)
// -----------------------------------------------------------------------
resource storageAccountWebAppRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: storageAccountWebAppRoleNameGuid
  scope: storageAccount
  properties: {
    roleDefinitionId: storageBlobDataContributorRoleId
    principalId: botApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountPrepFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: storageAccountPrepFuncRoleNameGuid
  scope: storageAccount
  properties: {
    roleDefinitionId: storageBlobDataContributorRoleId
    principalId: prepFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountDataFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: storageAccountDataFuncRoleNameGuid
  scope: storageAccount
  properties: {
    roleDefinitionId: storageBlobDataContributorRoleId
    principalId: dataFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// AzureWebJobsStorage__accountName (identity-based Functions storage connection) requires
// Blob + Queue + Table data-plane access for the Functions host's own bookkeeping, on ALL 3
// Function Apps - including Send, which previously had no storage role at all because its
// application code didn't touch blob storage directly.
resource storageAccountSendFuncBlobRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, sendFunctionApp.id, storageBlobDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageBlobDataContributorRoleId
    principalId: sendFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// The web app's repositories (NotificationDataRepository, etc.) now go through
// Azure.Data.Tables (post Cosmos.Table migration), which needs Table data-plane access via
// managed identity - this was missing (the web app only ever had Blob Data Contributor,
// inherited from before that migration, when Table access was via Cosmos.Table + account key
// instead of RBAC). Confirmed via a real deployment failure: TableClient.CreateIfNotExists
// threw a 403 AuthorizationFailure at startup without this role.
resource storageAccountWebAppTableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, botApp.id, storageTableDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageTableDataContributorRoleId
    principalId: botApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountPrepFuncQueueRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, prepFunctionApp.id, storageQueueDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageQueueDataContributorRoleId
    principalId: prepFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountSendFuncQueueRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, sendFunctionApp.id, storageQueueDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageQueueDataContributorRoleId
    principalId: sendFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountDataFuncQueueRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, dataFunctionApp.id, storageQueueDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageQueueDataContributorRoleId
    principalId: dataFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountPrepFuncTableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, prepFunctionApp.id, storageTableDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageTableDataContributorRoleId
    principalId: prepFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountSendFuncTableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, sendFunctionApp.id, storageTableDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageTableDataContributorRoleId
    principalId: sendFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource storageAccountDataFuncTableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, dataFunctionApp.id, storageTableDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: storageTableDataContributorRoleId
    principalId: dataFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// -----------------------------------------------------------------------
// Role assignments: Key Vault Secrets User (RBAC replacement for the legacy
// access policies - required for Web App "@Microsoft.KeyVault(...)" references)
// -----------------------------------------------------------------------
resource keyVaultWebAppRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: keyVaultWebAppRoleNameGuid
  scope: keyVault
  properties: {
    roleDefinitionId: keyVaultSecretsUserRoleId
    principalId: botApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource keyVaultPrepFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: keyVaultPrepFuncRoleNameGuid
  scope: keyVault
  properties: {
    roleDefinitionId: keyVaultSecretsUserRoleId
    principalId: prepFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource keyVaultSendFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: keyVaultSendFuncRoleNameGuid
  scope: keyVault
  properties: {
    roleDefinitionId: keyVaultSecretsUserRoleId
    principalId: sendFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource keyVaultDataFuncRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: keyVaultDataFuncRoleNameGuid
  scope: keyVault
  properties: {
    roleDefinitionId: keyVaultSecretsUserRoleId
    principalId: dataFunctionApp.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// -----------------------------------------------------------------------
// Azure Front Door STANDARD (replaces the classic Microsoft.Network/frontDoors
// resource, which is retiring and no longer recommended for new deployments)
// -----------------------------------------------------------------------
resource frontDoorProfile 'Microsoft.Cdn/profiles@2024-02-01' = if (useFrontDoor) {
  name: frontDoorProfileName
  location: 'global'
  sku: {
    name: 'Standard_AzureFrontDoor'
  }
}

resource frontDoorEndpoint 'Microsoft.Cdn/profiles/afdEndpoints@2024-02-01' = if (useFrontDoor) {
  parent: frontDoorProfile
  name: frontDoorEndpointName
  location: 'global'
  properties: {
    enabledState: 'Enabled'
  }
}

resource frontDoorOriginGroup 'Microsoft.Cdn/profiles/originGroups@2024-02-01' = if (useFrontDoor) {
  parent: frontDoorProfile
  name: 'default-origin-group'
  properties: {
    loadBalancingSettings: {
      sampleSize: 4
      successfulSamplesRequired: 2
      additionalLatencyInMilliseconds: 0
    }
    healthProbeSettings: {
      probePath: '/health'
      probeRequestType: 'GET'
      probeProtocol: 'Https'
      probeIntervalInSeconds: 255
    }
  }
}

resource frontDoorOrigin 'Microsoft.Cdn/profiles/originGroups/origins@2024-02-01' = if (useFrontDoor) {
  parent: frontDoorOriginGroup
  name: 'bot-app-origin'
  properties: {
    hostName: botAppDomain
    httpPort: 80
    httpsPort: 443
    originHostHeader: botAppDomain
    priority: 1
    weight: 50
    enabledState: 'Enabled'
  }
}

resource frontDoorRoute 'Microsoft.Cdn/profiles/afdEndpoints/routes@2024-02-01' = if (useFrontDoor) {
  parent: frontDoorEndpoint
  name: 'default-route'
  properties: {
    originGroup: {
      id: frontDoorOriginGroup.id
    }
    supportedProtocols: [
      'Https'
    ]
    patternsToMatch: [
      '/*'
    ]
    forwardingProtocol: 'HttpsOnly'
    linkToDefaultDomain: 'Enabled'
    httpsRedirect: 'Enabled'
  }
  dependsOn: [
    frontDoorOrigin
  ]
}

// -----------------------------------------------------------------------
// Outputs
// -----------------------------------------------------------------------
output keyVaultName string = keyVaultName
output authorBotId string = authorClientId
output userBotId string = userClientId
output appDomain string = useFrontDoor ? frontDoorDomain : 'Please create a custom domain name for ${botAppDomain} and use that in the manifest'
