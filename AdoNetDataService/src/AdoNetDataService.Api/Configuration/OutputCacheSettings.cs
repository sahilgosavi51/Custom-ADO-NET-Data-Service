using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Api.Configuration;

public sealed class OutputCacheSettings
{
    public const string SectionName = "OutputCache";

    [Range(1, 86400)]
    public int DefaultExpirationSeconds { get; set; } = 60;

    [Range(1, 86400)]
    public int CatalogExpirationSeconds { get; set; } = 60;

    [Range(1, 86400)]
    public int ProductDetailsExpirationSeconds { get; set; } = 120;

    [Range(1, 86400)]
    public int OrderDetailsExpirationSeconds { get; set; } = 60;

    [Range(1, 86400)]
    public int SummaryReportExpirationSeconds { get; set; } = 300;
}
