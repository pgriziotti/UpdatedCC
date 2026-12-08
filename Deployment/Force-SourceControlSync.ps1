<#
.SYNOPSIS
    Fixes the common "Kudu 503 transient failure" on first ARM deploy of Company Communicator:
    forces the Git source-control sync (sourcecontrols/web) on the Web App and all three
    Function Apps, which the ARM template's own deployment occasionally fails to complete.

.DESCRIPTION
    Company Communicator's azuredeploy.json wires each of the 4 compute resources
    (Web App + prep/send/data Function Apps) to a GitHub repo via a nested
    'sourcecontrols/web' resource. On first deploy, Azure's Kudu backend sometimes
    returns a transient HTTP 503 while syncing one or more of these — the ARM
    deployment itself still reports success, but the affected app(s) end up with
    no code deployed (e.g. zero Functions registered). Re-running the same
    'deployment source config' call with --manual-integration resolves it without
    needing to redeploy the whole template.

    This script is idempotent — safe to re-run against apps that already deployed
    successfully (it just re-syncs them).

.PARAMETER ResourceGroupName
    The resource group containing the Company Communicator installation.

.PARAMETER BaseResourceName
    The 'baseResourceName' value used for this installation (e.g. "ccreloaded1").
    Used to derive the Web App and Function App names:
      - Web App:        <BaseResourceName>
      - Prep Function:  <BaseResourceName>-prep-function
      - Send Function:  <BaseResourceName>-function
      - Data Function:  <BaseResourceName>-data-function

.PARAMETER RepoUrl
    The GitHub repository URL to sync from. Defaults to this fork's main repo.

.PARAMETER Branch
    The branch to sync. Defaults to "main".

.EXAMPLE
    .\Force-SourceControlSync.ps1 -ResourceGroupName rg-ccreloaded1 -BaseResourceName ccreloaded1

.EXAMPLE
    .\Force-SourceControlSync.ps1 -ResourceGroupName rg-ccreloaded1 -BaseResourceName ccreloaded1 -RepoUrl "https://github.com/yourfork/company-communicator-reloaded.git" -Branch main
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ResourceGroupName,

    [Parameter(Mandatory = $true)]
    [string]$BaseResourceName,

    [string]$RepoUrl = "https://github.com/pgriziotti/company-communicator-reloaded.git",

    [string]$Branch = "main"
)

$ErrorActionPreference = "Stop"

$targets = @(
    @{ Name = $BaseResourceName;                        Kind = "webapp" },
    @{ Name = "$BaseResourceName-prep-function";        Kind = "functionapp" },
    @{ Name = "$BaseResourceName-function";             Kind = "functionapp" },
    @{ Name = "$BaseResourceName-data-function";        Kind = "functionapp" }
)

Write-Host "Resource group : $ResourceGroupName"
Write-Host "Repo URL       : $RepoUrl"
Write-Host "Branch         : $Branch"
Write-Host ""

foreach ($t in $targets) {
    $name = $t.Name
    $kind = $t.Kind

    Write-Host "=== $name ($kind) ===" -ForegroundColor Cyan

    # Confirm the app exists before touching it
    $exists = az resource show -g $ResourceGroupName -n $name --resource-type "Microsoft.Web/sites" --query "name" -o tsv 2>$null
    if (-not $exists) {
        Write-Warning "  Skipped: '$name' not found in resource group '$ResourceGroupName'."
        continue
    }

    try {
        az $kind deployment source config `
            --name $name `
            --resource-group $ResourceGroupName `
            --repo-url $RepoUrl `
            --branch $Branch `
            --manual-integration `
            --output none

        Write-Host "  Source control sync triggered successfully." -ForegroundColor Green
    }
    catch {
        Write-Warning "  Failed to trigger sync for '$name': $_"
    }
}

Write-Host ""
Write-Host "Done. The Web App build (npm install + react-scripts build) can take up to ~65 minutes on first sync — this call returns once the sync is accepted, not once the build finishes." -ForegroundColor Yellow
Write-Host "Check progress with: az webapp log deployment list -g $ResourceGroupName -n $BaseResourceName -o table"
