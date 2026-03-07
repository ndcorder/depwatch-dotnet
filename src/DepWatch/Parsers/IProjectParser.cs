using DepWatch.Models;

namespace DepWatch.Parsers;

public interface IProjectParser
{
    IReadOnlyList<Dependency> Parse(string path);
}
