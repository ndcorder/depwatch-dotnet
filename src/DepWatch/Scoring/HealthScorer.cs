using DepWatch.Models;

namespace DepWatch.Scoring;

public class HealthScorer
{
    private readonly int _stalenessThresholdDays;

    public HealthScorer(int stalenessThresholdDays = 365)
    {
        _stalenessThresholdDays = stalenessThresholdDays;
    }

    public DependencyReport Score(Dependency dependency, NuGetPackageInfo? packageInfo)
    {
        if (packageInfo is null)
        {
            return new DependencyReport
            {
                Dependency = dependency,
                PackageInfo = null,
                Status = HealthStatus.Healthy,
                Reasons = [],
                Error = "Package not found on NuGet"
            };
        }

        var status = HealthStatus.Healthy;
        var reasons = new List<string>();

        // 1. Staleness check
        if (packageInfo.LatestPublishDate.HasValue)
        {
            var daysSincePublish = (int)(DateTimeOffset.UtcNow - packageInfo.LatestPublishDate.Value).TotalDays;
            if (daysSincePublish > _stalenessThresholdDays)
            {
                reasons.Add($"Latest release was {daysSincePublish} days ago (threshold: {_stalenessThresholdDays})");
                if (status < HealthStatus.Stale)
                    status = HealthStatus.Stale;
            }
        }

        // 2. Deprecation check
        if (packageInfo.IsDeprecated)
        {
            var reason = "Package is deprecated";
            if (packageInfo.DeprecationMessage is not null)
                reason += $": {packageInfo.DeprecationMessage}";
            reasons.Add(reason);

            if (packageInfo.AlternatePackageId is not null)
                reasons.Add($"Suggested alternative: {packageInfo.AlternatePackageId}");

            if (status < HealthStatus.AtRisk)
                status = HealthStatus.AtRisk;
        }

        // 3. Low/Moderate vulnerabilities
        var lowModerate = packageInfo.Vulnerabilities
            .Count(v => v.Severity.Equals("Low", StringComparison.OrdinalIgnoreCase)
                     || v.Severity.Equals("Moderate", StringComparison.OrdinalIgnoreCase));
        if (lowModerate > 0)
        {
            reasons.Add($"{lowModerate} low/moderate vulnerability(ies)");
            if (status < HealthStatus.AtRisk)
                status = HealthStatus.AtRisk;
        }

        // 4. High/Critical vulnerabilities
        var highCritical = packageInfo.Vulnerabilities
            .Count(v => v.Severity.Equals("High", StringComparison.OrdinalIgnoreCase)
                     || v.Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase));
        if (highCritical > 0)
        {
            reasons.Add($"{highCritical} high/critical vulnerability(ies)");
            status = HealthStatus.Critical;
        }

        return new DependencyReport
        {
            Dependency = dependency,
            PackageInfo = packageInfo,
            Status = status,
            Reasons = reasons
        };
    }
}
