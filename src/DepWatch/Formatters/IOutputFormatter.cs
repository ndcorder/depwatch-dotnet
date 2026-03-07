namespace DepWatch.Formatters;

using DepWatch.Models;

public interface IOutputFormatter
{
    void Format(IReadOnlyList<DependencyReport> reports, TextWriter output);
}
