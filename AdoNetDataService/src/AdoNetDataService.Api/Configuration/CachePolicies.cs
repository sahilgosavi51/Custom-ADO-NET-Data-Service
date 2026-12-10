namespace AdoNetDataService.Api.Configuration;

public static class CachePolicies
{
    public const string Catalog = "CatalogPolicy";
    public const string ProductDetails = "ProductDetailsPolicy";
    public const string OrderDetails = "OrderDetailsPolicy";
    public const string SummaryReport = "SummaryReportPolicy";
}

public static class CacheTags
{
    public const string Products = "products";
    public const string Orders = "orders";
    public const string Reports = "reports";
}
