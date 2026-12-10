using AdoNetDataService.Api.Configuration;
using AdoNetDataService.Api.Data;
using AdoNetDataService.Api.Models.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace AdoNetDataService.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class ReportsController(ICommerceRepository repository) : ControllerBase
{
    /// <summary>
    /// Read-heavy analytics endpoint powered by disconnected ADO.NET (SqlDataAdapter + multi-table DataSet)
    /// and protected with Output Caching with configurable expiration.
    /// </summary>
    [HttpGet("catalog-summary")]
    [OutputCache(PolicyName = CachePolicies.SummaryReport)]
    [ProducesResponseType(typeof(CatalogSummaryReportDto), StatusCodes.Status200OK)]
    public ActionResult<CatalogSummaryReportDto> GetCatalogSummary()
    {
        var summary = repository.GetCatalogSummaryDisconnected();
        return Ok(summary);
    }
}
