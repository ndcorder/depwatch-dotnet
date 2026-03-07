using System.Text.Json;
using DepWatch.Models;

namespace DepWatch.Sources;

public class NuGetApiClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly SemaphoreSlim _semaphore = new(10);
    private string? _registrationBaseUrl;

    public NuGetApiClient(HttpClient? httpClient = null)
    {
        _ownsHttpClient = httpClient is null;
        _httpClient = httpClient ?? new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        });
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
    }

    private async Task<string> GetRegistrationBaseUrl()
    {
        if (_registrationBaseUrl is not null)
            return _registrationBaseUrl;

        using var response = await _httpClient.GetAsync("https://api.nuget.org/v3/index.json");
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var resources = doc.RootElement.GetProperty("resources");

        string? fallback = null;
        string? versioned = null;

        foreach (var resource in resources.EnumerateArray())
        {
            if (!resource.TryGetProperty("@type", out var typeProp))
                continue;

            var type = typeProp.GetString();
            if (type is null)
                continue;

            if (type == "RegistrationsBaseUrl/3.6.0")
            {
                _registrationBaseUrl = resource.GetProperty("@id").GetString()!;
                return _registrationBaseUrl;
            }

            if (type.Contains("RegistrationsBaseUrl/Versioned"))
                versioned = resource.GetProperty("@id").GetString();
            else if (type.Contains("RegistrationsBaseUrl"))
                fallback = resource.GetProperty("@id").GetString();
        }

        _registrationBaseUrl = versioned ?? fallback
            ?? throw new InvalidOperationException("No RegistrationsBaseUrl found in NuGet service index.");

        return _registrationBaseUrl;
    }

    public async Task<NuGetPackageInfo?> GetPackageInfoAsync(string packageId, CancellationToken ct = default)
    {
        var baseUrl = await GetRegistrationBaseUrl();
        var url = $"{baseUrl.TrimEnd('/')}/{packageId.ToLowerInvariant()}/index.json";

        HttpResponseMessage response;
        await _semaphore.WaitAsync(ct);
        try
        {
            response = await _httpClient.GetAsync(url, ct);
        }
        finally
        {
            _semaphore.Release();
        }

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            response.Dispose();
            return null;
        }

        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        response.Dispose();
        var root = doc.RootElement;

        string? latestVersion = null;
        DateTimeOffset? latestPublishDate = null;
        bool isDeprecated = false;
        string? deprecationMessage = null;
        string? alternatePackageId = null;
        var vulnerabilities = new List<Vulnerability>();
        int totalVersions = 0;

        var pages = root.GetProperty("items");

        foreach (var page in pages.EnumerateArray())
        {
            JsonElement pageItems;

            if (page.TryGetProperty("items", out pageItems))
            {
                // Items are inline
            }
            else
            {
                // Need to fetch the page
                var pageId = page.GetProperty("@id").GetString()!;
                await _semaphore.WaitAsync(ct);
                HttpResponseMessage pageResponse;
                try
                {
                    pageResponse = await _httpClient.GetAsync(pageId, ct);
                }
                finally
                {
                    _semaphore.Release();
                }

                pageResponse.EnsureSuccessStatusCode();
                using var pageDoc = await JsonDocument.ParseAsync(
                    await pageResponse.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                pageResponse.Dispose();
                pageItems = pageDoc.RootElement.GetProperty("items").Clone();
            }

            foreach (var item in pageItems.EnumerateArray())
            {
                if (!item.TryGetProperty("catalogEntry", out var entry))
                    continue;

                totalVersions++;

                // Check if listed
                bool listed = true;
                if (entry.TryGetProperty("listed", out var listedProp))
                    listed = listedProp.GetBoolean();

                // Check published date (skip year 1900)
                DateTimeOffset? published = null;
                if (entry.TryGetProperty("published", out var publishedProp))
                {
                    if (publishedProp.TryGetDateTimeOffset(out var dto))
                        published = dto;
                }

                bool isUnlisted = !listed || (published.HasValue && published.Value.Year == 1900);

                if (isUnlisted)
                    continue;

                var version = entry.TryGetProperty("version", out var vProp) ? vProp.GetString() : null;

                if (version is null)
                    continue;

                // Track latest by publish date (or by position if no date)
                bool isNewer = latestVersion is null
                    || (published.HasValue && latestPublishDate.HasValue && published.Value > latestPublishDate.Value)
                    || (published.HasValue && !latestPublishDate.HasValue);

                if (isNewer)
                {
                    latestVersion = version;
                    latestPublishDate = published;

                    // Deprecation
                    isDeprecated = entry.TryGetProperty("deprecation", out var deprecation);
                    deprecationMessage = null;
                    alternatePackageId = null;

                    if (isDeprecated)
                    {
                        if (deprecation.TryGetProperty("message", out var msgProp))
                            deprecationMessage = msgProp.GetString();

                        if (deprecation.TryGetProperty("alternatePackage", out var altPkg)
                            && altPkg.TryGetProperty("id", out var altIdProp))
                            alternatePackageId = altIdProp.GetString();
                    }

                    // Vulnerabilities
                    vulnerabilities.Clear();
                    if (entry.TryGetProperty("vulnerabilities", out var vulns))
                    {
                        foreach (var vuln in vulns.EnumerateArray())
                        {
                            var advisoryUrl = vuln.TryGetProperty("advisoryUrl", out var urlProp)
                                ? urlProp.GetString() ?? ""
                                : "";
                            var severity = vuln.TryGetProperty("severity", out var sevProp)
                                ? sevProp.GetString() ?? ""
                                : "";
                            vulnerabilities.Add(new Vulnerability(advisoryUrl, severity));
                        }
                    }
                }
            }
        }

        if (latestVersion is null)
            return null;

        return new NuGetPackageInfo
        {
            Id = packageId,
            LatestVersion = latestVersion,
            LatestPublishDate = latestPublishDate,
            IsDeprecated = isDeprecated,
            DeprecationMessage = deprecationMessage,
            AlternatePackageId = alternatePackageId,
            Vulnerabilities = vulnerabilities,
            TotalVersions = totalVersions
        };
    }

    public async Task<IReadOnlyList<NuGetPackageInfo>> GetPackagesInfoAsync(
        IEnumerable<string> packageIds, CancellationToken ct = default)
    {
        var tasks = packageIds.Select(id => GetPackageInfoAsync(id, ct));
        var results = await Task.WhenAll(tasks);
        return results.Where(r => r is not null).Cast<NuGetPackageInfo>().ToList();
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _httpClient.Dispose();
        _semaphore.Dispose();
    }
}
