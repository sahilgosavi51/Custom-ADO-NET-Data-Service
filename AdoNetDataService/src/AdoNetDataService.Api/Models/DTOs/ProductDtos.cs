using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Api.Models.DTOs;

public sealed class CreateProductRequest
{
    [Required]
    [StringLength(40, MinimumLength = 2)]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "SKU may contain only letters, numbers, hyphens, and underscores.")]
    public string Sku { get; set; } = string.Empty;

    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string Category { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(0.01, 9999999.99, ErrorMessage = "Price must be between 0.01 and 9,999,999.99.")]
    public decimal Price { get; set; }

    [Range(0, 1000000)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class UpdateProductRequest
{
    [Required]
    [StringLength(40, MinimumLength = 2)]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "SKU may contain only letters, numbers, hyphens, and underscores.")]
    public string Sku { get; set; } = string.Empty;

    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string Category { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(0.01, 9999999.99, ErrorMessage = "Price must be between 0.01 and 9,999,999.99.")]
    public decimal Price { get; set; }

    [Range(0, 1000000)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class ProductQueryParameters
{
    [StringLength(80)]
    public string? Category { get; set; }

    public bool? OnlyActive { get; set; }

    [Range(1, 10000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
    public DateTime RetrievedAtUtc { get; init; }
}
