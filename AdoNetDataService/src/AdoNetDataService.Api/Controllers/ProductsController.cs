using AdoNetDataService.Api.Configuration;
using AdoNetDataService.Api.Data;
using AdoNetDataService.Api.Models;
using AdoNetDataService.Api.Models.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace AdoNetDataService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class ProductsController(
    ICommerceRepository repository,
    IOutputCacheStore outputCacheStore) : ControllerBase
{
    /// <summary>
    /// Retrieves a paginated, filterable product catalog using the disconnected ADO.NET model (SqlDataAdapter + DataSet).
    /// Cached on GET via Output Caching with configurable expiration.
    /// </summary>
    [HttpGet]
    [OutputCache(PolicyName = CachePolicies.Catalog)]
    [ProducesResponseType(typeof(PagedResult<Product>), StatusCodes.Status200OK)]
    public ActionResult<PagedResult<Product>> GetProducts([FromQuery] ProductQueryParameters query)
    {
        var result = repository.GetProductsCatalogDisconnected(query);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a single product by ID using connected ADO.NET (SqlConnection + SqlCommand + SqlDataReader).
    /// Cached on GET via Output Caching with configurable expiration.
    /// </summary>
    [HttpGet("{id:int}")]
    [OutputCache(PolicyName = CachePolicies.ProductDetails)]
    [ProducesResponseType(typeof(Product), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Product>> GetProductById(int id, CancellationToken cancellationToken)
    {
        var product = await repository.GetProductByIdAsync(id, cancellationToken);
        if (product is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Product Not Found",
                Detail = $"Product with ID {id} was not found.",
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(product);
    }

    /// <summary>
    /// Creates a new product using a parameterized connected SqlCommand and invalidates product/report caches.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(Product), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Product>> CreateProduct(
        [FromBody] CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await repository.CreateProductAsync(request, cancellationToken);
        await EvictProductAndReportCachesAsync();

        return CreatedAtAction(nameof(GetProductById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates an existing product using a parameterized connected SqlCommand and invalidates product/report caches.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(Product), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Product>> UpdateProduct(
        int id,
        [FromBody] UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await repository.UpdateProductAsync(id, request, cancellationToken);
        if (updated is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Product Not Found",
                Detail = $"Product with ID {id} was not found.",
                Instance = HttpContext.Request.Path
            });
        }

        await EvictProductAndReportCachesAsync();
        return Ok(updated);
    }

    /// <summary>
    /// Deletes an unreferenced product using a parameterized connected SqlCommand and invalidates product/report caches.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteProduct(int id, CancellationToken cancellationToken)
    {
        var deleted = await repository.DeleteProductAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Product Not Found",
                Detail = $"Product with ID {id} was not found.",
                Instance = HttpContext.Request.Path
            });
        }

        await EvictProductAndReportCachesAsync();
        return NoContent();
    }

    private async Task EvictProductAndReportCachesAsync()
    {
        await outputCacheStore.EvictByTagAsync(CacheTags.Products, CancellationToken.None);
        await outputCacheStore.EvictByTagAsync(CacheTags.Reports, CancellationToken.None);
    }
}
