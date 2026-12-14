<#
.SYNOPSIS
    Creates a plugin project, page and working flow node in the plugin solution.
.EXAMPLE
    .\scripts\new-plugin.ps1 -Name "My Plugin" -Id "com.example.myplugin" -Description "Process text"
.PARAMETER RegisterRelease
    Also add the project to the release allowlist and version manifest.
#>
param(
    [string]$Name,
    [string]$Id,
    [string]$Description,
    [switch]$RegisterRelease
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$templates = Join-Path $PSScriptRoot "templates"
$props = [xml](Get-Content (Join-Path $root "Directory.Build.props") -Raw)
$sdkVersion = $props.SelectSingleNode('/Project/PropertyGroup/PluginSdkVersion').InnerText
if (-not $sdkVersion) { throw "PluginSdkVersion is missing from Directory.Build.props." }

if (-not $Name) { $Name = Read-Host "Plugin display name" }
$Name = $Name.Trim()
if ($Name -cnotmatch '^[A-Za-z][A-Za-z0-9 _-]*$') {
    throw "Start the name with a letter and use only letters, digits, spaces, underscores or hyphens."
}
$folder = $Name -creplace '[^a-zA-Z0-9]', ''
$folder = $folder.Substring(0, 1).ToUpperInvariant() + $folder.Substring(1)
if ($folder -match '^(CON|AUX|PRN|NUL|COM[1-9]|LPT[1-9])$') { throw "Reserved folder name: $folder" }
$route = $folder.ToLowerInvariant()
$relative = "Plugins/$folder"
$pluginPath = Join-Path $root $relative
if (Test-Path -LiteralPath $pluginPath) { throw "Plugin folder already exists: $pluginPath" }

if (-not $Id) {
    $defaultId = "com.multishock.$route"
    $Id = Read-Host "Plugin ID [$defaultId]"
    if ([string]::IsNullOrWhiteSpace($Id)) { $Id = $defaultId }
}
if ($Id -cnotmatch '^[a-z0-9]+([.-][a-z0-9]+)+$') {
    throw "Use a lowercase plugin ID such as com.example.myplugin."
}
$normalizedId = $Id.Replace('.', '-')
foreach ($existing in Get-ChildItem -Path (Join-Path $root 'Plugins/*/plugin.json')) {
    $metadata = Get-Content -LiteralPath $existing.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($metadata.id.Replace('.', '-') -eq $normalizedId) { throw "Plugin ID or route already in use: $Id" }
}

if (-not $Description) { $Description = Read-Host "Short description" }
if ([string]::IsNullOrWhiteSpace($Description)) { $Description = "$Name plugin for MultiShock" }
$replacements = @{
    PLUGIN_FOLDER = $folder
    PLUGIN_ID = $Id
    NORMALIZED_ID = $normalizedId
    DISPLAY_NAME = $Name
    DESCRIPTION = $Description
    DESCRIPTION_LITERAL = ConvertTo-Json -InputObject $Description -Compress
    ROUTE_NAME = $route
    SDK_VERSION = $sdkVersion
    DATE = Get-Date -Format "yyyy-MM-dd"
}
$files = @{
    'Plugin.csproj' = "$folder.csproj"
    'plugin.json' = 'plugin.json'
    'Plugin.cs' = 'Plugin.cs'
    '_Imports.razor' = '_Imports.razor'
    'HomePage.razor' = 'HomePage.razor'
    'ExampleNode.cs' = 'Nodes/ExampleNode.cs'
    'CHANGELOG.md' = 'CHANGELOG.md'
    'README.md' = 'README.md'
}
$utf8 = [System.Text.UTF8Encoding]::new($false)
New-Item -ItemType Directory -Path (Join-Path $pluginPath 'Nodes') -Force | Out-Null
foreach ($file in $files.GetEnumerator()) {
    $template = Get-Content -LiteralPath (Join-Path $templates "$($file.Key).template") -Raw -Encoding UTF8
    $content = [regex]::Replace($template, '\{\{([A-Z_]+)\}\}', {
        param($match)
        $key = $match.Groups[1].Value
        if (-not $replacements.ContainsKey($key)) { throw "Unknown template variable: $key" }
        return $replacements[$key]
    })
    [System.IO.File]::WriteAllText((Join-Path $pluginPath $file.Value), $content, $utf8)
}

$solution = Join-Path $root "MultiShock.Plugins.slnx"
$project = Join-Path $pluginPath "$folder.csproj"
dotnet sln $solution add $project --solution-folder Plugins
if ($LASTEXITCODE -ne 0) { throw "Could not add $project to the solution." }

if ($RegisterRelease) {
    $configPath = Join-Path $root "release-please-config.json"
    $versionsPath = Join-Path $root ".release-please-manifest.json"
    $config = Get-Content $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $versions = Get-Content $versionsPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $package = [ordered]@{
        'release-type' = 'simple'
        component = $folder
        'changelog-path' = 'CHANGELOG.md'
        'extra-files' = @("$folder.csproj", @{ type = 'json'; path = 'plugin.json'; jsonpath = '$.version' })
    }
    $config.packages | Add-Member -NotePropertyName $relative -NotePropertyValue $package
    $metadata = Get-Content (Join-Path $pluginPath "plugin.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    $versions | Add-Member -NotePropertyName $relative -NotePropertyValue $metadata.version
    [System.IO.File]::WriteAllText($configPath, ($config | ConvertTo-Json -Depth 10), $utf8)
    [System.IO.File]::WriteAllText($versionsPath, ($versions | ConvertTo-Json -Depth 10), $utf8)
}

Write-Host "Created $Name with SDK $sdkVersion at /plugins/$normalizedId/$route"
Write-Host "Build without installing with dotnet build $relative/$folder.csproj -p:SkipPluginPackaging=true"
