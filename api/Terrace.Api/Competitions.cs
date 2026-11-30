namespace Terrace.Api;

public record CompetitionOption(string Code, string Name);

public class TerraceOptions
{
    public List<CompetitionOption> Competitions { get; set; } = [];
}

/// <summary>The competitions this deployment serves, and whether the data is the built-in sample.</summary>
public record CompetitionCatalog(bool SampleData, IReadOnlyList<CompetitionOption> Competitions)
{
    public CompetitionOption? Find(string code) =>
        Competitions.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
}
