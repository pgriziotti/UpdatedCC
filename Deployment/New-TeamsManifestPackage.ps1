# <copyright file="New-TeamsManifestPackage.ps1" company="Microsoft">
# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.
# </copyright>
#
# Interactive wizard that generates a ready-to-upload Teams app manifest package
# (a .zip containing manifest.json + color/outline icons) from the manifest templates
# in this repo (Manifest/manifest_users.json or Manifest/manifest_authors.json) or any
# other manifest JSON file you point it at.
#
# Source files (manifest + icons) default to being downloaded directly from the
# pgriziotti/company-communicator-reloaded GitHub repository (main branch) - so this script works standalone,
# from any folder, even without a local clone of the repo. A file-picker alternative is
# also offered at every step for working from a local copy instead.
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

$GitHubRawBaseUrl = "https://raw.githubusercontent.com/pgriziotti/company-communicator-reloaded/main"

function Get-OpenFileDialogPath {
    param(
        [Parameter(Mandatory = $true)][string]$Title,
        [Parameter(Mandatory = $false)][string]$Filter = "All files (*.*)|*.*"
    )
    Add-Type -AssemblyName System.Windows.Forms | Out-Null
    $dialog = New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title = $Title
    $dialog.Filter = $Filter
    $dialog.Multiselect = $false
    $result = $dialog.ShowDialog()
    if ($result -eq [System.Windows.Forms.DialogResult]::OK) {
        return $dialog.FileName
    }
    return $null
}

