using DepWatch.Formatters;
using DepWatch.Models;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Formatters;

public class CsvFormatterTests
{
    private readonly CsvFormatter _formatter = new();

    private static DependencyReport MakeReport(
        string id = "TestPkg", string version = "1.0.0",
        HealthStatus status = HealthStatus.Healthy,
        NuGetPackageInfo? info = null, List<string>? reasons = null, string? error = null)
    {
        return new DependencyReport
        {
            Dependency = new Dependency(id, version),
            PackageInfo = info,
            Status = status,
            Reasons = reasons ?? [],
            Error = error
        };
    }

    [Fact]
    public void Format_WritesHeaderLine()
    {
        var output = new StringWriter();
        _formatter.Format([], output);

        output.ToString().TrimEnd().Should().Be("Package,Version,Latest,LastPublished,Status,Issues");
    }

    [Fact]
    public void Format_WritesBasicReport()
    {
        var output = new StringWriter();
        var info = new NuGetPackageInfo
        {
            Id = "TestPkg",
            LatestVersion = "2.0.0",
            LatestPublishDate = new DateTimeOffset(2024, 6, 15, 0, 0, 0, TimeSpan.Zero),
            TotalVersions = 5
        };

        _formatter.Format([MakeReport(info: info)], output);

        var lines = output.ToString().TrimEnd().Split(Environment.NewLine);
        lines.Should().HaveCount(2);
        lines[1].Should().Be("TestPkg,1.0.0,2.0.0,2024-06-15,Healthy,-");
    }

    [Fact]
    public void Format_EscapesCommasInFields()
    {
        var output = new StringWriter();
        var report = MakeReport(
            reasons: ["Latest release was 500 days ago (threshold: 365), Package is deprecated"],
            status: HealthStatus.AtRisk);

        _formatter.Format([report], output);

        var lines = output.ToString().TrimEnd().Split(Environment.NewLine);
        // The issues field should be quoted because it contains commas
        lines[1].Should().Contain("\"");
    }

    [Fact]
    public void Format_ShowsErrorWhenNoReasons()
    {
        var output = new StringWriter();
        var report = MakeReport(error: "Package not found on NuGet");

        _formatter.Format([report], output);

        var lines = output.ToString().TrimEnd().Split(Environment.NewLine);
        lines[1].Should().Contain("Package not found on NuGet");
    }

    [Fact]
    public void Format_ShowsDashWhenNoIssues()
    {
        var output = new StringWriter();
        _formatter.Format([MakeReport()], output);

        var lines = output.ToString().TrimEnd().Split(Environment.NewLine);
        lines[1].Should().EndWith(",-");
    }

    [Fact]
    public void Format_HandlesNullPackageInfo()
    {
        var output = new StringWriter();
        _formatter.Format([MakeReport()], output);

        var lines = output.ToString().TrimEnd().Split(Environment.NewLine);
        lines[1].Should().Contain("?,?");
    }
}
