namespace AdoNetDataService.Api.Models.DTOs;

public sealed class CatalogSummaryReportDto
{
    public OverallMetricsDto OverallMetrics { get; init; } = new();
    public IReadOnlyList<CategoryBreakdownDto> CategoryBreakdown { get; init; } = Array.Empty<CategoryBreakdownDto>();
    public IReadOnlyList<TopSellingProductDto> TopSellingProducts { get; init; } = Array.Empty<TopSellingProductDto>();
    public DateTime GeneratedAtUtc { get; init; }
}

public sealed class OverallMetricsDto
{
    public int TotalProducts { get; init; }
    public int ActiveProducts { get; init; }
    public int OutOfStockProducts { get; init; }
    public decimal TotalInventoryValuation { get; init; }
    public int TotalOrders { get; init; }
    public int ConfirmedOrders { get; init; }
    public int CancelledOrders { get; init; }
    public decimal ConfirmedRevenue { get; init; }
}

public sealed class CategoryBreakdownDto
{
    public string Category { get; init; } = string.Empty;
    public int ProductCount { get; init; }
    public int ActiveCount { get; init; }
    public int TotalStockUnits { get; init; }
    public decimal AveragePrice { get; init; }
    public decimal InventoryValuation { get; init; }
}

public sealed class TopSellingProductDto
{
    public int ProductId { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public int UnitsSold { get; init; }
    public decimal Revenue { get; init; }
}
