using AdoNetDataService.Api.Configuration;
using AdoNetDataService.Api.Data;
using AdoNetDataService.Api.Middleware;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<DatabaseOptions>()
    .BindConfiguration(DatabaseOptions.SectionName)
    .PostConfigure<IConfiguration>((options, configuration) =>
    {
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }
    })
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<OutputCacheSettings>()
    .BindConfiguration(OutputCacheSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

var cacheSettings = builder.Configuration
    .GetSection(OutputCacheSettings.SectionName)
    .Get<OutputCacheSettings>() ?? new OutputCacheSettings();

builder.Services.AddOutputCache(options =>
{
    options.DefaultExpirationTimeSpan = TimeSpan.FromSeconds(cacheSettings.DefaultExpirationSeconds);

    options.AddPolicy(CachePolicies.Catalog, policy =>
        policy.Cache()
              .Expire(TimeSpan.FromSeconds(cacheSettings.CatalogExpirationSeconds))
              .SetVaryByQuery("category", "onlyActive", "page", "pageSize")
              .Tag(CacheTags.Products));

    options.AddPolicy(CachePolicies.ProductDetails, policy =>
        policy.Cache()
              .Expire(TimeSpan.FromSeconds(cacheSettings.ProductDetailsExpirationSeconds))
              .SetVaryByQuery(Array.Empty<string>())
              .Tag(CacheTags.Products));

    options.AddPolicy(CachePolicies.OrderDetails, policy =>
        policy.Cache()
              .Expire(TimeSpan.FromSeconds(cacheSettings.OrderDetailsExpirationSeconds))
              .SetVaryByQuery(Array.Empty<string>())
              .Tag(CacheTags.Orders));

    options.AddPolicy(CachePolicies.SummaryReport, policy =>
        policy.Cache()
              .Expire(TimeSpan.FromSeconds(cacheSettings.SummaryReportExpirationSeconds))
              .SetVaryByQuery(Array.Empty<string>())
              .Tag(CacheTags.Products, CacheTags.Orders, CacheTags.Reports));
});

builder.Services.AddScoped<ICommerceRepository, CommerceRepository>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Custom ADO.NET Data Service API",
        Version = "v1",
        Description = "ASP.NET Core Web API demonstrating connected CRUD, disconnected DataSet reads, atomic multi-table SQL transactions, and Output Caching."
    });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseOutputCache();

app.MapControllers();

app.Run();
