using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

/// <summary>
/// Writes one Gherkin feature per OpenSpec spec (<c>openspec/specs/&lt;capability&gt;/spec.md</c>): Feature = capability,
/// Rule = requirement, Scenario = scenario, steps word for word from the GIVEN/WHEN/THEN/AND bullets.
/// Files are rewritten only when their content changes, so unchanged specs keep the build incremental.
/// </summary>
public class SpecToFeature : Task
{
    private static readonly Regex Step = new(@"^- \*\*(GIVEN|WHEN|THEN|AND|BUT)\*\*\s+(.+)$");

    [Required] public ITaskItem[] Specs { get; set; } = [];

    [Required] public string OutputDirectory { get; set; } = "";

    [Output] public ITaskItem[] Features { get; set; } = [];

    public override bool Execute()
    {
        Directory.CreateDirectory(OutputDirectory);
        var features = new List<ITaskItem>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in Specs)
        {
            var path = spec.GetMetadata("FullPath");
            var capability = Path.GetFileName(Path.GetDirectoryName(path)!);
            var target = Path.Combine(OutputDirectory, capability + ".feature");
            var content = Convert(capability, File.ReadAllLines(path));
            if (!File.Exists(target) || File.ReadAllText(target) != content)
            {
                File.WriteAllText(target, content, new UTF8Encoding(false));
            }

            written.Add(Path.GetFullPath(target));
            features.Add(new TaskItem(target));
        }

        // Specs that were removed or renamed.
        foreach (var stale in Directory.GetFiles(OutputDirectory, "*.feature"))
        {
            if (!written.Contains(Path.GetFullPath(stale)))
            {
                File.Delete(stale);
            }
        }

        Features = features.ToArray();
        return !Log.HasLoggedErrors;
    }

    private string Convert(string capability, string[] lines)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Generated from openspec/specs/{capability}/spec.md at build time. Do not edit.");
        sb.AppendLine($"Feature: {capability}");
        var scenarios = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var inPurpose = false;
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("## "))
            {
                inPurpose = line == "## Purpose";
            }
            else if (inPurpose && line.Length > 0)
            {
                sb.AppendLine("  " + line);
            }
            else if (line.StartsWith("### Requirement: "))
            {
                sb.AppendLine();
                sb.AppendLine("  Rule: " + line.Substring("### Requirement: ".Length));
            }
            else if (line.StartsWith("#### Scenario: "))
            {
                // Gherkin needs unique scenario names within a feature; a repeated name gets a counter.
                var name = line.Substring("#### Scenario: ".Length);
                var count = scenarios[name] = scenarios.TryGetValue(name, out var n) ? n + 1 : 1;
                sb.AppendLine();
                sb.AppendLine("    Scenario: " + (count == 1 ? name : $"{name} ({count})"));
            }
            else if (Step.Match(line) is { Success: true } step)
            {
                var keyword = step.Groups[1].Value;
                sb.AppendLine($"      {keyword[0]}{keyword.Substring(1).ToLowerInvariant()} {step.Groups[2].Value}");
            }
        }

        return sb.ToString();
    }
}
