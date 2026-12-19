using System.ComponentModel.DataAnnotations;

namespace Slotter.Backups;

/// <summary>The "Backups" configuration section: settings of the server. Schedule and retention are set on the backups page.</summary>
public sealed class BackupOptions
{
    public const string SectionName = "Backups";

    /// <summary>Directory of stored backups; relative paths are relative to the application directory.</summary>
    [Required(AllowEmptyStrings = false, ErrorMessage = "Backups:Directory is required.")]
    public string Directory { get; set; } = "Data/backups";

    /// <summary>Largest file accepted for upload.</summary>
    [Range(1, 1_048_576, ErrorMessage = "Backups:MaxUploadMegabytes must be between 1 and 1048576.")]
    public int MaxUploadMegabytes { get; set; } = 1024;
}
