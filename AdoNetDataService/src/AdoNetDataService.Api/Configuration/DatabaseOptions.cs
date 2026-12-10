using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Api.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    [Required(AllowEmptyStrings = false, ErrorMessage = "ConnectionStrings:DefaultConnection must be configured.")]
    public string ConnectionString { get; set; } = string.Empty;

    [Range(1, 300)]
    public int CommandTimeoutSeconds { get; set; } = 30;
}
