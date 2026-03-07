namespace DepWatch.Formatters;

using DepWatch.Models;

public class CsvFormatter : IOutputFormatter
{
    public void Format(IReadOnlyList<DependencyReport> reports, TextWriter output)
    {
        output.WriteLine("Package,Version,Latest,LastPublished,Status,Issues");

        foreach (var report in reports)
        {
            var issues = report.Reasons.Count > 0
                ? string.Join(", ", report.Reasons)
                : report.Error ?? "-";

            output.WriteLine(string.Join(",",
                EscapeCsv(report.Dependency.Id),
                EscapeCsv(report.Dependency.Version),
                EscapeCsv(report.PackageInfo?.LatestVersion ?? "?"),
                EscapeCsv(report.PackageInfo?.LatestPublishDate?.ToString("yyyy-MM-dd") ?? "?"),
                EscapeCsv(report.Status.ToString()),
                EscapeCsv(issues)));
        }
    }

    private static string EscapeCsv(string field)
    {
        if (field.Contains(',') || field.Contains('"') || field.Contains('\n'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }
}
