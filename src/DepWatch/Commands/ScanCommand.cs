using System.ComponentModel;
using DepWatch.Cache;
using DepWatch.Formatters;
using DepWatch.Models;
using DepWatch.Parsers;
using DepWatch.Scoring;
using DepWatch.Sources;
using Spectre.Console;
using Spectre.Console.Cli;

namespace DepWatch.Commands;

public class ScanCommand : AsyncCommand<ScanCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [Description("Path to .csproj, .sln, or directory")]
        [CommandArgument(0, "[PATH]")]
        public string? Path { get; init; }

        [Description("Output format: table, json, csv")]
        [CommandOption("--format")]
        [DefaultValue("table")]
        public string Format { get; init; } = "table";

        [Description("Staleness threshold in days")]
        [CommandOption("--threshold")]
        [DefaultValue(365)]
        public int Threshold { get; init; } = 365;

        [Description("Minimum severity: all, stale, at-risk, critical")]
        [CommandOption("--severity")]
        [DefaultValue("all")]
        public string Severity { get; init; } = "all";

        [Description("Bypass cache")]
        [CommandOption("--no-cache")]
        [DefaultValue(false)]
        public bool NoCache { get; init; }

        [Description("CI mode: no color, exit 1 on critical")]
        [CommandOption("--ci")]
        [DefaultValue(false)]
        public bool Ci { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var path = ResolvePath(settings.Path);
        if (path is null)
        {
            AnsiConsole.MarkupLine("[red]Error:[/] No .csproj or .sln file found.");
            return 1;
        }

        // Parse dependencies
        IProjectParser parser = path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
            ? new SlnParser()
            : new CsprojParser();

        IReadOnlyList<Dependency> dependencies;
        try
        {
            dependencies = parser.Parse(path);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error parsing {Markup.Escape(path)}:[/] {Markup.Escape(ex.Message)}");
            return 1;
        }

        if (dependencies.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No package references found.[/]");
            return 0;
        }

        // Fetch package info
        var cache = new FileCache();
        using var client = new NuGetApiClient();
        var scorer = new HealthScorer(settings.Threshold);
        var reports = new List<DependencyReport>();

        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Checking dependencies...", async ctx =>
            {
                var tasks = dependencies.Select(async dep =>
                {
                    NuGetPackageInfo? info = null;

                    if (!settings.NoCache)
                    {
                        info = await cache.GetAsync<NuGetPackageInfo>(dep.Id.ToLowerInvariant());
                    }

                    if (info is null)
                    {
                        try
                        {
                            info = await client.GetPackageInfoAsync(dep.Id);
                            if (info is not null && !settings.NoCache)
                            {
                                await cache.SetAsync(dep.Id.ToLowerInvariant(), info);
                            }
                        }
                        catch (Exception ex)
                        {
                            return new DependencyReport
                            {
                                Dependency = dep,
                                Error = ex.Message
                            };
                        }
                    }

                    return scorer.Score(dep, info);
                });

                reports.AddRange(await Task.WhenAll(tasks));
            });

        // Sort by severity (worst first)
        reports.Sort((a, b) => b.Status.CompareTo(a.Status));

        // Filter by severity
        var minStatus = settings.Severity.ToLowerInvariant() switch
        {
            "stale" => HealthStatus.Stale,
            "at-risk" => HealthStatus.AtRisk,
            "critical" => HealthStatus.Critical,
            _ => HealthStatus.Healthy
        };

        var filtered = reports.Where(r => r.Status >= minStatus).ToList();

        // Format output
        IOutputFormatter formatter = settings.Format.ToLowerInvariant() switch
        {
            "json" => new JsonFormatter(),
            "csv" => new CsvFormatter(),
            _ => new TableFormatter()
        };

        formatter.Format(filtered, Console.Out);

        // CI exit code
        if (settings.Ci && reports.Any(r => r.Status == HealthStatus.Critical))
            return 1;

        return 0;
    }

    private static string? ResolvePath(string? input)
    {
        var dir = input ?? Directory.GetCurrentDirectory();

        if (File.Exists(dir))
            return Path.GetFullPath(dir);

        if (Directory.Exists(dir))
        {
            // Look for .sln first, then .csproj
            var sln = Directory.GetFiles(dir, "*.sln").FirstOrDefault();
            if (sln is not null) return Path.GetFullPath(sln);

            var csproj = Directory.GetFiles(dir, "*.csproj").FirstOrDefault();
            if (csproj is not null) return Path.GetFullPath(csproj);
        }

        return null;
    }
}
