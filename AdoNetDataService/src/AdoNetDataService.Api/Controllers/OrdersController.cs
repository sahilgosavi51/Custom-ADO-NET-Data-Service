using AdoNetDataService.Api.Configuration;
using AdoNetDataService.Api.Data;
using AdoNetDataService.Api.Models.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace AdoNetDataService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class OrdersController(
    ICommerceRepository repository,
    IOutputCacheStore outputCacheStore) : ControllerBase
{
    /// <summary>
    /// Retrieves an order and its line items using connected ADO.NET multi-result-set reading.
    /// Cached on GET via Output Caching with configurable expiration.
    /// </summary>
    [HttpGet("{id:int}")]
    [OutputCache(PolicyName = CachePolicies.OrderDetails)]
    [ProducesResponseType(typeof(OrderDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetOrderById(int id, CancellationToken cancellationToken)
    {
        var order = await repository.GetOrderByIdAsync(id, cancellationToken);
        if (order is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Order Not Found",
                Detail = $"Order with ID {id} was not found.",
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(order);
    }

    /// <summary>
    /// Places a new order inside an atomic SQL transaction modifying Products, Orders, and OrderItems.
    /// Rolls back all changes if any product is missing, inactive, or lacks sufficient stock.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(OrderDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailsDto>> PlaceOrder(
        [FromBody] PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var createdOrder = await repository.PlaceOrderAsync(request, cancellationToken);
        await EvictAllCommerceCachesAsync();

        return CreatedAtAction(nameof(GetOrderById), new { id = createdOrder.Id }, createdOrder);
    }

    /// <summary>
    /// Cancels an order and restores product stock inside an atomic SQL transaction.
    /// </summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(typeof(OrderDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailsDto>> CancelOrder(int id, CancellationToken cancellationToken)
    {
        var cancelledOrder = await repository.CancelOrderAsync(id, cancellationToken);
        await EvictAllCommerceCachesAsync();

        return Ok(cancelledOrder);
    }

    private async Task EvictAllCommerceCachesAsync()
    {
        await outputCacheStore.EvictByTagAsync(CacheTags.Products, CancellationToken.None);
        await outputCacheStore.EvictByTagAsync(CacheTags.Orders, CancellationToken.None);
        await outputCacheStore.EvictByTagAsync(CacheTags.Reports, CancellationToken.None);
    }
}
