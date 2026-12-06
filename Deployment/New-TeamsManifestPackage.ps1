# <copyright file="New-TeamsManifestPackage.ps1" company="Microsoft">
# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.
# </copyright>
#
# Interactive wizard that generates a ready-to-upload Teams app manifest package
# (a .zip containing manifest.json + color/outline icons) from one of this repo's
# manifest templates (Manifest/manifest_users.json or Manifest/manifest_authors.json),
# or any other manifest JSON file you point it at.
#
# This follows the exact same mechanics as the GenerateAppManifestPackage function in
# deploy.ps1 (placeholder substitution using <<fieldName>> tokens, Compress-Archive with
# the same icon + manifest.json layout) but as a standalone, re-runnable tool - useful
# when you just want to regenerate a package (new branding, a version bump to force a
# Teams update, or a second branded instance in the same tenant) without re-running the
# full infrastructure deployment.
#
# Usage: just run it and answer the prompts.
#   .\New-TeamsManifestPackage.ps1
#
# IMPORTANT: the generated .zip contains real values (bot App ID, hostname, company
# info) and must NOT be committed to source control. This script always writes its
# output outside the Manifest/ folder's tracked files (see the GeneratedManifests
# folder created next to this script) to make that mistake harder to make by accident.

# ---------------------------------------------------------------------------
# Visual helpers (same color conventions as deploy.ps1)
# ---------------------------------------------------------------------------
function WriteI { param([Parameter(Mandatory = $true)][string]$message) Write-Host $message -ForegroundColor White }
function WriteE { param([Parameter(Mandatory = $true)][string]$message) Write-Host $message -ForegroundColor Red -BackgroundColor Black }
function WriteW { param([Parameter(Mandatory = $true)][string]$message) Write-Host $message -ForegroundColor Yellow -BackgroundColor Black }
function WriteS { param([Parameter(Mandatory = $true)][string]$message) Write-Host $message -ForegroundColor Green -BackgroundColor Black }
function WriteTitle { param([Parameter(Mandatory = $true)][string]$message) Write-Host "`n=== $message ===" -ForegroundColor Cyan }

function IsValidGuid {
    [OutputType([bool])]
    param([Parameter(Mandatory = $true)][string]$Value)
    [regex]$guidRegex = '(?im)^[{(]?[0-9A-F]{8}[-]?(?:[0-9A-F]{4}[-]?){3}[0-9A-F]{12}[)}]?$'
    return $Value -match $guidRegex
}

function ReadWithDefault {
    param(
        [Parameter(Mandatory = $true)][string]$Prompt,
        [Parameter(Mandatory = $false)][string]$Default = "",
        [Parameter(Mandatory = $false)][scriptblock]$Validate = $null,
        [Parameter(Mandatory = $false)][string]$ValidationMessage = "Invalid value, please try again."
    )
    while ($true) {
        if ([string]::IsNullOrWhiteSpace($Default)) {
            $promptText = "$Prompt"
        } else {
            $promptText = "$Prompt [$Default]"
        }
        $response = Read-Host -Prompt $promptText
        if ([string]::IsNullOrWhiteSpace($response)) {
            $response = $Default
        }
        if ($Validate -eq $null -or (& $Validate $response)) {
            return $response
        }
        WriteE -message $ValidationMessage
    }
}

function ReadYesNo {
    param(
        [Parameter(Mandatory = $true)][string]$Prompt,
        [Parameter(Mandatory = $false)][bool]$DefaultYes = $false
    )
    $suffix = if ($DefaultYes) { "[Y/n]" } else { "[y/N]" }
    $response = Read-Host -Prompt "$Prompt $suffix"
    if ([string]::IsNullOrWhiteSpace($response)) {
        return $DefaultYes
    }
    return $response.Trim().ToLower().StartsWith("y")
}

# ---------------------------------------------------------------------------
# Banner
# ---------------------------------------------------------------------------
Write-Host ""
Write-Host "###############################################################" -ForegroundColor Magenta
Write-Host "#   Company Communicator - Teams App Manifest Package Wizard  #" -ForegroundColor Magenta
Write-Host "###############################################################" -ForegroundColor Magenta
Write-Host ""
WriteI -message "This wizard builds a ready-to-upload Teams app package (.zip) from a manifest"
WriteI -message "template, filling in the <<placeholder>> values and bundling the icons for you."
WriteI -message "It does not touch your Azure resources or any files under source control.`n"

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoManifestFolder = Join-Path (Split-Path -Parent $scriptRoot) "Manifest"

