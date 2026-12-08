<#
.SYNOPSIS
    Removes stale (orphaned) RBAC role assignments on the Storage account and Key Vault
    left over from a previous Company Communicator installation whose Web App/Function
    Apps have since been deleted and recreated — a common blocker when following the
    "Manual in-place migration to 6.0" procedure.

.DESCRIPTION
    A subset of role assignments in azuredeploy.json are named with a deterministic
    guid(resourceId(...)) expression rather than a free parameter (unlike the 11
    "...RoleNameGuid" parameters you fill in on the deployment form). Because that name
    only depends on the *resource name* (e.g. the Storage account and the Web App's own
    resourceId), redeploying into a resource group where the Storage account survived
    but the Web App/Function Apps were deleted and recreated produces a *new* managed
    identity (new principalId) with the *same* deterministic role assignment name as
    before. Azure rejects updating an existing role assignment's principalId under the
    same name with "RoleAssignmentUpdateNotPermitted", which the ARM deployment then
    reports as a failed resource.

    This script finds role assignments on the given scope whose principalId no longer
    resolves to any object in Azure AD (i.e. the old identity was deleted along with its
    Web App/Function App) and removes them, freeing up the deterministic names for the
    redeploy to recreate cleanly. It does NOT touch role assignments whose principal
    still exists (e.g. your own user account, or an app that wasn't deleted).

.PARAMETER Scope
    The full ARM resource ID to check for stale role assignments — typically your
    Storage account and/or Key Vault resource ID. Run this once per resource.

.PARAMETER WhatIf
    If set, only lists the stale role assignments that would be deleted, without
    deleting them.

.EXAMPLE
    .\Remove-StaleRoleAssignments.ps1 -Scope "/subscriptions/<sub>/resourceGroups/rg-ccreloaded1/providers/Microsoft.Storage/storageAccounts/<storageAccountName>"

.EXAMPLE
    .\Remove-StaleRoleAssignments.ps1 -Scope "/subscriptions/<sub>/resourceGroups/rg-ccreloaded1/providers/Microsoft.KeyVault/vaults/<keyVaultName>" -WhatIf
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Scope,

    [switch]$WhatIf
)

$ErrorActionPreference = "Stop"

Write-Host "Scope: $Scope"
Write-Host "Listing role assignments on this scope..."

$assignments = az role assignment list --scope $Scope | ConvertFrom-Json

if (-not $assignments -or $assignments.Count -eq 0) {
    Write-Host "No role assignments found at this scope."
    return
}

Write-Host "Found $($assignments.Count) role assignment(s). Checking each principal..."
Write-Host ""

$staleCount = 0

foreach ($a in $assignments) {
    $principalId = $a.principalId
    $roleName = $a.roleDefinitionName
    $assignmentId = $a.id

    # Try to resolve the principal — works for users, groups, service principals (incl. managed identities)
    $resolved = az ad sp show --id $principalId 2>$null
    if (-not $resolved) {
        $resolved = az ad user show --id $principalId 2>$null
    }
    if (-not $resolved) {
        $resolved = az ad group show --id $principalId 2>$null
    }

    if ($resolved) {
        Write-Host "  OK      principalId=$principalId role='$roleName' — principal exists, leaving untouched."
    }
    else {
        $staleCount++
        Write-Host "  STALE   principalId=$principalId role='$roleName' — principal no longer exists (orphaned, likely from a deleted Web App/Function App)." -ForegroundColor Yellow

        if ($WhatIf) {
            Write-Host "          [WhatIf] Would delete: $assignmentId"
        }
        else {
            az role assignment delete --ids $assignmentId
            Write-Host "          Deleted: $assignmentId" -ForegroundColor Green
        }
    }
}

Write-Host ""
if ($staleCount -eq 0) {
    Write-Host "No stale role assignments found — nothing to clean up." -ForegroundColor Green
}
elseif ($WhatIf) {
    Write-Host "$staleCount stale role assignment(s) would be deleted. Re-run without -WhatIf to actually delete them." -ForegroundColor Yellow
}
else {
    Write-Host "$staleCount stale role assignment(s) deleted. You can now re-run (or re-submit) the ARM deployment." -ForegroundColor Green
}
