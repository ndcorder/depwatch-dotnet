using DepWatch.Parsers;
using FluentAssertions;
using Xunit;

namespace DepWatch.Tests.Parsers;

public class SlnParserTests
{
    private readonly SlnParser _parser = new();

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), $"depwatch_test_{Guid.NewGuid()}");

    [Fact]
    public void Parse_ExtractsDependenciesFromReferencedCsprojs()
    {
        var dir = CreateTempDir();
        Directory.CreateDirectory(dir);

        try
        {
            File.WriteAllText(Path.Combine(dir, "App.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(dir, "Test.sln"), """
                Microsoft Visual Studio Solution File, Format Version 12.00
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "App", "App.csproj", "{11111111-1111-1111-1111-111111111111}"
                EndProject
                """);

            var deps = _parser.Parse(Path.Combine(dir, "Test.sln"));

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("Newtonsoft.Json");
            deps[0].Version.Should().Be("13.0.3");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Parse_AggregatesFromMultipleCsprojs()
    {
        var dir = CreateTempDir();
        Directory.CreateDirectory(dir);

        try
        {
            File.WriteAllText(Path.Combine(dir, "A.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Serilog" Version="3.1.1" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(dir, "B.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Dapper" Version="2.1.0" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(dir, "Test.sln"), """
                Microsoft Visual Studio Solution File, Format Version 12.00
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "A", "A.csproj", "{11111111-1111-1111-1111-111111111111}"
                EndProject
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "B", "B.csproj", "{22222222-2222-2222-2222-222222222222}"
                EndProject
                """);

            var deps = _parser.Parse(Path.Combine(dir, "Test.sln"));

            deps.Should().HaveCount(2);
            deps.Select(d => d.Id).Should().Contain("Serilog");
            deps.Select(d => d.Id).Should().Contain("Dapper");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Parse_DeduplicatesByPackageId()
    {
        var dir = CreateTempDir();
        Directory.CreateDirectory(dir);

        try
        {
            File.WriteAllText(Path.Combine(dir, "A.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Serilog" Version="3.1.1" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(dir, "B.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Serilog" Version="3.0.0" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(dir, "Test.sln"), """
                Microsoft Visual Studio Solution File, Format Version 12.00
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "A", "A.csproj", "{11111111-1111-1111-1111-111111111111}"
                EndProject
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "B", "B.csproj", "{22222222-2222-2222-2222-222222222222}"
                EndProject
                """);

            var deps = _parser.Parse(Path.Combine(dir, "Test.sln"));

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("Serilog");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Parse_SkipsMissingCsprojFiles()
    {
        var dir = CreateTempDir();
        Directory.CreateDirectory(dir);

        try
        {
            File.WriteAllText(Path.Combine(dir, "Test.sln"), """
                Microsoft Visual Studio Solution File, Format Version 12.00
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Missing", "Missing.csproj", "{11111111-1111-1111-1111-111111111111}"
                EndProject
                """);

            var deps = _parser.Parse(Path.Combine(dir, "Test.sln"));

            deps.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Parse_ResolvesSubdirectoryPaths()
    {
        var dir = CreateTempDir();
        var subDir = Path.Combine(dir, "src", "App");
        Directory.CreateDirectory(subDir);

        try
        {
            File.WriteAllText(Path.Combine(subDir, "App.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="MediatR" Version="12.0.0" />
                  </ItemGroup>
                </Project>
                """);

            var sep = Path.DirectorySeparatorChar;
            File.WriteAllText(Path.Combine(dir, "Test.sln"),
                "Microsoft Visual Studio Solution File, Format Version 12.00\n" +
                $"Project(\"{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}\") = \"App\", \"src{sep}App{sep}App.csproj\", \"{{11111111-1111-1111-1111-111111111111}}\"\n" +
                "EndProject\n");

            var deps = _parser.Parse(Path.Combine(dir, "Test.sln"));

            deps.Should().HaveCount(1);
            deps[0].Id.Should().Be("MediatR");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
