namespace DepWatch.Formatters;

using System.Text.Json;
using DepWatch.Models;

public class JsonFormatter : IOutputFormatter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public void Format(IReadOnlyList<DependencyReport> reports, TextWriter output)
    {
        var json = JsonSerializer.Serialize(reports, Options);
        output.Write(json);
    }
}
