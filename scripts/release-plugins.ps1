<#
    MultiShock Release All Plugins Script
    Builds each plugin, generates/validates a Manifest v2 plugin.json, packages it as a
    .msplugin (zip) archive, and computes a SHA-256 checksum for the plugin index.

    Usage: .\release-plugins.ps1 [-Plugin "PluginName"] [-Platform "linux-x64"] [-MinAppVersion "4.0.0"]
#>

param(
    [string]$Plugin = "",
    [string]$SdkVersion = "",
    [string]$MinAppVersion = "",
    [ValidateSet("win-x64", "linux-x64")]
    [string]$Platform = $(if ($IsLinux) { "linux-x64" } else { "win-x64" }),
    [string]$CatalogBaseUrl = "https://github.com/bwmp/Multishock.Plugins/releases/download/plugin-catalog"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Reads a property value out of a .csproj (first match wins).
function Get-CsprojProperty {
    param([string]$CsprojPath, [string]$Name)
    $content = Get-Content $CsprojPath -Raw
    $match = [regex]::Match($content, "<$Name>(.*?)</$Name>")
    if ($match.Success) { return $match.Groups[1].Value.Trim() }
    return $null
}

# Builds a Manifest v2 object from csproj metadata + the plugin's IPlugin id.
function New-PluginManifestV2 {
    param(
        [string]$PluginName,
        [string]$Version,
        [string]$CsprojPath,
        [string]$PluginId,
        [string]$SdkVersion,
        [string]$MinAppVersion,
        [string]$ManifestPath
    )

    $existing = $null
    $existingPath = $ManifestPath
    if (Test-Path $existingPath) {
        $existing = Get-Content $existingPath -Raw | ConvertFrom-Json -ErrorAction Stop
    }

    $description = Get-CsprojProperty $CsprojPath "Description"
    if (-not $description) { $description = $existing.description }
    $authors = Get-CsprojProperty $CsprojPath "Authors"
    if (-not $authors) { $authors = $existing.authors }
    $sourceUrl = Get-CsprojProperty $CsprojPath "PackageProjectUrl"
    if (-not $sourceUrl) { $sourceUrl = $existing.sourceUrl }

    $manifest = [ordered]@{
        manifestVersion = 2
        id              = $PluginId
        name            = if ($existing.name) { $existing.name } else { $PluginName }
        version         = $Version
        entryPoint      = "$PluginName.dll"
    }
    if ($description) { $manifest.description = $description }
    if ($authors) {
        $manifest.authors = if ($authors -is [string]) {
            @($authors -split ';' | ForEach-Object { $_.Trim() })
        } else {
            @($authors | Where-Object { $_ })
        }
    }
    if ($sourceUrl)   { $manifest.sourceUrl = $sourceUrl }
    if ($MinAppVersion) { $manifest.minAppVersion = $MinAppVersion }
    elseif ($existing.minAppVersion) { $manifest.minAppVersion = $existing.minAppVersion }
    if ($SdkVersion)  { $manifest.sdkVersion = $SdkVersion }
    elseif ($existing.sdkVersion) { $manifest.sdkVersion = $existing.sdkVersion }
    if ($null -ne $existing.hotReload) {
        if ($existing.hotReload -isnot [bool]) { throw "Manifest 'hotReload' must be a JSON boolean" }
        $manifest.hotReload = $existing.hotReload
    }
    $manifest.tags = @($existing.tags | Where-Object { $_ })
    # Each release asset contains the binary for only one of the declared build targets.
    $manifest.platforms = @($Platform)

    return $manifest
}

# Minimal Manifest v2 validation mirroring PluginSdk/Core/PluginManifest.Validate().
function Test-PluginManifestV2 {
    param($Manifest)
    $errors = @()
    $semver = '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-[0-9A-Za-z\-.]+)?(?:\+[0-9A-Za-z\-.]+)?$'

    if (-not $Manifest.id)   { $errors += "missing id" }
    if (-not $Manifest.name) { $errors += "missing name" }
    if (-not $Manifest.entryPoint) { $errors += "missing entryPoint" }
    if (-not $Manifest.version) { $errors += "missing version" }
    elseif ($Manifest.version -notmatch $semver) { $errors += "version '$($Manifest.version)' is not semver" }
    if ($Manifest.minAppVersion -and ($Manifest.minAppVersion -notmatch $semver)) { $errors += "minAppVersion not semver" }
    if ($Manifest.sdkVersion -and ($Manifest.sdkVersion -notmatch $semver)) { $errors += "sdkVersion not semver" }

    return $errors
}

# Reads the plugin id from the plugin's Plugin.cs (public ... PluginId = "...").
function Get-PluginId {
    param([string]$PluginFolder, [string]$PluginName)
    $pluginCs = Get-ChildItem -Path $PluginFolder -Filter "Plugin.cs" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($pluginCs) {
        $content = Get-Content $pluginCs.FullName -Raw
        $m = [regex]::Match($content, 'PluginId\s*=\s*"([^"]+)"')
        if ($m.Success) { return $m.Groups[1].Value }
    }
    # Fall back to an existing plugin.json id, then a derived id.
    $existing = Join-Path $PluginFolder "plugin.json"
    if (Test-Path $existing) {
        try {
            $j = Get-Content $existing -Raw | ConvertFrom-Json
            if ($j.id) { return $j.id }
        } catch { }
    }
    return "com.multishock." + $PluginName.ToLowerInvariant()
}

Write-Host ""
Write-Host "╔════════════════════════════════════════════════════════════╗" -ForegroundColor Magenta
Write-Host "║            MultiShock Plugin Release Builder               ║" -ForegroundColor Magenta
Write-Host "╚════════════════════════════════════════════════════════════╝" -ForegroundColor Magenta
Write-Host ""

# Get the repo root (parent of scripts folder, then Plugins subfolder)
$ScriptsDir = $PSScriptRoot
$PluginsRepoRoot = Split-Path -Parent $ScriptsDir
$RepoRoot = Join-Path $PluginsRepoRoot "Plugins"

if ($Platform -eq "linux-x64" -and -not $IsLinux) {
    throw "Linux packages must be built with PowerShell on Linux so platform-specific code and native libraries are included."
}
if ($Platform -eq "win-x64" -and $IsLinux) {
    throw "Windows packages must be built on Windows. Use -Platform linux-x64 on Linux."
}

function Get-ReleaseManifestPath {
    param([string]$PluginFolder)
    $linuxManifest = Join-Path $PluginFolder "plugin.linux.json"
    if ($Platform -eq "linux-x64" -and (Test-Path $linuxManifest)) { return $linuxManifest }
    return Join-Path $PluginFolder "plugin.json"
}

$ReleaseOutputDir = Join-Path $PluginsRepoRoot "releases"

# Create release output directory
New-Item -ItemType Directory -Force -Path $ReleaseOutputDir | Out-Null

$releaseConfig = Get-Content (Join-Path $PluginsRepoRoot "release-please-config.json") -Raw | ConvertFrom-Json
$releasePaths = @($releaseConfig.packages.PSObject.Properties.Name)

# Use the same release lineup for versioned releases and the installable catalog.
$PluginFolders = Get-ChildItem -Path $RepoRoot -Directory | Where-Object {
    "Plugins/$($_.Name)" -in $releasePaths -and
    (Test-Path (Join-Path $_.FullName "$($_.Name).csproj"))
} | Where-Object {
    $metadata = Get-Content (Get-ReleaseManifestPath $_.FullName) -Raw | ConvertFrom-Json
    $Platform -in @($metadata.platforms)
}

if ($Plugin) {
    $PluginFolders = $PluginFolders | Where-Object { $_.Name -eq $Plugin -or $_.Name -eq "${Plugin}Plugin" }
    if ($PluginFolders.Count -eq 0) {
        Write-Host "Error: Plugin '$Plugin' not found or not enabled for release!" -ForegroundColor Red
        exit 1
    }
}

if ($PluginFolders.Count -eq 0) {
    Write-Host "No plugins found to release." -ForegroundColor Yellow
    exit 0
}

Write-Host "Creating release builds for $($PluginFolders.Count) plugin(s)..." -ForegroundColor White
Write-Host ""

# Every plugin references the SDK version pinned in Directory.Build.props.
$sharedSdkVersion = Get-CsprojProperty (Join-Path $PluginsRepoRoot "Directory.Build.props") "PluginSdkVersion"
if (-not $sharedSdkVersion -or ($SdkVersion -and $SdkVersion -ne $sharedSdkVersion)) {
    throw "Release metadata must match PluginSdkVersion in Directory.Build.props."
}

$ReleasedPlugins = @()
$FailedPlugins = @()

foreach ($folder in $PluginFolders) {
    $pluginName = $folder.Name
    $csprojPath = Join-Path $folder.FullName "$pluginName.csproj"
    
    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Gray
    Write-Host "  Building: $pluginName" -ForegroundColor Cyan
    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Gray
    
    try {
        # Read version from manifest or csproj
        $version = "1.0.0"
        $manifestPath = Join-Path $PluginsRepoRoot ".release-please-manifest.json"
        if (Test-Path $manifestPath) {
            $manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
            $pluginPackagePath = "Plugins/$pluginName"
            if ($manifest.$pluginPackagePath) {
                $version = $manifest.$pluginPackagePath
            }
        }
        
        Write-Host "  Version: $version" -ForegroundColor Gray

        # Build
        Write-Host "  → Building..." -ForegroundColor Yellow
        dotnet build $csprojPath -c Release --nologo -v q -p:SkipPluginPackaging=true
        if ($LASTEXITCODE -ne 0) { throw "Build failed" }

        # Lay out the package with the same MSBuild target developers use locally, so the
        # catalog artifact never drifts from what `dotnet build` produces.
        $tempDir = Join-Path $folder.FullName "bin\Publish"
        if (Test-Path $tempDir) { Remove-Item -Recurse -Force $tempDir }
        dotnet msbuild $csprojPath -nologo -v q -t:StagePluginPackage -p:Configuration=Release "-p:PluginStagingDir=$tempDir"
        if ($LASTEXITCODE -ne 0) { throw "Packaging failed" }
        $entryAssembly = Join-Path $tempDir "$pluginName.dll"
        if (-not (Test-Path $entryAssembly -PathType Leaf)) { throw "Staged entry assembly not found: $entryAssembly" }

        # Generate + validate Manifest v2, overwriting any legacy plugin.json in the package.
        $pluginId = Get-PluginId -PluginFolder $folder.FullName -PluginName $pluginName
        $manifest = New-PluginManifestV2 -PluginName $pluginName -Version $version -CsprojPath $csprojPath `
            -PluginId $pluginId -SdkVersion $sharedSdkVersion -MinAppVersion $MinAppVersion `
            -ManifestPath (Get-ReleaseManifestPath $folder.FullName)

        $manifestErrors = Test-PluginManifestV2 -Manifest $manifest
        if ($manifestErrors.Count -gt 0) {
            throw "Manifest validation failed: $($manifestErrors -join '; ')"
        }

        $manifestPath = Join-Path $tempDir "plugin.json"
        $manifest | ConvertTo-Json -Depth 5 | Set-Content -Path $manifestPath -Encoding utf8
        Write-Host "  → Manifest v2 written (id: $pluginId)" -ForegroundColor Yellow

        # Create the .msplugin package (zip)
        $platformSuffix = if ($Platform -eq "linux-x64") { "-$Platform" } else { "" }
        $packageName = "$pluginName-$version$platformSuffix.msplugin"
        $packagePath = Join-Path $ReleaseOutputDir $packageName
        $zipStagingPath = "$packagePath.zip"

        if (Test-Path $packagePath) { Remove-Item $packagePath }
        if (Test-Path $zipStagingPath) { Remove-Item $zipStagingPath }
        # Antivirus scanners briefly lock freshly staged files; retry instead of failing the release.
        $zipAttempt = 0
        while ($true) {
            try {
                Compress-Archive -Path "$tempDir\*" -DestinationPath $zipStagingPath -CompressionLevel Optimal
                break
            }
            catch [System.IO.IOException] {
                $zipAttempt++
                if ($zipAttempt -ge 5) { throw }
                if (Test-Path $zipStagingPath) { Remove-Item $zipStagingPath }
                Start-Sleep -Seconds 2
            }
        }
        Move-Item -Path $zipStagingPath -Destination $packagePath

        # Re-open the exact artifact that will be published. This catches packaging and
        # JSON-shape regressions before a broken package can replace the live catalog asset.
        $archive = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
        try {
            $manifestEntry = $archive.Entries | Where-Object { $_.FullName -eq "plugin.json" } | Select-Object -First 1
            if (-not $manifestEntry) { throw "Published package is missing plugin.json" }

            $manifestReader = [System.IO.StreamReader]::new($manifestEntry.Open())
            try { $packagedManifest = $manifestReader.ReadToEnd() | ConvertFrom-Json }
            finally { $manifestReader.Dispose() }

            if ($packagedManifest.platforms -is [string]) {
                throw "Published package manifest 'platforms' must be a JSON array"
            }
            if ($packagedManifest.hotReload -ne $manifest.hotReload) {
                throw "Published package manifest changed the hot reload setting"
            }
            if (-not ($archive.Entries | Where-Object { $_.FullName -eq $packagedManifest.entryPoint })) {
                throw "Published package is missing entry point '$($packagedManifest.entryPoint)'"
            }
        }
        finally {
            $archive.Dispose()
        }

        # Compute SHA-256 checksum for the plugin index / updater verification
        $hash = (Get-FileHash -Path $packagePath -Algorithm SHA256).Hash.ToLowerInvariant()
        $checksumPath = "$packagePath.sha256"
        "$hash  $packageName" | Set-Content -Path $checksumPath -Encoding ascii

        $size = [math]::Round((Get-Item $packagePath).Length / 1KB, 2)
        Write-Host "  ✓ Created: $packageName ($size KB)" -ForegroundColor Green
        Write-Host "  ✓ SHA-256: $hash" -ForegroundColor Green

        $ReleasedPlugins += @{
            Name = $pluginName
            Id = $pluginId
            Version = $version
            Description = $manifest.description
            Authors = @($manifest.authors | Where-Object { $_ })
            Tags = @($manifest.tags | Where-Object { $_ })
            MinAppVersion = $manifest.minAppVersion
            SdkVersion = $manifest.sdkVersion
            Platforms = @($manifest.platforms)
            PackageName = $packageName
            PackagePath = $packagePath
            Sha256 = $hash
            Size = (Get-Item $packagePath).Length
        }

        Remove-Item -Recurse -Force $tempDir
    }
    catch {
        Write-Host "  ✗ Failed: $_" -ForegroundColor Red
        $FailedPlugins += $pluginName
    }
    
    Write-Host ""
}

# Summary
Write-Host "╔════════════════════════════════════════════════════════════╗" -ForegroundColor Green
Write-Host "║                    Release Summary                         ║" -ForegroundColor Green
Write-Host "╚════════════════════════════════════════════════════════════╝" -ForegroundColor Green
Write-Host ""
Write-Host "  Output directory: $ReleaseOutputDir" -ForegroundColor Gray
Write-Host ""

if ($ReleasedPlugins.Count -gt 0) {
    # The app consumes this index directly from the stable plugin-catalog release.
    # Generate it from the exact packages/checksums produced above so metadata cannot drift.
    $catalog = [ordered]@{
        schemaVersion = 1
        generatedAt = [DateTimeOffset]::UtcNow.ToString("o")
        plugins = @($ReleasedPlugins | Sort-Object Name | ForEach-Object {
            [ordered]@{
                id = $_.Id
                name = $_.Name
                version = $_.Version
                description = if ($_.Description) { $_.Description } else { "" }
                authors = @($_.Authors)
                tags = @($_.Tags)
                downloadUrl = "$($CatalogBaseUrl.TrimEnd('/'))/$($_.PackageName)"
                sha256 = $_.Sha256
                size = $_.Size
                minAppVersion = $_.MinAppVersion
                sdkVersion = $_.SdkVersion
                platforms = @($_.Platforms)
            }
        })
    }
    $catalogName = if ($Platform -eq "linux-x64") { "plugin-index.$Platform.json" } else { "plugin-index.json" }
    $catalogPath = Join-Path $ReleaseOutputDir $catalogName
    $catalog | ConvertTo-Json -Depth 8 | Set-Content -Path $catalogPath -Encoding utf8
    Write-Host "  ✓ Catalog: $catalogPath" -ForegroundColor Green
    Write-Host ""

    Write-Host "  Released plugins:" -ForegroundColor White
    $ReleasedPlugins | ForEach-Object {
        $sizeKb = [math]::Round($_.Size / 1KB, 2)
        Write-Host "    ✓ $($_.Name) v$($_.Version) ($sizeKb KB)" -ForegroundColor Green
        Write-Host "        sha256: $($_.Sha256)" -ForegroundColor DarkGray
    }
}

if ($FailedPlugins.Count -gt 0) {
    Write-Host ""
    Write-Host "  Failed:" -ForegroundColor Red
    $FailedPlugins | ForEach-Object {
        Write-Host "    ✗ $_" -ForegroundColor Red
    }
}

Write-Host ""

if ($FailedPlugins.Count -gt 0) {
    # CI must never publish a partial catalog: missing entries would make installed
    # plugins appear to vanish from the repository until the next successful run.
    exit 1
}
