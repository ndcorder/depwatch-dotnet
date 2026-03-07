namespace DepWatch.Formatters;

using DepWatch.Models;
using Spectre.Console;

public class TableFormatter : IOutputFormatter
{
    public void Format(IReadOnlyList<DependencyReport> reports, TextWriter output)
    {
        var table = new Table();
        table.AddColumn("Package");
        table.AddColumn("Version");
        table.AddColumn("Latest");
        table.AddColumn("Last Published");
        table.AddColumn("Status");
        table.AddColumn("Issues");

        foreach (var report in reports)
        {
            var statusColor = report.Status switch
            {
                HealthStatus.Healthy => "green",
                HealthStatus.Stale => "yellow",
                HealthStatus.AtRisk => "orange1",
                HealthStatus.Critical => "red",
                _ => "white"
            };

            var issues = report.Reasons.Count > 0
                ? string.Join(", ", report.Reasons)
                : report.Error ?? "-";

            table.AddRow(
                Markup.Escape(report.Dependency.Id),
                Markup.Escape(report.Dependency.Version),
                Markup.Escape(report.PackageInfo?.LatestVersion ?? "?"),
                Markup.Escape(report.PackageInfo?.LatestPublishDate?.ToString("yyyy-MM-dd") ?? "?"),
                $"[{statusColor}]{Markup.Escape(report.Status.ToString())}[/]",
                Markup.Escape(issues));
        }

        AnsiConsole.Write(table);

        var counts = reports
            .GroupBy(r => r.Status)
            .OrderBy(g => g.Key)
            .Select(g => $"{g.Key}: {g.Count()}");

        AnsiConsole.MarkupLine($"[bold]Summary:[/] {string.Join(" | ", counts)}");
    }
}
