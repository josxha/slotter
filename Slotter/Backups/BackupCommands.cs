namespace Slotter.Backups;

/// <summary>
/// Command line: <c>backup [--sections a,b] [--without-secrets] [--output file]</c> and
/// <c>restore &lt;file&gt; [--sections a,b] [--password-file file] [--prefer-backup] [--delete]</c>.
/// Runs without the web interface; returns the process exit code.
/// </summary>
public static class BackupCommands
{
    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] is "backup" or "restore";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<BackupService>();
        try
        {
            var options = Parse(args.Skip(1).ToList(), out var positional);
            var sections = options.TryGetValue("sections", out var list) && list is not null
                ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(s => Enum.Parse<BackupSection>(s, ignoreCase: true)).ToList()
                : null;
            return args[0] == "backup"
                ? await BackupAsync(service, sections ?? [.. BackupCatalog.DefaultSections], options.ContainsKey("without-secrets"),
                    options.GetValueOrDefault("output"), output, ct)
                : await RestoreAsync(service, positional, sections, options, output, ct);
        }
        catch (ArgumentException e)
        {
            await output.WriteLineAsync($"Error: {e.Message}");
            return 2;
        }
    }

    private static async Task<int> BackupAsync(BackupService service, IReadOnlyList<BackupSection> sections, bool withoutSecrets, string? target,
        TextWriter output, CancellationToken ct)
    {
        var result = await service.CreateAsSystemAsync(BackupKind.OneTime, sections, withoutSecrets, ct);
        if (!result.Succeeded)
        {
            await output.WriteLineAsync($"Backup failed: {result.Message ?? result.Problem.ToString()}");
            return 1;
        }

        var path = Path.Combine(service.Directory, result.Value!.FileName);
        if (target is not null)
        {
            File.Copy(path, target, overwrite: true);
            path = Path.GetFullPath(target);
        }

        await output.WriteLineAsync($"Backup created: {path} ({string.Join(", ", result.Value.Sections)})");
        return 0;
    }

    private static async Task<int> RestoreAsync(BackupService service, IReadOnlyList<string> positional, IReadOnlyList<BackupSection>? sections,
        IReadOnlyDictionary<string, string?> options, TextWriter output, CancellationToken ct)
    {
        if (positional.Count != 1)
        {
            throw new ArgumentException("restore needs exactly one backup file.");
        }

        var password = options.GetValueOrDefault("password-file") is { } passwordFile ? (await File.ReadAllTextAsync(passwordFile, ct)).TrimEnd('\r', '\n') : null;
        await using var input = File.OpenRead(positional[0]);
        var stored = await service.StoreAsync(input, password, ct);
        if (!stored.Succeeded)
        {
            await output.WriteLineAsync($"Restore failed: {stored.Message ?? stored.Problem.ToString()}");
            return 1;
        }

        var strategy = new SectionStrategy(options.ContainsKey("prefer-backup"), options.ContainsKey("delete"));
        var selected = sections ?? stored.Value!.Sections;
        var result = await service.RestoreAsSystemAsync(Path.Combine(service.Directory, stored.Value!.FileName),
            new RestoreRequest(selected, Enum.GetValues<BackupSection>().ToDictionary(s => s, _ => strategy)), ct);
        if (!result.Succeeded)
        {
            await output.WriteLineAsync($"Restore failed: {result.Message ?? result.Problem.ToString()}");
            return 1;
        }

        await output.WriteLineAsync($"Restore finished. Backup of the previous state: {result.Value!.SafetyBackup}");
        foreach (var (section, count) in result.Value.Counts)
        {
            await output.WriteLineAsync($"  {section}: {count} record(s) restored");
        }

        return 0;
    }

    private static Dictionary<string, string?> Parse(List<string> args, out List<string> positional)
    {
        var options = new Dictionary<string, string?>();
        positional = [];
        string[] flags = ["without-secrets", "prefer-backup", "delete"];
        string[] values = ["sections", "output", "password-file"];
        for (var i = 0; i < args.Count; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(args[i]);
                continue;
            }

            var name = args[i][2..];
            if (flags.Contains(name))
            {
                options[name] = null;
            }
            else if (values.Contains(name) && i + 1 < args.Count)
            {
                options[name] = args[++i];
            }
            else
            {
                throw new ArgumentException($"Unknown or incomplete option {args[i]}.");
            }
        }

        return options;
    }
}
