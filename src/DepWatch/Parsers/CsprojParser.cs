using System.Xml.Linq;
using DepWatch.Models;

namespace DepWatch.Parsers;

public class CsprojParser : IProjectParser
{
    public IReadOnlyList<Dependency> Parse(string path)
    {
        var doc = XDocument.Load(path);
        var dependencies = new List<Dependency>();

        foreach (var element in doc.Descendants("PackageReference"))
        {
            var id = element.Attribute("Include")?.Value;
            if (string.IsNullOrEmpty(id))
                continue;

            var version = element.Attribute("Version")?.Value
                          ?? element.Element("Version")?.Value;
            if (string.IsNullOrEmpty(version))
                continue;

            dependencies.Add(new Dependency(id, version));
        }

        return dependencies;
    }
}
