using System.Text.Json;
using DepWatch.Formatters;
using DepWatch.Models;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Formatters;

public class JsonFormatterTests
{
    private readonly JsonFormatter _formatter = new();

    [Fact]
    public void Format_ProducesValidJson()
    {
        var report = new DependencyReport
        {
            Dependency = new Dependency("TestPkg", "1.0.0"),
            Status = HealthStatus.Healthy
        };

        var output = new StringWriter();
        _formatter.Format([report], output);

        var action = () => JsonDocument.Parse(output.ToString());
        action.Should().NotThrow();
    }

    [Fact]
    public void Format_UsesCamelCasePropertyNames()
    {
        var report = new DependencyReport
        {
            Dependency = new Dependency("TestPkg", "1.0.0"),
            Status = HealthStatus.Healthy
        };

        var output = new StringWriter();
        _formatter.Format([report], output);

        var json = output.ToString();
        json.Should().Contain("\"dependency\":");
        json.Should().Contain("\"status\":");
    }

    [Fact]
    public void Format_SerializesHealthStatusAsString()
    {
        var reports = new List<DependencyReport>
        {
            new() { Dependency = new Dependency("A", "1.0"), Status = HealthStatus.Healthy },
            new() { Dependency = new Dependency("B", "1.0"), Status = HealthStatus.Stale },
            new() { Dependency = new Dependency("C", "1.0"), Status = HealthStatus.AtRisk },
            new() { Dependency = new Dependency("D", "1.0"), Status = HealthStatus.Critical }
        };

        var output = new StringWriter();
        _formatter.Format(reports, output);

        var json = output.ToString();
        json.Should().Contain("\"Healthy\"");
        json.Should().Contain("\"Stale\"");
        json.Should().Contain("\"AtRisk\"");
        json.Should().Contain("\"Critical\"");
        json.Should().NotContainAny("\"0\"", "\"1\"", "\"2\"", "\"3\"");
    }

    [Fact]
    public void Format_EmptyListProducesEmptyArray()
    {
        var output = new StringWriter();
        _formatter.Format([], output);

        output.ToString().Trim().Should().Be("[]");
    }

    [Fact]
    public void Format_IncludesPackageInfoWhenPresent()
    {
        var report = new DependencyReport
        {
            Dependency = new Dependency("TestPkg", "1.0.0"),
            PackageInfo = new NuGetPackageInfo
            {
                Id = "TestPkg",
                LatestVersion = "2.0.0",
                LatestPublishDate = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
                TotalVersions = 10
            }
        };

        var output = new StringWriter();
        _formatter.Format([report], output);

        var json = output.ToString();
        json.Should().Contain("\"latestVersion\": \"2.0.0\"");
        json.Should().Contain("\"totalVersions\": 10");
    }
}
