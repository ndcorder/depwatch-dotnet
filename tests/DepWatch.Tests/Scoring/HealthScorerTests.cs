using DepWatch.Models;
using DepWatch.Scoring;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Scoring;

public class HealthScorerTests
{
    private readonly HealthScorer _scorer = new(stalenessThresholdDays: 365);

    private static Dependency TestDep => new("TestPackage", "1.0.0");

    [Fact]
    public void Score_HealthyPackage_ReturnsHealthy()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-30),
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Healthy);
        report.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Score_NullPackageInfo_ReturnsError()
    {
        var report = _scorer.Score(TestDep, null);

        report.Error.Should().Be("Package not found on NuGet");
        report.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public void Score_StalePackage_ReturnsStale()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-400),
            TotalVersions = 3
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Stale);
        report.Reasons.Should().ContainSingle()
            .Which.Should().Contain("400 days ago");
    }

    [Fact]
    public void Score_DeprecatedPackage_ReturnsAtRisk()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            IsDeprecated = true,
            DeprecationMessage = "Use NewPackage instead",
            AlternatePackageId = "NewPackage",
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.AtRisk);
        report.Reasons.Should().Contain(r => r.Contains("deprecated"));
        report.Reasons.Should().Contain(r => r.Contains("NewPackage"));
    }

    [Fact]
    public void Score_LowVulnerability_ReturnsAtRisk()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            Vulnerabilities = [new Vulnerability("https://example.com", "Moderate")],
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.AtRisk);
        report.Reasons.Should().Contain(r => r.Contains("low/moderate"));
    }

    [Fact]
    public void Score_HighVulnerability_ReturnsCritical()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            Vulnerabilities = [new Vulnerability("https://example.com", "High")],
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Critical);
        report.Reasons.Should().Contain(r => r.Contains("high/critical"));
    }

    [Fact]
    public void Score_MultipleIssues_ReturnsHighestSeverity()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-500),
            IsDeprecated = true,
            Vulnerabilities =
            [
                new Vulnerability("https://example.com/1", "Low"),
                new Vulnerability("https://example.com/2", "Critical")
            ],
            TotalVersions = 10
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Critical);
        report.Reasons.Should().HaveCountGreaterThan(2);
    }

    [Fact]
    public void Score_CustomThreshold_Respected()
    {
        var scorer = new HealthScorer(stalenessThresholdDays: 30);
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-45),
            TotalVersions = 5
        };

        var report = scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Stale);
    }

    [Fact]
    public void Score_CaseInsensitiveSeverity_High()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            Vulnerabilities = [new Vulnerability("https://example.com", "high")],
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Critical);
    }

    [Fact]
    public void Score_CaseInsensitiveSeverity_Moderate()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            Vulnerabilities = [new Vulnerability("https://example.com", "moderate")],
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.AtRisk);
    }

    [Fact]
    public void Score_NoPublishDate_StaysHealthy()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = null,
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.Healthy);
        report.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Score_DeprecatedWithoutMessage_ShowsGenericReason()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "1.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            IsDeprecated = true,
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.Status.Should().Be(HealthStatus.AtRisk);
        report.Reasons.Should().ContainSingle()
            .Which.Should().Be("Package is deprecated");
    }

    [Fact]
    public void Score_ReportIncludesPackageInfo()
    {
        var info = new NuGetPackageInfo
        {
            Id = "TestPackage",
            LatestVersion = "2.0.0",
            LatestPublishDate = DateTimeOffset.UtcNow.AddDays(-10),
            TotalVersions = 5
        };

        var report = _scorer.Score(TestDep, info);

        report.PackageInfo.Should().BeSameAs(info);
        report.Dependency.Should().Be(TestDep);
    }
}
