# Check release metadata, compile a fresh starter and test packaging without touching a local install.
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$props = [xml](Get-Content (Join-Path $root "Directory.Build.props") -Raw)
$sdk = $props.SelectSingleNode('/Project/PropertyGroup/PluginSdkVersion').InnerText
if (-not $sdk) { throw 'PluginSdkVersion is missing.' }
$config = Get-Content (Join-Path $root 'release-please-config.json') -Raw | ConvertFrom-Json
$versions = Get-Content (Join-Path $root '.release-please-manifest.json') -Raw | ConvertFrom-Json
$paths = @($config.packages.PSObject.Properties.Name)
if (Compare-Object $paths @($versions.PSObject.Properties.Name)) { throw 'Release allowlist and versions differ.' }

$ids = @{}
foreach ($path in $paths) {
    $folder = Join-Path $root $path
    $name = Split-Path -Leaf $path
    $project = [xml](Get-Content (Join-Path $folder "$name.csproj") -Raw)
    $version = $project.SelectSingleNode('/Project/PropertyGroup/PluginVersion').InnerText
    if ($version -ne $versions.$path) { throw "Version mismatch for $name." }
    $main = Get-Content (Join-Path $folder 'plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $main.id -or $ids.ContainsKey($main.id)) { throw "Missing or duplicate ID for $name." }
    $ids[$main.id] = $true
    foreach ($file in Get-ChildItem -LiteralPath $folder -Filter 'plugin*.json' -File) {
        $data = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($data.manifestVersion -ne 2 -or $data.sdkVersion -ne $sdk -or $data.version -ne $version -or
            $data.id -cne $main.id -or $data.entryPoint -cne "$name.dll" -or
            $data.platforms -isnot [array] -or -not $data.platforms.Count) {
            throw "Incompatible metadata in $($file.FullName). Expected SDK $sdk, plugin $version and $name.dll."
        }
        if ($file.Name -eq 'plugin.linux.json' -and 'linux-x64' -notin $data.platforms) {
            throw "Linux manifest for $name does not declare linux-x64."
        }
        $canReload = $name -notin 'ImageDetection', 'SpeechToText', 'SteamVROverlay'
        if ($data.hotReload -isnot [bool] -or $data.hotReload -ne $canReload) {
            throw "Unexpected hot reload setting in $($file.FullName)."
        }
    }
}
Write-Host "Checked $($paths.Count) release projects against SDK $sdk."

$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$fixture = Join-Path $temp ("multishock-starter-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $fixture 'scripts') -Force | Out-Null
try {
    foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props',
                      'release-please-config.json', '.release-please-manifest.json') {
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $fixture
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'templates') -Destination (Join-Path $fixture 'scripts') -Recurse
    $generator = Join-Path $fixture 'scripts/new-plugin.ps1'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'new-plugin.ps1') -Destination $generator
    New-Item -ItemType Directory -Path (Join-Path $fixture 'Plugins') | Out-Null
    [IO.File]::WriteAllText((Join-Path $fixture 'MultiShock.Plugins.slnx'), '<Solution />')
    $description = 'Test "quoted" text, C:\Models, {{DATE}} and $1'
    & $generator -Name 'Starter Check' -Id 'com.example.starter' -Description $description
    $plugin = Join-Path $fixture 'Plugins/StarterCheck'
    $project = Join-Path $plugin 'StarterCheck.csproj'
    $metadata = Get-Content (Join-Path $plugin 'plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($metadata.sdkVersion -ne $sdk -or $metadata.description -cne $description -or $metadata.entryPoint -ne 'StarterCheck.dll' -or
        $metadata.hotReload -isnot [bool] -or -not $metadata.hotReload) {
        throw 'Starter manifest did not preserve the supplied metadata and pinned SDK.'
    }
    foreach ($file in 'release-please-config.json', '.release-please-manifest.json') {
        if ((Get-FileHash (Join-Path $root $file)).Hash -ne (Get-FileHash (Join-Path $fixture $file)).Hash) {
            throw "Creating a local starter changed $file."
        }
    }
    dotnet build $project -c Release --nologo -p:SkipPluginPackaging=true
    if ($LASTEXITCODE -ne 0) { throw 'Starter build failed.' }
    $assets = Get-Content (Join-Path $plugin 'obj/project.assets.json') -Raw | ConvertFrom-Json
    if ("PiShock.MultiShock.PluginSdk/$sdk" -notin $assets.libraries.PSObject.Properties.Name) {
        throw "Starter did not resolve SDK $sdk."
    }

    $local = Join-Path $fixture 'local plugins'
    $output = Join-Path $fixture 'artifacts'
    New-Item -ItemType Directory -Path $local | Out-Null
    foreach ($extension in 'dll', 'pdb', 'deps.json') {
        [IO.File]::WriteAllText((Join-Path $local "StarterCheck.$extension"), 'preserve')
    }
    dotnet msbuild $project -nologo -t:PackPluginPackage -p:Configuration=Release "-p:LocalPluginDir=$local" "-p:PluginPackageDir=$output"
    if ($LASTEXITCODE -ne 0) { throw 'Starter packaging failed.' }
    if (@(Get-ChildItem -LiteralPath $local -File).Count -ne 3) { throw 'Redirected packaging changed the local installation.' }
    $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $output 'StarterCheck.msplugin'))
    try {
        if (-not $archive.GetEntry('plugin.json') -or -not $archive.GetEntry($metadata.entryPoint) -or
            $archive.Entries.Name -match 'MultiShock\.PluginSdk\.dll$') {
            throw 'Starter package is incomplete or contains a duplicate SDK.'
        }
    }
    finally { $archive.Dispose() }
    Write-Host 'Starter compiled and packaged successfully.'
}
finally {
    $resolved = (Resolve-Path -LiteralPath $fixture).Path
    if ($resolved -ne $fixture -or (Split-Path -Leaf $resolved) -notmatch '^multishock-starter-[a-f0-9]{32}$') {
        throw "Unexpected starter fixture path: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