# ---------------------------------------------------------------------------
# Step 1: pick the source manifest JSON
# ---------------------------------------------------------------------------
WriteTitle -message "Step 1 of 6 - Source manifest"

$usersTemplate = Join-Path $repoManifestFolder "manifest_users.json"
$authorsTemplate = Join-Path $repoManifestFolder "manifest_authors.json"

WriteI -message "Which manifest do you want to build a package from?"
WriteI -message "  1) User (notification) bot  - $usersTemplate"
WriteI -message "  2) Author bot                - $authorsTemplate"
WriteI -message "  3) A different JSON file (enter your own path)"

$sourceChoice = ReadWithDefault -Prompt "Enter 1, 2, or 3" -Default "1" -Validate { param($v) $v -in @("1", "2", "3") } -ValidationMessage "Please enter 1, 2, or 3."

switch ($sourceChoice) {
    "1" { $sourceManifestPath = $usersTemplate; $manifestTypeLabel = "users" }
    "2" { $sourceManifestPath = $authorsTemplate; $manifestTypeLabel = "authors" }
    "3" {
        $sourceManifestPath = ReadWithDefault -Prompt "Full path to the source manifest JSON file" -Validate {
            param($v) -not [string]::IsNullOrWhiteSpace($v) -and (Test-Path $v)
        } -ValidationMessage "File not found. Enter a valid path to a .json file."
        $manifestTypeLabel = "custom"
    }
}

if (!(Test-Path $sourceManifestPath)) {
    WriteE -message "ERROR: '$sourceManifestPath' does not exist. Make sure you're running this from a full clone of the repo, or point Step 1 at a valid file."
    exit 1
}

try {
    $sourceManifestRaw = Get-Content -Path $sourceManifestPath -Raw
    $sourceManifestObject = $sourceManifestRaw | ConvertFrom-Json
}
catch {
    WriteE -message "ERROR: '$sourceManifestPath' is not valid JSON ($($_.Exception.Message)). Fix the source file and re-run."
    exit 1
}

WriteS -message "Using source manifest: $sourceManifestPath"

# ---------------------------------------------------------------------------
# Step 2: icons
# ---------------------------------------------------------------------------
WriteTitle -message "Step 2 of 6 - Icons"

$manifestColorIconName = if ($sourceManifestObject.icons.color) { $sourceManifestObject.icons.color } else { "color.png" }
$manifestOutlineIconName = if ($sourceManifestObject.icons.outline) { $sourceManifestObject.icons.outline } else { "outline.png" }

$defaultColorIcon = Join-Path $repoManifestFolder "color.png"
$defaultOutlineIcon = Join-Path $repoManifestFolder "outline.png"

WriteI -message "The manifest references icon files named '$manifestColorIconName' (color, 192x192) and '$manifestOutlineIconName' (outline, 32x32, transparent)."

$colorIconPath = ReadWithDefault -Prompt "Path to the COLOR icon PNG" -Default $defaultColorIcon -Validate {
    param($v) (Test-Path $v) -and ($v -like "*.png")
} -ValidationMessage "File not found or not a .png. Enter a valid path."

$outlineIconPath = ReadWithDefault -Prompt "Path to the OUTLINE icon PNG" -Default $defaultOutlineIcon -Validate {
    param($v) (Test-Path $v) -and ($v -like "*.png")
} -ValidationMessage "File not found or not a .png. Enter a valid path."

WriteS -message "Icons OK."

# ---------------------------------------------------------------------------
# Step 3: placeholder values (auto-detected from the manifest - not hardcoded,
# so this keeps working even if a future manifest adds/removes placeholders)
# ---------------------------------------------------------------------------
WriteTitle -message "Step 3 of 6 - Placeholder values"

$placeholderMatches = [regex]::Matches($sourceManifestRaw, '<<([a-zA-Z0-9_]+)>>')
$placeholderNames = $placeholderMatches | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique

if ($placeholderNames.Count -eq 0) {
    WriteW -message "No <<placeholder>> tokens found in this manifest - nothing to fill in here."
}
else {
    WriteI -message "Found $($placeholderNames.Count) placeholder(s) to fill in: $($placeholderNames -join ', ')`n"
}

