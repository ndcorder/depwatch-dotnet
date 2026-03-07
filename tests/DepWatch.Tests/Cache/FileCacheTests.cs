using DepWatch.Cache;
using DepWatch.Models;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Cache;

public class FileCacheTests : IDisposable
{
    private readonly FileCache _cache = new(TimeSpan.FromHours(1));
    private readonly string _cacheDir;

    public FileCacheTests()
    {
        _cacheDir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "depwatch", "cache")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "depwatch");
    }

    public void Dispose()
    {
        // Clean up test cache entries
        var testFile = Path.Combine(_cacheDir, "test-cache-pkg.json");
        if (File.Exists(testFile)) File.Delete(testFile);
    }

    [Fact]
    public async Task GetAsync_ReturnsNullForMissingKey()
    {
        var result = await _cache.GetAsync<NuGetPackageInfo>("nonexistent-pkg-xyz-12345");
        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAndGet_RoundTrips()
    {
        var info = new NuGetPackageInfo
        {
            Id = "test-cache-pkg",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow,
            TotalVersions = 3
        };

        await _cache.SetAsync("test-cache-pkg", info);
        var result = await _cache.GetAsync<NuGetPackageInfo>("test-cache-pkg");

        result.Should().NotBeNull();
        result!.Id.Should().Be("test-cache-pkg");
        result.LatestVersion.Should().Be("1.0.0");
        result.TotalVersions.Should().Be(3);
    }

    [Fact]
    public async Task GetAsync_ReturnsNullForExpiredEntry()
    {
        var shortTtlCache = new FileCache(TimeSpan.Zero);
        var info = new NuGetPackageInfo
        {
            Id = "test-cache-pkg",
            LatestVersion = "1.0.0",
            TotalVersions = 1
        };

        await shortTtlCache.SetAsync("test-cache-pkg", info);
        await Task.Delay(50); // Ensure mtime is in the past
        var result = await shortTtlCache.GetAsync<NuGetPackageInfo>("test-cache-pkg");

        result.Should().BeNull();
    }
}
