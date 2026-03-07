using System.Text.Json;

namespace DepWatch.Cache;

public class FileCache
{
    private static readonly JsonSerializerOptions SerializeOptions = new() { WriteIndented = true };

    private readonly string _cacheDir;
    private readonly TimeSpan _ttl;
    private bool _ensuredDirectory;

    public FileCache(TimeSpan? ttl = null)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _cacheDir = OperatingSystem.IsWindows()
            ? Path.Combine(localAppData, "depwatch", "cache")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "depwatch");

        _ttl = ttl ?? TimeSpan.FromHours(4);
    }

    private void EnsureDirectory()
    {
        if (!_ensuredDirectory)
        {
            Directory.CreateDirectory(_cacheDir);
            _ensuredDirectory = true;
        }
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        var path = Path.Combine(_cacheDir, $"{key}.json");

        if (!File.Exists(path))
            return null;

        var mtime = File.GetLastWriteTimeUtc(path);
        if (mtime + _ttl < DateTime.UtcNow)
        {
            File.Delete(path);
            return null;
        }

        var json = await File.ReadAllTextAsync(path, ct);
        return JsonSerializer.Deserialize<T>(json);
    }

    public async Task SetAsync<T>(string key, T value, CancellationToken ct = default) where T : class
    {
        EnsureDirectory();
        var path = Path.Combine(_cacheDir, $"{key}.json");
        var json = JsonSerializer.Serialize(value, SerializeOptions);
        await File.WriteAllTextAsync(path, json, ct);
    }

    public void Clear()
    {
        foreach (var file in Directory.EnumerateFiles(_cacheDir, "*.json"))
        {
            File.Delete(file);
        }
    }
}