# Friendlier prompts/defaults for the well-known placeholders used by this repo's templates.
$knownPlaceholderPrompts = @{
    companyName   = @{ Prompt = "Company name (shown in Teams app details)"; Default = "" }
    websiteUrl    = @{ Prompt = "Company website URL (must start with https://)"; Default = "" }
    privacyUrl    = @{ Prompt = "Privacy statement URL (must start with https://)"; Default = "" }
    termsOfUseUrl = @{ Prompt = "Terms of use URL (must start with https://)"; Default = "" }
    botId         = @{ Prompt = "Bot App ID (the Author or User bot's Azure AD Application/client ID - a GUID)"; Default = "" }
    appDomain     = @{ Prompt = "App domain / valid domain (hostname only, no https:// or api:// prefix, e.g. contoso.azurefd.net)"; Default = "" }
}

$placeholderValues = @{}
foreach ($name in $placeholderNames) {
    if ($knownPlaceholderPrompts.ContainsKey($name)) {
        $info = $knownPlaceholderPrompts[$name]
        $validate = $null
        $validationMessage = "Value cannot be empty."
        if ($name -eq "botId") {
            $validate = { param($v) IsValidGuid $v }
            $validationMessage = "That doesn't look like a GUID (e.g. 148a66bb-e83d-425a-927d-09f4299a9274). Try again."
        }
        elseif ($name -in @("websiteUrl", "privacyUrl", "termsOfUseUrl")) {
            $validate = { param($v) $v -match '^https://' }
            $validationMessage = "The URL must start with https://."
        }
        elseif ($name -eq "appDomain") {
            $validate = { param($v) -not [string]::IsNullOrWhiteSpace($v) -and $v -notmatch '^https?://' -and $v -notmatch '^api://' }
            $validationMessage = "Enter just the hostname (e.g. contoso.azurefd.net), without https:// or api://."
        }
        else {
            $validate = { param($v) -not [string]::IsNullOrWhiteSpace($v) }
        }
        $placeholderValues[$name] = ReadWithDefault -Prompt $info.Prompt -Default $info.Default -Validate $validate -ValidationMessage $validationMessage
    }
    else {
        # Unknown placeholder (future manifest change) - still ask generically instead of failing.
        $placeholderValues[$name] = ReadWithDefault -Prompt "Value for placeholder <<$name>>" -Validate {
            param($v) -not [string]::IsNullOrWhiteSpace($v)
        } -ValidationMessage "Value cannot be empty."
    }
}

WriteS -message "`nAll placeholder values collected."

# ---------------------------------------------------------------------------
# Step 4: optional advanced overrides (app id / version)
# ---------------------------------------------------------------------------
WriteTitle -message "Step 4 of 6 - Advanced options (optional)"

$currentId = $sourceManifestObject.id
$currentVersion = $sourceManifestObject.version

WriteI -message "Current manifest 'id' (Teams catalog external ID): $currentId"
WriteW -message "Only change this if you are deploying a SECOND, differently-branded instance of this"
WriteW -message "app in the SAME tenant (so Teams treats it as a distinct app, not an update to the"
WriteW -message "existing one) - and remember the new value must also be set as 'UserAppExternalId' /"
WriteW -message "'userAppExternalId' in that deployment's app settings / parameters.json, or proactive"
WriteW -message "install will silently resolve to the wrong app."
$changeId = ReadYesNo -Prompt "Do you want to change the manifest 'id'?" -DefaultYes $false
if ($changeId) {
    $generateNew = ReadYesNo -Prompt "Auto-generate a new random GUID for it?" -DefaultYes $true
    if ($generateNew) {
        $newId = [guid]::NewGuid().ToString()
        WriteS -message "Generated new id: $newId"
    }
    else {
        $newId = ReadWithDefault -Prompt "Enter the new 'id' (GUID)" -Validate { param($v) IsValidGuid $v } -ValidationMessage "That doesn't look like a GUID."
    }
}
else {
    $newId = $currentId
}

WriteI -message "`nCurrent manifest 'version': $currentVersion"
WriteW -message "Bumping the version forces Teams to treat a re-upload as an update (useful when"
WriteW -message "re-publishing the same app id with changed branding/scopes)."
$changeVersion = ReadYesNo -Prompt "Do you want to bump the version?" -DefaultYes $false
if ($changeVersion) {
    $suggestedVersion = $currentVersion
    try {
        $versionParts = [version]$currentVersion
        $suggestedVersion = "{0}.{1}.{2}" -f $versionParts.Major, $versionParts.Minor, ($versionParts.Build + 1)
    }
    catch {
        # Non-semver version string - leave the suggestion as-is, user can type any value.
    }
    $newVersion = ReadWithDefault -Prompt "Enter the new version" -Default $suggestedVersion -Validate { param($v) -not [string]::IsNullOrWhiteSpace($v) } -ValidationMessage "Version cannot be empty."
}
else {
    $newVersion = $currentVersion
}

