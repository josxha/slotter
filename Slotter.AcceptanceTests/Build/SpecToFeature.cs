#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

/// <summary>
/// Writes one Gherkin feature per capability: Feature = capability, Rule = requirement (statement as description),
/// Scenario = scenario, steps word for word from the GIVEN/WHEN/THEN/AND/BUT bullets.
/// Specs come from <c>openspec/specs/&lt;capability&gt;/spec.md</c>; the spec deltas of open changes
/// (<c>openspec/changes/&lt;change&gt;/specs/&lt;capability&gt;/spec.md</c>) are applied on top, so the features show the behavior
/// after archiving. Files are rewritten only when their content changes, so unchanged specs keep the build incremental.
/// </summary>
public class SpecToFeature : Task
{
    private static readonly Regex Step = new(@"^- \*\*(GIVEN|WHEN|THEN|AND|BUT)\*\*\s+(.+)$");
    private static readonly Regex Rename = new(@"^\s*-\s*(FROM|TO):\s*`?### Requirement:\s*(.+?)`?\s*$");

    // Description lines that Gherkin would read as keyword, tag, table, comment or doc string.
    private static readonly Regex GherkinLine = new(
        @"^\s*(Feature:|Rule:|Background:|Scenario|Example|Given |When |Then |And |But |\* |@|\||#|""""""|```)", RegexOptions.IgnoreCase);

    [Required] public ITaskItem[] Specs { get; set; } = [];

    /// <summary>Spec deltas of open changes.</summary>
    public ITaskItem[] Deltas { get; set; } = [];

    [Required] public string OutputDirectory { get; set; } = "";

    [Output] public ITaskItem[] Features { get; set; } = [];

    public override bool Execute()
    {
        var specs = new SortedDictionary<string, Spec>(StringComparer.Ordinal);
        foreach (var item in Specs)
        {
            var path = item.GetMetadata("FullPath");
            specs[Capability(path)] = Spec.Parse(File.ReadAllLines(path));
        }

        ApplyDeltas(specs);
        if (Log.HasLoggedErrors)
        {
            return false;
        }

        Directory.CreateDirectory(OutputDirectory);
        var features = new List<ITaskItem>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in specs)
        {
            var (capability, spec) = (pair.Key, pair.Value);
            var target = Path.Combine(OutputDirectory, capability + ".feature");
            var content = Render(capability, spec);
            if (!File.Exists(target) || File.ReadAllText(target) != content)
            {
                File.WriteAllText(target, content, new UTF8Encoding(false));
            }

            written.Add(Path.GetFullPath(target));
            features.Add(new TaskItem(target));
        }

        // Specs that were removed or renamed, with Reqnroll's code-behind and messages files.
        foreach (var file in Directory.GetFiles(OutputDirectory, "*.feature*"))
        {
            var feature = file.Substring(0, file.LastIndexOf(".feature", StringComparison.Ordinal) + ".feature".Length);
            if (!written.Contains(Path.GetFullPath(feature)))
            {
                File.Delete(file);
            }
        }

        Features = features.ToArray();
        return !Log.HasLoggedErrors;
    }

    private static string Capability(string specPath) => Path.GetFileName(Path.GetDirectoryName(specPath)!);

    /// <summary>ADDED and MODIFIED replace a requirement by name, REMOVED drops it, RENAMED renames it.</summary>
    private void ApplyDeltas(SortedDictionary<string, Spec> specs)
    {
        var touchedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Deltas.OrderBy(d => d.GetMetadata("FullPath"), StringComparer.Ordinal))
        {
            var path = item.GetMetadata("FullPath");
            var capability = Capability(path);
            var change = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(path)!)!)!);
            if (!specs.TryGetValue(capability, out var spec))
            {
                specs[capability] = spec = new Spec();
            }

            void Touch(string requirement)
            {
                var key = capability + "/" + requirement;
                if (touchedBy.TryGetValue(key, out var other) && other != change)
                {
                    Log.LogError($"Changes \"{other}\" and \"{change}\" both change requirement \"{requirement}\" of {capability}; merge one of them first.");
                }

                touchedBy[key] = change;
            }

            string? section = null;
            string? renameFrom = null;
            Requirement? current = null;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("## "))
                {
                    section = line.Substring(3).Split(' ')[0].ToUpperInvariant();
                    current = null;
                }
                else if (section == "RENAMED" && Rename.Match(line) is { Success: true } rename)
                {
                    if (rename.Groups[1].Value == "FROM")
                    {
                        renameFrom = rename.Groups[2].Value;
                    }
                    else if (renameFrom is not null && spec.Find(renameFrom) is { } renamed)
                    {
                        Touch(renameFrom);
                        renamed.Name = rename.Groups[2].Value;
                        Touch(renamed.Name);
                    }
                }
                else if (line.StartsWith("### Requirement: "))
                {
                    var name = line.Substring("### Requirement: ".Length).Trim();
                    Touch(name);
                    current = null;
                    if (section == "REMOVED")
                    {
                        spec.Requirements.RemoveAll(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    }
                    else if (section is "ADDED" or "MODIFIED")
                    {
                        current = new Requirement(name, change);
                        var index = spec.Requirements.FindIndex(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                        if (index >= 0)
                        {
                            spec.Requirements[index] = current;
                        }
                        else
                        {
                            spec.Requirements.Add(current);
                        }
                    }
                }
                else
                {
                    current?.Lines.Add(line);
                }
            }
        }
    }

    private static string Render(string capability, Spec spec)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Generated from openspec/specs/{capability}/spec.md and open changes at build time. Do not edit.");
        sb.AppendLine($"Feature: {capability}");
        foreach (var line in spec.Purpose.Where(l => l.Length > 0))
        {
            sb.AppendLine("  " + Description(line));
        }

        foreach (var requirement in spec.Requirements)
        {
            sb.AppendLine();
            sb.AppendLine("  Rule: " + requirement.Name);
            var inScenario = false;
            foreach (var line in requirement.Lines)
            {
                if (line.StartsWith("#### Scenario: "))
                {
                    inScenario = true;
                    sb.AppendLine();
                    if (requirement.Change is { } change)
                    {
                        sb.AppendLine("    @change:" + change);
                    }

                    sb.AppendLine("    Scenario: " + UniqueName(spec, line.Substring("#### Scenario: ".Length).Trim()));
                }
                else if (inScenario && Step.Match(line) is { Success: true } step)
                {
                    var keyword = step.Groups[1].Value;
                    sb.AppendLine($"      {keyword[0]}{keyword.Substring(1).ToLowerInvariant()} {step.Groups[2].Value}");
                }
                else if (!inScenario && line.Trim().Length > 0)
                {
                    // The requirement statement, so reports are readable without the spec.
                    sb.AppendLine("    " + Description(line.Trim()));
                }
            }
        }

        spec.ScenarioNames.Clear();
        return sb.ToString();
    }

    /// <summary>Gherkin needs unique scenario names within a feature; a repeated name gets a counter.</summary>
    private static string UniqueName(Spec spec, string name)
    {
        var count = spec.ScenarioNames[name] = spec.ScenarioNames.TryGetValue(name, out var n) ? n + 1 : 1;
        return count == 1 ? name : $"{name} ({count})";
    }

    private static string Description(string line) => GherkinLine.IsMatch(line) ? "> " + line : line;

    private sealed class Spec
    {
        public List<string> Purpose { get; } = [];
        public List<Requirement> Requirements { get; } = [];
        public Dictionary<string, int> ScenarioNames { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Requirement? Find(string name) =>
            Requirements.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        public static Spec Parse(string[] lines)
        {
            var spec = new Spec();
            var inPurpose = false;
            Requirement? current = null;
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("## "))
                {
                    inPurpose = line == "## Purpose";
                    current = null;
                }
                else if (line.StartsWith("### Requirement: "))
                {
                    current = new Requirement(line.Substring("### Requirement: ".Length).Trim(), null);
                    spec.Requirements.Add(current);
                }
                else if (current is not null)
                {
                    current.Lines.Add(line);
                }
                else if (inPurpose)
                {
                    spec.Purpose.Add(line);
                }
            }

            return spec;
        }
    }

    private sealed class Requirement(string name, string? change)
    {
        public string Name { get; set; } = name;

        /// <summary>The open change that adds or modifies the requirement; null for the archived spec.</summary>
        public string? Change { get; } = change;

        public List<string> Lines { get; } = [];
    }
}
