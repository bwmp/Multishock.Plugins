# MultiShock Plugin Scripts

Scripts for creating, building, and managing MultiShock plugins.

## Quick Start

```powershell
# From repo root:
.\scripts\new-plugin.ps1
```

## Available Scripts

| Script | Description |
|--------|-------------|
| `new-plugin.ps1` | Interactive wizard to create a new plugin project |
| `build-plugins.ps1` | Build all plugins (or a specific one) |
| `release-plugins.ps1` | Create release archives for distribution |
| `list-plugins.ps1` | List all plugins with their status |

## Usage Examples

### Create a New Plugin

```powershell
# Interactive mode - prompts for name, ID, and description
.\scripts\new-plugin.ps1

# With parameters
.\scripts\new-plugin.ps1 -Name "Text Tools" -Id "com.example.texttools" -Description "Process text"
```

The wizard creates a local project and adds it to the solution. Run `.\scripts\test-plugin-sdk.ps1` to verify SDK compatibility and build a temporary starter.

### Build Plugins

```powershell
# Build all plugins (Release)
.\scripts\build-plugins.ps1

# Build specific plugin
.\scripts\build-plugins.ps1 -Plugin "TwitchIntegration"

# Build in Debug mode
.\scripts\build-plugins.ps1 -Configuration Debug
```

### Create Release Archives

```powershell
# Release all plugins
.\scripts\release-plugins.ps1

# Release specific plugin
.\scripts\release-plugins.ps1 -Plugin "TwitchIntegration"
```

Release archives are created in the `releases/` folder at the repo root. The script builds each
plugin, runs the shared `StagePluginPackage` MSBuild target from `Directory.Build.targets`, writes a
validated Manifest v2 `plugin.json`, zips the result, and records a SHA-256 checksum. The `sdkVersion`
stamped into each manifest is `PluginSdkVersion` from `Directory.Build.props`.

### List Plugins

```powershell
.\scripts\list-plugins.ps1
```

Shows all plugins with their ID, version, description, and build status.

## GitHub Actions

The repository includes automated workflows:

| Workflow | Trigger | Description |
|----------|---------|-------------|
| `build.yml` | Push/PR to main | Builds and tests `MultiShock.Plugins.slnx`, uploads the `.msplugin` packages |
| `release-please.yml` | Push to main | Creates release PRs and publishes releases |

## Release Please Integration

Pass `-RegisterRelease` when creating a plugin approved for publication. This adds its configuration and version to the release list. Each registered plugin has
- Its own `CHANGELOG.md` managed by release-please
- Unique release tags: `<PluginName>-v<version>` (for example `TwitchIntegration-v1.3.0`)
- Separate version tracking in `.release-please-manifest.json`
