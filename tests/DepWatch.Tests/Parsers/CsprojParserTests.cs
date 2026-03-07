using DepWatch.Parsers;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Parsers;

public class CsprojParserTests
{
    private readonly CsprojParser _parser = new();

    private static string WriteTempCsproj(string xml)
    {
        var path = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.csproj");
        File.WriteAllText(path, xml);
        return path;
    }

    [Fact]
    public void Parse_ExtractsPackageReferencesFromAttributes()
    {
        var xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
                <PackageReference Include="Serilog" Version="3.1.1" />
              </ItemGroup>
            </Project>
            """;

        var path = WriteTempCsproj(xml);
        try
        {
            var deps = _parser.Parse(path);

            deps.Should().HaveCount(2);
            deps[0].Id.Should().Be("Newtonsoft.Json");
            deps[0].Version.Should().Be("13.0.3");
            deps[1].Id.Should().Be("Serilog");
            deps[1].Version.Should().Be("3.1.1");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_ExtractsVersionFromChildElement()
    {
        var xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Dapper">
                  <Version>2.1.0</Version>
                </PackageReference>
              </ItemGroup>
            </Project>
            """;

        var path = WriteTempCsproj(xml);
        try
        {
            var deps = _parser.Parse(path);

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("Dapper");
            deps[0].Version.Should().Be("2.1.0");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_SkipsEntriesWithoutVersion()
    {
        var xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="SomePackage" />
                <PackageReference Include="ValidPackage" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;

        var path = WriteTempCsproj(xml);
        try
        {
            var deps = _parser.Parse(path);

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("ValidPackage");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_SkipsEntriesWithoutInclude()
    {
        var xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Version="1.0.0" />
                <PackageReference Include="ValidPackage" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;

        var path = WriteTempCsproj(xml);
        try
        {
            var deps = _parser.Parse(path);

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("ValidPackage");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_ReturnsEmptyListForNoPackageReferences()
    {
        var xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net8.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """;

        var path = WriteTempCsproj(xml);
        try
        {
            var deps = _parser.Parse(path);

            deps.Should().BeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
