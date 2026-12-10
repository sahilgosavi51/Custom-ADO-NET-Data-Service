using AdoNetDataService.Api.Models;
using AdoNetDataService.Api.Models.DTOs;

namespace AdoNetDataService.Api.Data;

public interface ICommerceRepository
{
    // Connected ADO.NET CRUD operations (SqlConnection + SqlCommand + parameterized queries)
    Task<Product> CreateProductAsync(CreateProductRequest request, CancellationToken cancellationToken = default);
    Task<Product?> GetProductByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Product?> UpdateProductAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken = default);

    // Disconnected ADO.NET retrieval (SqlDataAdapter + DataSet) for read-heavy endpoints
    PagedResult<Product> GetProductsCatalogDisconnected(ProductQueryParameters query);
    CatalogSummaryReportDto GetCatalogSummaryDisconnected();

    // Multi-table transactional operations (SqlTransaction with atomic commit & rollback)
    Task<OrderDetailsDto> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken cancellationToken = default);
    Task<OrderDetailsDto> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default);
    Task<OrderDetailsDto?> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default);
}
