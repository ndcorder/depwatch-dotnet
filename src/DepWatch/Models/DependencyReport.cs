namespace DepWatch.Models;

public record DependencyReport
{
    public required Dependency Dependency { get; init; }
    public NuGetPackageInfo? PackageInfo { get; init; }
    public HealthStatus Status { get; init; } = HealthStatus.Healthy;
    public List<string> Reasons { get; init; } = [];
    public string? Error { get; init; }
}
