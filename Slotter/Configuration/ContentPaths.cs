namespace Slotter.Configuration;

/// <summary>Paths of files that settings name (legal documents, branding images).</summary>
public static class ContentPaths
{
    /// <summary>Absolute path of a configured file: relative paths are relative to the content root (without host: the working directory).</summary>
    public static string Resolve(IHostEnvironment? environment, string path) =>
        Path.IsPathRooted(path) ? path : Path.Combine(environment?.ContentRootPath ?? Directory.GetCurrentDirectory(), path);
}