function Get-TemplateFromGitHub {
    param(
        [Parameter(Mandatory = $true)][string]$RelativePath,
        [Parameter(Mandatory = $true)][string]$LocalCacheName
    )
    $url = "$GitHubRawBaseUrl/$RelativePath"
    $destination = Join-Path ([System.IO.Path]::GetTempPath()) "cc-manifest-wizard-cache\$LocalCacheName"
    $destinationDir = Split-Path -Parent $destination
    if (!(Test-Path $destinationDir)) {
        New-Item -ItemType Directory -Path $destinationDir -Force | Out-Null
    }
    WriteI -message "Downloading $url ..."
    Invoke-WebRequest -Uri $url -OutFile $destination -UseBasicParsing
    WriteS -message "Downloaded to $destination"
    return $destination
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

# ---------------------------------------------------------------------------
# Step 1: pick the source manifest JSON
# ---------------------------------------------------------------------------
WriteTitle -message "Step 1 of 7 - Source manifest"

WriteI -message "Which manifest do you want to build a package from?"
WriteI -message "  1) User (notification) bot  - download the current template from GitHub (recommended)"
WriteI -message "  2) Author bot                - download the current template from GitHub (recommended)"
WriteI -message "  3) Browse for a local file... (opens a file picker window)"
WriteI -message "  4) A different path or URL (type it in manually)"

$sourceChoice = ReadWithDefault -Prompt "Enter 1, 2, 3, or 4" -Default "1" -Validate { param($v) $v -in @("1", "2", "3", "4") } -ValidationMessage "Please enter 1, 2, 3, or 4."

switch ($sourceChoice) {
    "1" {
        $sourceManifestPath = Get-TemplateFromGitHub -RelativePath "Manifest/manifest_users.json" -LocalCacheName "manifest_users.json"
        $manifestTypeLabel = "users"
    }
    "2" {
        $sourceManifestPath = Get-TemplateFromGitHub -RelativePath "Manifest/manifest_authors.json" -LocalCacheName "manifest_authors.json"
        $manifestTypeLabel = "authors"
    }
    "3" {
        WriteI -message "Opening the file picker window..."
        $picked = Get-OpenFileDialogPath -Title "Select the source manifest JSON file" -Filter "JSON files (*.json)|*.json|All files (*.*)|*.*"
        if ([string]::IsNullOrWhiteSpace($picked)) {
            WriteE -message "ERROR: No file was selected. Re-run the wizard and either pick a file or choose a different option."
            exit 1
        }
        $sourceManifestPath = $picked
        $manifestTypeLabel = "custom"
    }
    "4" {
        $sourceManifestPath = ReadWithDefault -Prompt "Full path or URL to the source manifest JSON file" -Validate {
            param($v) -not [string]::IsNullOrWhiteSpace($v) -and ($v -match '^https?://' -or (Test-Path $v))
        } -ValidationMessage "File not found. Enter a valid local path, or a http(s):// URL."
        if ($sourceManifestPath -match '^https?://') {
            $downloaded = Join-Path ([System.IO.Path]::GetTempPath()) "cc-manifest-wizard-cache\custom-manifest.json"
            $downloadedDir = Split-Path -Parent $downloaded
            if (!(Test-Path $downloadedDir)) { New-Item -ItemType Directory -Path $downloadedDir -Force | Out-Null }
            WriteI -message "Downloading $sourceManifestPath ..."
            Invoke-WebRequest -Uri $sourceManifestPath -OutFile $downloaded -UseBasicParsing
            $sourceManifestPath = $downloaded
        }
        $manifestTypeLabel = "custom"
    }
}

if (!(Test-Path $sourceManifestPath)) {
    WriteE -message "ERROR: '$sourceManifestPath' does not exist or could not be retrieved."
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
WriteTitle -message "Step 2 of 7 - Icons"

$manifestColorIconName = if ($sourceManifestObject.icons.color) { $sourceManifestObject.icons.color } else { "color.png" }
$manifestOutlineIconName = if ($sourceManifestObject.icons.outline) { $sourceManifestObject.icons.outline } else { "outline.png" }

WriteI -message "The manifest references icon files named '$manifestColorIconName' (color, 192x192) and '$manifestOutlineIconName' (outline, 32x32, transparent)."

function Get-IconPath {
    param(
        [Parameter(Mandatory = $true)][string]$IconLabel,
        [Parameter(Mandatory = $true)][string]$GitHubRelativePath,
        [Parameter(Mandatory = $true)][string]$CacheName
    )
    WriteI -message "`n$IconLabel icon:"
    WriteI -message "  1) Download the current icon from GitHub (recommended)"
    WriteI -message "  2) Browse for a local file... (opens a file picker window)"
    WriteI -message "  3) A different path or URL (type it in manually)"
    $choice = ReadWithDefault -Prompt "Enter 1, 2, or 3" -Default "1" -Validate { param($v) $v -in @("1", "2", "3") } -ValidationMessage "Please enter 1, 2, or 3."
    switch ($choice) {
        "1" { return Get-TemplateFromGitHub -RelativePath $GitHubRelativePath -LocalCacheName $CacheName }
        "2" {
            $picked = Get-OpenFileDialogPath -Title "Select the $IconLabel icon PNG" -Filter "PNG images (*.png)|*.png|All files (*.*)|*.*"
            if ([string]::IsNullOrWhiteSpace($picked)) {
                WriteE -message "ERROR: No file was selected."
                exit 1
            }
            return $picked
        }
        "3" {
            $value = ReadWithDefault -Prompt "Full path or URL to the $IconLabel icon PNG" -Validate {
                param($v) -not [string]::IsNullOrWhiteSpace($v) -and ($v -match '^https?://' -or ((Test-Path $v) -and ($v -like "*.png")))
            } -ValidationMessage "File not found or not a .png. Enter a valid local path, or a http(s):// URL."
            if ($value -match '^https?://') {
                $downloaded = Join-Path ([System.IO.Path]::GetTempPath()) "cc-manifest-wizard-cache\$CacheName"
                $downloadedDir = Split-Path -Parent $downloaded
                if (!(Test-Path $downloadedDir)) { New-Item -ItemType Directory -Path $downloadedDir -Force | Out-Null }
                WriteI -message "Downloading $value ..."
                Invoke-WebRequest -Uri $value -OutFile $downloaded -UseBasicParsing
                return $downloaded
            }
            return $value
        }
    }
}

$colorIconPath = Get-IconPath -IconLabel "COLOR" -GitHubRelativePath "Manifest/color.png" -CacheName "color.png"
$outlineIconPath = Get-IconPath -IconLabel "OUTLINE" -GitHubRelativePath "Manifest/outline.png" -CacheName "outline.png"


WriteS -message "Icons OK."

# ---------------------------------------------------------------------------
# Step 3: placeholder values (auto-detected from the manifest - not hardcoded,
# so this keeps working even if a future manifest adds/removes placeholders)
# ---------------------------------------------------------------------------
WriteTitle -message "Step 3 of 7 - Placeholder values"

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
# Step 4: Teams app name (name.short / name.full) - this is what end users see
# in the Teams app catalog and app bar, so every customer deployment should be
# able to brand it (e.g. "Contoso Communicator"), not just reuse the repo's
# default "Company Communicator" name baked into the template JSON.
# ---------------------------------------------------------------------------
WriteTitle -message "Step 4 of 7 - Teams app name"

$currentNameShort = $sourceManifestObject.name.short
$currentNameFull = if ($sourceManifestObject.name.full) { $sourceManifestObject.name.full } else { $currentNameShort }

WriteI -message "This is the app name end users will see in Teams (app bar, app catalog, etc.)."
WriteI -message "Current short name : $currentNameShort"
WriteI -message "Current full name  : $currentNameFull"
$changeName = ReadYesNo -Prompt "Do you want to customize the app name for this deployment?" -DefaultYes $true

if ($changeName) {
    $newNameShort = ReadWithDefault -Prompt "Short name (shown in the Teams app bar - max 30 characters)" -Default $currentNameShort -Validate {
        param($v) (-not [string]::IsNullOrWhiteSpace($v)) -and ($v.Length -le 30)
    } -ValidationMessage "Short name cannot be empty and must be 30 characters or fewer."

    $newNameFull = ReadWithDefault -Prompt "Full name (shown in the Teams app catalog/details - max 100 characters)" -Default $newNameShort -Validate {
        param($v) (-not [string]::IsNullOrWhiteSpace($v)) -and ($v.Length -le 100)
    } -ValidationMessage "Full name cannot be empty and must be 100 characters or fewer."
}
else {
    $newNameShort = $currentNameShort
    $newNameFull = $currentNameFull
}

WriteS -message "App name OK."

# ---------------------------------------------------------------------------
# Step 5: optional advanced overrides (app id / version)
# ---------------------------------------------------------------------------
WriteTitle -message "Step 5 of 7 - Advanced options (optional)"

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
# Step 6: output location
# ---------------------------------------------------------------------------
WriteTitle -message "Step 6 of 7 - Output location"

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
# Step 7: build the package
# ---------------------------------------------------------------------------
WriteTitle -message "Step 7 of 7 - Building package"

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

    # Apply id/version/name overrides structurally (safer than text-replace for values
    # that could otherwise coincidentally match elsewhere in the file).
    $manifestObject = $manifestContent | ConvertFrom-Json
    $manifestObject.id = $newId
    $manifestObject.version = $newVersion
    $manifestObject.name.short = $newNameShort
    $manifestObject.name.full = $newNameFull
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
    WriteI -message "  App name short  : $newNameShort$(if ($newNameShort -ne $currentNameShort) { ' (changed)' })"
    WriteI -message "  App name full   : $newNameFull$(if ($newNameFull -ne $currentNameFull) { ' (changed)' })"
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