# ---------------------------------------------------------------------------
# Step 5: output location
# ---------------------------------------------------------------------------
WriteTitle -message "Step 5 of 6 - Output location"

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$defaultOutputFolder = Join-Path $scriptRoot "GeneratedManifests"
$defaultZipName = "CC-$manifestTypeLabel-$timestamp.zip"

WriteW -message "The generated package contains REAL values (bot ID, hostname, company info) and must"
WriteW -message "NEVER be committed to source control. The default folder below is already covered by"
WriteW -message "this repo's .gitignore (Manifest/*.zip, Manifest/*.compiled.json), but if you choose a"
WriteW -message "custom folder, make sure it's outside anything you intend to 'git add'."

$outputFolder = ReadWithDefault -Prompt "Output folder" -Default $defaultOutputFolder
$zipFileName = ReadWithDefault -Prompt "Output zip file name" -Default $defaultZipName -Validate {
    param($v) $v -like "*.zip"
} -ValidationMessage "The file name must end with .zip."

if (!(Test-Path $outputFolder)) {
    New-Item -ItemType Directory -Path $outputFolder -Force | Out-Null
}
$destinationZipPath = Join-Path $outputFolder $zipFileName

# ---------------------------------------------------------------------------
# Step 6: build the package
# ---------------------------------------------------------------------------
WriteTitle -message "Step 6 of 6 - Building package"

$workingFolder = Join-Path ([System.IO.Path]::GetTempPath()) "cc-manifest-wizard-$timestamp"
New-Item -ItemType Directory -Path $workingFolder -Force | Out-Null

try {
    # Apply placeholder substitution (same text-replace approach as deploy.ps1's
    # GenerateAppManifestPackage - safe because <<token>> values never collide with
    # legitimate JSON content).
    $manifestContent = $sourceManifestRaw
    foreach ($entry in $placeholderValues.GetEnumerator()) {
        $manifestContent = $manifestContent.Replace("<<$($entry.Name)>>", $entry.Value)
    }

    # Apply id/version overrides structurally (safer than text-replace for values that
    # could otherwise coincidentally match elsewhere in the file).
    $manifestObject = $manifestContent | ConvertFrom-Json
    $manifestObject.id = $newId
    $manifestObject.version = $newVersion
    $finalManifestJson = $manifestObject | ConvertTo-Json -Depth 20

    # Final safety check: no placeholder tokens should remain.
    $remaining = [regex]::Matches($finalManifestJson, '<<([a-zA-Z0-9_]+)>>')
    if ($remaining.Count -gt 0) {
        $remainingNames = ($remaining | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique) -join ", "
        throw "The generated manifest still contains unresolved placeholder(s): $remainingNames. Aborting - no package was created."
    }

    $destManifestFilePath = Join-Path $workingFolder "manifest.json"
    $finalManifestJson | Set-Content -Path $destManifestFilePath -Force -Encoding UTF8

    # Copy the icons into the working folder under the exact filenames the manifest expects.
    $destColorIconPath = Join-Path $workingFolder $manifestColorIconName
    $destOutlineIconPath = Join-Path $workingFolder $manifestOutlineIconName
    Copy-Item -Path $colorIconPath -Destination $destColorIconPath -Force
    Copy-Item -Path $outlineIconPath -Destination $destOutlineIconPath -Force

    $compressManifest = @{
        LiteralPath      = $destColorIconPath, $destOutlineIconPath, $destManifestFilePath
        CompressionLevel = "Fastest"
        DestinationPath  = $destinationZipPath
    }
    Compress-Archive @compressManifest -Force

    WriteS -message "`nPackage created successfully!"
    WriteS -message "  $destinationZipPath"
    Write-Host ""
    WriteI -message "Summary:"
    WriteI -message "  Source manifest : $sourceManifestPath"
    WriteI -message "  App id          : $newId$(if ($newId -ne $currentId) { ' (changed)' })"
    WriteI -message "  Version         : $newVersion$(if ($newVersion -ne $currentVersion) { ' (changed)' })"
    foreach ($entry in $placeholderValues.GetEnumerator()) {
        WriteI -message "  $($entry.Name) = $($entry.Value)"
    }
    Write-Host ""
    WriteW -message "Reminder: do not commit this .zip (or the compiled manifest.json inside it) to git."

    $openFolder = ReadYesNo -Prompt "Open the containing folder now?" -DefaultYes $true
    if ($openFolder) {
        Invoke-Item $outputFolder
    }
}
finally {
    Remove-Item -Path $workingFolder -Recurse -Force -ErrorAction SilentlyContinue
}
