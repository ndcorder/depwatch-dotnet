using System.Text.RegularExpressions;
using DepWatch.Models;

namespace DepWatch.Parsers;

public partial class SlnParser : IProjectParser
{
    [GeneratedRegex(@"Project\(""\{[^}]+\}""\)\s*=\s*""[^""]+"",\s*""([^""]+\.csproj)"",\s*""\{[^}]+\}""")]
    private static partial Regex CsprojReferenceRegex();

    public IReadOnlyList<Dependency> Parse(string path)
    {
        var slnDir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var lines = File.ReadAllLines(path);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dependencies = new List<Dependency>();
        var csprojParser = new CsprojParser();

        foreach (var line in lines)
        {
            var match = CsprojReferenceRegex().Match(line);
            if (!match.Success)
                continue;

            var relativePath = match.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar);
            var resolvedPath = Path.GetFullPath(Path.Combine(slnDir, relativePath));

            if (!File.Exists(resolvedPath))
                continue;

            foreach (var dep in csprojParser.Parse(resolvedPath))
            {
                if (seen.Add(dep.Id))
                    dependencies.Add(dep);
            }
        }

        return dependencies;
    }
}
