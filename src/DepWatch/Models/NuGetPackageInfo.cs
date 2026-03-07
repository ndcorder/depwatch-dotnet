namespace DepWatch.Models;

public record NuGetPackageInfo
{
    public required string Id { get; init; }
    public required string LatestVersion { get; init; }
    public DateTimeOffset? LatestPublishDate { get; init; }
    public bool IsDeprecated { get; init; }
    public string? DeprecationMessage { get; init; }
    public string? AlternatePackageId { get; init; }
    public List<Vulnerability> Vulnerabilities { get; init; } = [];
    public int TotalVersions { get; init; }
}
