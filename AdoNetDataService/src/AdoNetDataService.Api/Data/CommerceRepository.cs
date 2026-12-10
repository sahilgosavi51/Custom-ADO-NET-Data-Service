using System.Data;
using AdoNetDataService.Api.Configuration;
using AdoNetDataService.Api.Exceptions;
using AdoNetDataService.Api.Models;
using AdoNetDataService.Api.Models.DTOs;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace AdoNetDataService.Api.Data;

public sealed class CommerceRepository(
    IOptions<DatabaseOptions> databaseOptions,
    ILogger<CommerceRepository> logger) : ICommerceRepository
{
    private readonly DatabaseOptions _dbOptions = databaseOptions.Value;

    public async Task<Product> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.Products (Sku, Name, Category, Description, Price, StockQuantity, IsActive)
            OUTPUT
                INSERTED.Id,
                INSERTED.Sku,
                INSERTED.Name,
                INSERTED.Category,
                INSERTED.Description,
                INSERTED.Price,
                INSERTED.StockQuantity,
                INSERTED.IsActive,
                INSERTED.CreatedAtUtc,
                INSERTED.UpdatedAtUtc
            VALUES (@Sku, @Name, @Category, @Description, @Price, @StockQuantity, @IsActive);
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = CreateCommand(connection, sql);
        AddProductWriteParameters(
            command,
            request.Sku,
            request.Name,
            request.Category,
            request.Description,
            request.Price,
            request.StockQuantity,
            request.IsActive);

        try
        {
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("Product insert did not return the created row.");
            }

            return MapProductFromReader(reader);
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            throw new DuplicateResourceException($"A product with SKU '{request.Sku.Trim()}' already exists.");
        }
    }

    public async Task<Product?> GetProductByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                Id, Sku, Name, Category, Description, Price, StockQuantity, IsActive, CreatedAtUtc, UpdatedAtUtc
            FROM dbo.Products
            WHERE Id = @Id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = CreateCommand(connection, sql);
        AddParameter(command, "@Id", SqlDbType.Int, id);

        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? MapProductFromReader(reader)
            : null;
    }

    public async Task<Product?> UpdateProductAsync(
        int id,
        UpdateProductRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Products
            SET
                Sku = @Sku,
                Name = @Name,
                Category = @Category,
                Description = @Description,
                Price = @Price,
                StockQuantity = @StockQuantity,
                IsActive = @IsActive,
                UpdatedAtUtc = SYSUTCDATETIME()
            OUTPUT
                INSERTED.Id,
                INSERTED.Sku,
                INSERTED.Name,
                INSERTED.Category,
                INSERTED.Description,
                INSERTED.Price,
                INSERTED.StockQuantity,
                INSERTED.IsActive,
                INSERTED.CreatedAtUtc,
                INSERTED.UpdatedAtUtc
            WHERE Id = @Id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = CreateCommand(connection, sql);
        AddParameter(command, "@Id", SqlDbType.Int, id);
        AddProductWriteParameters(
            command,
            request.Sku,
            request.Name,
            request.Category,
            request.Description,
            request.Price,
            request.StockQuantity,
            request.IsActive);

        try
        {
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
            return await reader.ReadAsync(cancellationToken)
                ? MapProductFromReader(reader)
                : null;
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            throw new DuplicateResourceException($"A product with SKU '{request.Sku.Trim()}' already exists.");
        }
    }

    public async Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            DELETE FROM dbo.Products
            WHERE Id = @Id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = CreateCommand(connection, sql);
        AddParameter(command, "@Id", SqlDbType.Int, id);

        try
        {
            var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
            return rowsAffected > 0;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            throw new ResourceConflictException(
                $"Product {id} cannot be permanently deleted because it is referenced by existing orders. Set IsActive = false instead.");
        }
    }

    public PagedResult<Product> GetProductsCatalogDisconnected(ProductQueryParameters query)
    {
        const string sql = """
            SELECT
                Id, Sku, Name, Category, Description, Price, StockQuantity, IsActive, CreatedAtUtc, UpdatedAtUtc
            FROM dbo.Products
            WHERE (@Category IS NULL OR Category = @Category)
              AND (@OnlyActive IS NULL OR IsActive = @OnlyActive)
            ORDER BY Id ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*) AS TotalCount
            FROM dbo.Products
            WHERE (@Category IS NULL OR Category = @Category)
              AND (@OnlyActive IS NULL OR IsActive = @OnlyActive);
            """;

        var normalizedCategory = string.IsNullOrWhiteSpace(query.Category) ? null : query.Category.Trim();
        var offset = (query.Page - 1) * query.PageSize;

        using var connection = CreateConnection();
        using var command = CreateCommand(connection, sql);
        AddParameter(command, "@Category", SqlDbType.NVarChar, normalizedCategory, size: 80);
        AddParameter(command, "@OnlyActive", SqlDbType.Bit, query.OnlyActive);
        AddParameter(command, "@Offset", SqlDbType.Int, offset);
        AddParameter(command, "@PageSize", SqlDbType.Int, query.PageSize);

        using var adapter = new SqlDataAdapter(command);
        adapter.TableMappings.Add("Table", "Products");
        adapter.TableMappings.Add("Table1", "Metadata");

        var dataSet = new DataSet("ProductCatalog");
        // SqlDataAdapter.Fill opens and closes the connection automatically for disconnected reads.
        adapter.Fill(dataSet);

        var productsTable = dataSet.Tables["Products"];
        var metadataTable = dataSet.Tables["Metadata"];

        var items = new List<Product>(productsTable?.Rows.Count ?? 0);
        if (productsTable is not null)
        {
            foreach (DataRow row in productsTable.Rows)
            {
                items.Add(MapProductFromRow(row));
            }
        }

        var totalCount = metadataTable is { Rows.Count: > 0 }
            ? Convert.ToInt32(metadataTable.Rows[0]["TotalCount"])
            : 0;

        return new PagedResult<Product>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            RetrievedAtUtc = DateTime.UtcNow
        };
    }

    public CatalogSummaryReportDto GetCatalogSummaryDisconnected()
    {
        const string sql = """
            SELECT
                COUNT(*) AS TotalProducts,
                COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS ActiveProducts,
                COALESCE(SUM(CASE WHEN IsActive = 1 AND StockQuantity = 0 THEN 1 ELSE 0 END), 0) AS OutOfStockProducts,
                COALESCE(SUM(Price * CAST(StockQuantity AS DECIMAL(18, 2))), 0.00) AS TotalInventoryValuation,
                (SELECT COUNT(*) FROM dbo.Orders) AS TotalOrders,
                (SELECT COUNT(*) FROM dbo.Orders WHERE Status = N'Confirmed') AS ConfirmedOrders,
                (SELECT COUNT(*) FROM dbo.Orders WHERE Status = N'Cancelled') AS CancelledOrders,
                (SELECT COALESCE(SUM(TotalAmount), 0.00) FROM dbo.Orders WHERE Status = N'Confirmed') AS ConfirmedRevenue
            FROM dbo.Products;

            SELECT
                Category,
                COUNT(*) AS ProductCount,
                COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS ActiveCount,
                COALESCE(SUM(StockQuantity), 0) AS TotalStockUnits,
                CONVERT(DECIMAL(18, 2), COALESCE(AVG(Price), 0.00)) AS AveragePrice,
                COALESCE(SUM(Price * CAST(StockQuantity AS DECIMAL(18, 2))), 0.00) AS InventoryValuation
            FROM dbo.Products
            GROUP BY Category
            ORDER BY InventoryValuation DESC, Category ASC;

            SELECT TOP (5)
                p.Id AS ProductId,
                p.Sku,
                p.Name,
                p.Category,
                COALESCE(SUM(oi.Quantity), 0) AS UnitsSold,
                COALESCE(SUM(oi.LineTotal), 0.00) AS Revenue
            FROM dbo.OrderItems oi
            INNER JOIN dbo.Orders o ON o.Id = oi.OrderId
            INNER JOIN dbo.Products p ON p.Id = oi.ProductId
            WHERE o.Status = N'Confirmed'
            GROUP BY p.Id, p.Sku, p.Name, p.Category
            ORDER BY UnitsSold DESC, Revenue DESC, p.Id ASC;
            """;

        using var connection = CreateConnection();
        using var command = CreateCommand(connection, sql);
        using var adapter = new SqlDataAdapter(command);

        adapter.TableMappings.Add("Table", "OverallMetrics");
        adapter.TableMappings.Add("Table1", "CategoryBreakdown");
        adapter.TableMappings.Add("Table2", "TopSellingProducts");

        var dataSet = new DataSet("CatalogSummary");
        adapter.Fill(dataSet);

        var overallTable = dataSet.Tables["OverallMetrics"];
        var overallRow = overallTable is { Rows.Count: > 0 } ? overallTable.Rows[0] : null;
        var overall = overallRow is null
            ? new OverallMetricsDto()
            : new OverallMetricsDto
            {
                TotalProducts = Convert.ToInt32(overallRow["TotalProducts"]),
                ActiveProducts = Convert.ToInt32(overallRow["ActiveProducts"]),
                OutOfStockProducts = Convert.ToInt32(overallRow["OutOfStockProducts"]),
                TotalInventoryValuation = Convert.ToDecimal(overallRow["TotalInventoryValuation"]),
                TotalOrders = Convert.ToInt32(overallRow["TotalOrders"]),
                ConfirmedOrders = Convert.ToInt32(overallRow["ConfirmedOrders"]),
                CancelledOrders = Convert.ToInt32(overallRow["CancelledOrders"]),
                ConfirmedRevenue = Convert.ToDecimal(overallRow["ConfirmedRevenue"])
            };

        var categories = new List<CategoryBreakdownDto>();
        var categoryTable = dataSet.Tables["CategoryBreakdown"];
        if (categoryTable is not null)
        {
            foreach (DataRow row in categoryTable.Rows)
            {
                categories.Add(new CategoryBreakdownDto
                {
                    Category = Convert.ToString(row["Category"]) ?? string.Empty,
                    ProductCount = Convert.ToInt32(row["ProductCount"]),
                    ActiveCount = Convert.ToInt32(row["ActiveCount"]),
                    TotalStockUnits = Convert.ToInt32(row["TotalStockUnits"]),
                    AveragePrice = Convert.ToDecimal(row["AveragePrice"]),
                    InventoryValuation = Convert.ToDecimal(row["InventoryValuation"])
                });
            }
        }

        var topSelling = new List<TopSellingProductDto>();
        var topSellingTable = dataSet.Tables["TopSellingProducts"];
        if (topSellingTable is not null)
        {
            foreach (DataRow row in topSellingTable.Rows)
            {
                topSelling.Add(new TopSellingProductDto
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    Sku = Convert.ToString(row["Sku"]) ?? string.Empty,
                    Name = Convert.ToString(row["Name"]) ?? string.Empty,
                    Category = Convert.ToString(row["Category"]) ?? string.Empty,
                    UnitsSold = Convert.ToInt32(row["UnitsSold"]),
                    Revenue = Convert.ToDecimal(row["Revenue"])
                });
            }
        }

        return new CatalogSummaryReportDto
        {
            OverallMetrics = overall,
            CategoryBreakdown = categories,
            TopSellingProducts = topSelling,
            GeneratedAtUtc = DateTime.UtcNow
        };
    }

    public async Task<OrderDetailsDto> PlaceOrderAsync(
        PlaceOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        // Aggregate duplicate ProductIds and sort ascending to acquire row locks in deterministic order (prevents deadlocks).
        var requestedLines = request.Items
            .GroupBy(i => i.ProductId)
            .OrderBy(g => g.Key)
            .Select(g => (ProductId: g.Key, Quantity: g.Sum(x => x.Quantity)))
            .ToList();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            var reservedItems = new List<(int ProductId, string Sku, string ProductName, int Quantity, decimal UnitPrice)>(
                requestedLines.Count);

            foreach (var (productId, quantity) in requestedLines)
            {
                var reserved = await ReserveProductStockAsync(
                    connection,
                    transaction,
                    productId,
                    quantity,
                    cancellationToken);

                reservedItems.Add((productId, reserved.Sku, reserved.Name, quantity, reserved.Price));
            }

            var totalAmount = reservedItems.Sum(i => i.UnitPrice * i.Quantity);
            var orderNumber = $"ORD-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

            var (orderId, createdAtUtc) = await InsertOrderHeaderAsync(
                connection,
                transaction,
                orderNumber,
                request.CustomerName.Trim(),
                request.CustomerEmail.Trim(),
                totalAmount,
                cancellationToken);

            var lineDtos = new List<OrderItemDto>(reservedItems.Count);
            foreach (var item in reservedItems)
            {
                var (orderItemId, lineTotal) = await InsertOrderItemAsync(
                    connection,
                    transaction,
                    orderId,
                    item.ProductId,
                    item.Quantity,
                    item.UnitPrice,
                    cancellationToken);

                lineDtos.Add(new OrderItemDto
                {
                    Id = orderItemId,
                    ProductId = item.ProductId,
                    Sku = item.Sku,
                    ProductName = item.ProductName,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    LineTotal = lineTotal
                });
            }

            await transaction.CommitAsync(cancellationToken);

            return new OrderDetailsDto
            {
                Id = orderId,
                OrderNumber = orderNumber,
                CustomerName = request.CustomerName.Trim(),
                CustomerEmail = request.CustomerEmail.Trim(),
                Status = "Confirmed",
                TotalAmount = totalAmount,
                CreatedAtUtc = createdAtUtc,
                Items = lineDtos
            };
        }
        catch
        {
            await SafeRollbackAsync(transaction);
            throw;
        }
    }

    public async Task<OrderDetailsDto> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            const string cancelOrderSql = """
                UPDATE dbo.Orders WITH (UPDLOCK, ROWLOCK)
                SET Status = N'Cancelled'
                WHERE Id = @OrderId AND Status <> N'Cancelled';
                """;

            await using (var cancelCmd = CreateCommand(connection, cancelOrderSql, transaction))
            {
                AddParameter(cancelCmd, "@OrderId", SqlDbType.Int, orderId);
                var updated = await cancelCmd.ExecuteNonQueryAsync(cancellationToken);
                if (updated == 0)
                {
                    await ThrowOrderConflictOrNotFoundAsync(connection, transaction, orderId, cancellationToken);
                }
            }

            var itemsToRestore = await ReadOrderItemQuantitiesAsync(connection, transaction, orderId, cancellationToken);

            const string restoreStockSql = """
                UPDATE dbo.Products
                SET StockQuantity = StockQuantity + @Quantity,
                    UpdatedAtUtc = SYSUTCDATETIME()
                WHERE Id = @ProductId;
                """;

            foreach (var (productId, quantity) in itemsToRestore)
            {
                await using var restoreCmd = CreateCommand(connection, restoreStockSql, transaction);
                AddParameter(restoreCmd, "@ProductId", SqlDbType.Int, productId);
                AddParameter(restoreCmd, "@Quantity", SqlDbType.Int, quantity);
                await restoreCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            var updatedOrder = await GetOrderByIdInternalAsync(connection, transaction, orderId, cancellationToken)
                ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

            await transaction.CommitAsync(cancellationToken);
            return updatedOrder;
        }
        catch
        {
            await SafeRollbackAsync(transaction);
            throw;
        }
    }

    public async Task<OrderDetailsDto?> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await GetOrderByIdInternalAsync(connection, transaction: null, orderId, cancellationToken);
    }

    private async Task<(string Sku, string Name, decimal Price)> ReserveProductStockAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int productId,
        int quantity,
        CancellationToken cancellationToken)
    {
        const string decrementSql = """
            UPDATE dbo.Products WITH (UPDLOCK, ROWLOCK)
            SET
                StockQuantity = StockQuantity - @Quantity,
                UpdatedAtUtc = SYSUTCDATETIME()
            OUTPUT INSERTED.Sku, INSERTED.Name, INSERTED.Price
            WHERE Id = @ProductId
              AND IsActive = 1
              AND StockQuantity >= @Quantity;
            """;

        await using (var cmd = CreateCommand(connection, decrementSql, transaction))
        {
            AddParameter(cmd, "@ProductId", SqlDbType.Int, productId);
            AddParameter(cmd, "@Quantity", SqlDbType.Int, quantity);

            await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return (
                    reader.GetString(reader.GetOrdinal("Sku")),
                    reader.GetString(reader.GetOrdinal("Name")),
                    reader.GetDecimal(reader.GetOrdinal("Price")));
            }
        }

        // Stock reservation failed — inspect why so the client gets an accurate 404 or 409 error.
        const string diagnoseSql = """
            SELECT Name, IsActive, StockQuantity
            FROM dbo.Products
            WHERE Id = @ProductId;
            """;

        await using var diagnoseCmd = CreateCommand(connection, diagnoseSql, transaction);
        AddParameter(diagnoseCmd, "@ProductId", SqlDbType.Int, productId);

        await using var diagnoseReader = await diagnoseCmd.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        if (!await diagnoseReader.ReadAsync(cancellationToken))
        {
            throw new NotFoundException($"Product with ID {productId} was not found.");
        }

        var name = diagnoseReader.GetString(diagnoseReader.GetOrdinal("Name"));
        var isActive = diagnoseReader.GetBoolean(diagnoseReader.GetOrdinal("IsActive"));
        var available = diagnoseReader.GetInt32(diagnoseReader.GetOrdinal("StockQuantity"));

        if (!isActive)
        {
            throw new ResourceConflictException($"Product '{name}' (ID {productId}) is inactive and cannot be ordered.");
        }

        throw new InsufficientStockException(
            $"Insufficient stock for product '{name}' (ID {productId}). Available: {available}, requested: {quantity}.");
    }

    private async Task<(int OrderId, DateTime CreatedAtUtc)> InsertOrderHeaderAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string orderNumber,
        string customerName,
        string customerEmail,
        decimal totalAmount,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.Orders (OrderNumber, CustomerName, CustomerEmail, Status, TotalAmount)
            OUTPUT INSERTED.Id, INSERTED.CreatedAtUtc
            VALUES (@OrderNumber, @CustomerName, @CustomerEmail, N'Confirmed', @TotalAmount);
            """;

        await using var cmd = CreateCommand(connection, sql, transaction);
        AddParameter(cmd, "@OrderNumber", SqlDbType.NVarChar, orderNumber, size: 32);
        AddParameter(cmd, "@CustomerName", SqlDbType.NVarChar, customerName, size: 120);
        AddParameter(cmd, "@CustomerEmail", SqlDbType.NVarChar, customerEmail, size: 200);
        AddParameter(cmd, "@TotalAmount", SqlDbType.Decimal, totalAmount, precision: 18, scale: 2);

        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Order header insert did not return the generated Order ID.");
        }

        return (reader.GetInt32(0), DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc));
    }

    private async Task<(int OrderItemId, decimal LineTotal)> InsertOrderItemAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int orderId,
        int productId,
        int quantity,
        decimal unitPrice,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
            OUTPUT INSERTED.Id, INSERTED.LineTotal
            VALUES (@OrderId, @ProductId, @Quantity, @UnitPrice);
            """;

        await using var cmd = CreateCommand(connection, sql, transaction);
        AddParameter(cmd, "@OrderId", SqlDbType.Int, orderId);
        AddParameter(cmd, "@ProductId", SqlDbType.Int, productId);
        AddParameter(cmd, "@Quantity", SqlDbType.Int, quantity);
        AddParameter(cmd, "@UnitPrice", SqlDbType.Decimal, unitPrice, precision: 18, scale: 2);

        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Order item insert did not return the generated ID.");
        }

        return (reader.GetInt32(0), reader.GetDecimal(1));
    }

    private async Task<List<(int ProductId, int Quantity)>> ReadOrderItemQuantitiesAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int orderId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ProductId, Quantity
            FROM dbo.OrderItems
            WHERE OrderId = @OrderId
            ORDER BY ProductId ASC;
            """;

        var items = new List<(int ProductId, int Quantity)>();
        await using var cmd = CreateCommand(connection, sql, transaction);
        AddParameter(cmd, "@OrderId", SqlDbType.Int, orderId);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add((reader.GetInt32(0), reader.GetInt32(1)));
        }

        return items;
    }

    private async Task ThrowOrderConflictOrNotFoundAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int orderId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Status
            FROM dbo.Orders
            WHERE Id = @OrderId;
            """;

        await using var cmd = CreateCommand(connection, sql, transaction);
        AddParameter(cmd, "@OrderId", SqlDbType.Int, orderId);

        var statusObj = await cmd.ExecuteScalarAsync(cancellationToken);
        if (statusObj is null || statusObj == DBNull.Value)
        {
            throw new NotFoundException($"Order with ID {orderId} was not found.");
        }

        throw new ResourceConflictException($"Order {orderId} is already in status '{statusObj}'.");
    }

    private async Task<OrderDetailsDto?> GetOrderByIdInternalAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        int orderId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, OrderNumber, CustomerName, CustomerEmail, Status, TotalAmount, CreatedAtUtc
            FROM dbo.Orders
            WHERE Id = @OrderId;

            SELECT
                oi.Id,
                oi.ProductId,
                p.Sku,
                p.Name AS ProductName,
                oi.Quantity,
                oi.UnitPrice,
                oi.LineTotal
            FROM dbo.OrderItems oi
            INNER JOIN dbo.Products p ON p.Id = oi.ProductId
            WHERE oi.OrderId = @OrderId
            ORDER BY oi.Id ASC;
            """;

        await using var cmd = CreateCommand(connection, sql, transaction);
        AddParameter(cmd, "@OrderId", SqlDbType.Int, orderId);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var id = reader.GetInt32(reader.GetOrdinal("Id"));
        var orderNumber = reader.GetString(reader.GetOrdinal("OrderNumber"));
        var customerName = reader.GetString(reader.GetOrdinal("CustomerName"));
        var customerEmail = reader.GetString(reader.GetOrdinal("CustomerEmail"));
        var status = reader.GetString(reader.GetOrdinal("Status"));
        var totalAmount = reader.GetDecimal(reader.GetOrdinal("TotalAmount"));
        var createdAtUtc = DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")), DateTimeKind.Utc);

        var items = new List<OrderItemDto>();
        if (await reader.NextResultAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new OrderItemDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("Id")),
                    ProductId = reader.GetInt32(reader.GetOrdinal("ProductId")),
                    Sku = reader.GetString(reader.GetOrdinal("Sku")),
                    ProductName = reader.GetString(reader.GetOrdinal("ProductName")),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                    UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice")),
                    LineTotal = reader.GetDecimal(reader.GetOrdinal("LineTotal"))
                });
            }
        }

        return new OrderDetailsDto
        {
            Id = id,
            OrderNumber = orderNumber,
            CustomerName = customerName,
            CustomerEmail = customerEmail,
            Status = status,
            TotalAmount = totalAmount,
            CreatedAtUtc = createdAtUtc,
            Items = items
        };
    }

    private async Task SafeRollbackAsync(SqlTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to roll back SQL transaction.");
        }
    }

    private SqlConnection CreateConnection() => new(_dbOptions.ConnectionString);

    private SqlCommand CreateCommand(SqlConnection connection, string sql, SqlTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandType = CommandType.Text;
        command.CommandText = sql;
        command.CommandTimeout = _dbOptions.CommandTimeoutSeconds;
        if (transaction is not null)
        {
            command.Transaction = transaction;
        }

        return command;
    }

    private static void AddProductWriteParameters(
        SqlCommand command,
        string sku,
        string name,
        string category,
        string? description,
        decimal price,
        int stockQuantity,
        bool isActive)
    {
        var normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        AddParameter(command, "@Sku", SqlDbType.NVarChar, sku.Trim(), size: 40);
        AddParameter(command, "@Name", SqlDbType.NVarChar, name.Trim(), size: 150);
        AddParameter(command, "@Category", SqlDbType.NVarChar, category.Trim(), size: 80);
        AddParameter(command, "@Description", SqlDbType.NVarChar, normalizedDescription, size: 500);
        AddParameter(command, "@Price", SqlDbType.Decimal, price, precision: 18, scale: 2);
        AddParameter(command, "@StockQuantity", SqlDbType.Int, stockQuantity);
        AddParameter(command, "@IsActive", SqlDbType.Bit, isActive);
    }

    private static void AddParameter(
        SqlCommand command,
        string name,
        SqlDbType dbType,
        object? value,
        int? size = null,
        byte? precision = null,
        byte? scale = null)
    {
        var parameter = size.HasValue
            ? new SqlParameter(name, dbType, size.Value)
            : new SqlParameter(name, dbType);

        if (precision.HasValue)
        {
            parameter.Precision = precision.Value;
        }

        if (scale.HasValue)
        {
            parameter.Scale = scale.Value;
        }

        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static Product MapProductFromReader(SqlDataReader reader)
    {
        var descriptionOrdinal = reader.GetOrdinal("Description");

        return new Product
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            Sku = reader.GetString(reader.GetOrdinal("Sku")),
            Name = reader.GetString(reader.GetOrdinal("Name")),
            Category = reader.GetString(reader.GetOrdinal("Category")),
            Description = reader.IsDBNull(descriptionOrdinal) ? null : reader.GetString(descriptionOrdinal),
            Price = reader.GetDecimal(reader.GetOrdinal("Price")),
            StockQuantity = reader.GetInt32(reader.GetOrdinal("StockQuantity")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            CreatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")), DateTimeKind.Utc),
            UpdatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("UpdatedAtUtc")), DateTimeKind.Utc)
        };
    }

    private static Product MapProductFromRow(DataRow row)
    {
        return new Product
        {
            Id = Convert.ToInt32(row["Id"]),
            Sku = Convert.ToString(row["Sku"]) ?? string.Empty,
            Name = Convert.ToString(row["Name"]) ?? string.Empty,
            Category = Convert.ToString(row["Category"]) ?? string.Empty,
            Description = row.IsNull("Description") ? null : Convert.ToString(row["Description"]),
            Price = Convert.ToDecimal(row["Price"]),
            StockQuantity = Convert.ToInt32(row["StockQuantity"]),
            IsActive = Convert.ToBoolean(row["IsActive"]),
            CreatedAtUtc = DateTime.SpecifyKind(Convert.ToDateTime(row["CreatedAtUtc"]), DateTimeKind.Utc),
            UpdatedAtUtc = DateTime.SpecifyKind(Convert.ToDateTime(row["UpdatedAtUtc"]), DateTimeKind.Utc)
        };
    }
}
