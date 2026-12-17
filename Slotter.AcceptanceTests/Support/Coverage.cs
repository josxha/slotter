using Reqnroll;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// The spec scenarios with acceptance tests, one <c>capability: scenario</c> per line in <see cref="FileName"/>.
/// <see cref="Hooks.CheckCoverage"/> fails a listed scenario that has a step without binding and an unlisted one that passes.
/// </summary>
public static class Coverage
{
    public const string FileName = "covered-scenarios.txt";

    public static IReadOnlySet<string> Listed { get; } = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, FileName))
        .Select(l => l.Trim())
        .Where(l => l.Length > 0 && !l.StartsWith('#'))
        .ToHashSet(StringComparer.Ordinal);

    public static string Name(FeatureInfo feature, ScenarioInfo scenario) => $"{feature.Title}: {scenario.Title}";
}
