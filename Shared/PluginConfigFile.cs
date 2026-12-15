using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;

namespace MultiShock.Plugins.Shared;

// Linked into each consuming plugin so packages do not need a shared runtime assembly.
internal static class PluginConfigFile
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public static T? Read<T>(string path, JsonTypeInfo<T> typeInfo) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), typeInfo) ?? throw new JsonException();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public static bool IsPersistenceError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException
            or ArgumentException or InvalidOperationException;

    public static T LoadOrDefault<T>(string path, JsonTypeInfo<T>? typeInfo = null) where T : class, new()
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                return (typeInfo == null ? JsonSerializer.Deserialize<T>(json) : JsonSerializer.Deserialize(json, typeInfo)) ?? new T();
            }
        }
        catch (JsonException)
        {
            // Allow the user to replace malformed settings. Surface I/O errors to the host.
        }

        return new T();
    }

    public static void Save<T>(string path, T state, JsonTypeInfo<T>? typeInfo = null)
    {
        var json = typeInfo == null ? JsonSerializer.Serialize(state, WriteOptions) : JsonSerializer.Serialize(state, typeInfo);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}

internal sealed class PluginConfigFile<T>(string path, JsonTypeInfo<T> typeInfo, ILogger? logger = null) where T : class
{
    private readonly Lock _gate = new();
    public string? Error { get; private set; }
    public bool LoadFailed { get; private set; }

    public T Load(Func<T> createDefault, Func<T, bool>? isValid = null, bool saveDefaults = true)
    {
        lock (_gate)
        {
            try
            {
                var settings = PluginConfigFile.Read(path, typeInfo);
                if (settings != null && isValid != null && !isValid(settings))
                    throw new JsonException();

                LoadFailed = false;
                Error = null;
                if (settings != null) return settings;
            }
            catch (Exception ex) when (PluginConfigFile.IsPersistenceError(ex))
            {
                LoadFailed = true;
                Error = $"Could not load {Path.GetFileName(path)}. Changes are temporary. Repair or move the file and reload the plugin.";
                logger?.LogError(ex, "Failed to load {ConfigFile}", Path.GetFileName(path));
                return createDefault();
            }

            var defaults = createDefault();
            if (saveDefaults) Save(defaults);
            return defaults;
        }
    }

    public void Save(T settings)
    {
        lock (_gate)
        {
            // Never replace an unreadable file with defaults, even on a later automatic save.
            if (LoadFailed) return;

            try
            {
                PluginConfigFile.Save(path, settings, typeInfo);
                Error = null;
            }
            catch (Exception ex) when (PluginConfigFile.IsPersistenceError(ex))
            {
                Error = $"Could not save {Path.GetFileName(path)}. Check file permissions and disk space, then try again.";
                logger?.LogError(ex, "Failed to save {ConfigFile}", Path.GetFileName(path));
            }
        }
    }
}
