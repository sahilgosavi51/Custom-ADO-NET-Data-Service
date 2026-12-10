# Custom ADO.NET Data Service with Output Caching & Web API Endpoints

An ASP.NET Core 8 Web API solution demonstrating both **connected** (`SqlConnection`, `SqlCommand`, `SqlDataReader`, `SqlTransaction`) and **disconnected** (`SqlDataAdapter`, `DataSet`, `DataTable`) ADO.NET models, atomic multi-table transactions, and **Output Caching** on `GET` endpoints with configurable expiration and tag-based invalidation.

---

## Project Structure

```text
AdoNetDataService/
├── AdoNetDataService.sln
├── README.md
├── database/
│   └── 01_SchemaAndSeed.sql
└── src/
    └── AdoNetDataService.Api/
        ├── AdoNetDataService.Api.csproj
        ├── AdoNetDataService.Api.http
        ├── appsettings.json
        ├── appsettings.Development.json
        ├── Program.cs
        ├── Configuration/
        │   ├── CachePolicies.cs
        │   ├── DatabaseOptions.cs
        │   └── OutputCacheSettings.cs
        ├── Controllers/
        │   ├── OrdersController.cs
        │   ├── ProductsController.cs
        │   └── ReportsController.cs
        ├── Data/
        │   ├── CommerceRepository.cs
        │   └── ICommerceRepository.cs
        ├── Exceptions/
        │   └── DomainExceptions.cs
        ├── Middleware/
        │   └── GlobalExceptionHandler.cs
        └── Models/
            ├── Order.cs
            ├── OrderItem.cs
            ├── Product.cs
            └── DTOs/
                ├── OrderDtos.cs
                ├── ProductDtos.cs
                └── ReportDtos.cs
```

---

## Assignment Requirements Mapping

| Requirement | Implementation |
| --- | --- |
| **Connected CRUD with `SqlConnection` & `SqlCommand` + parameterized queries** | `CommerceRepository`: `CreateProductAsync`, `GetProductByIdAsync`, `UpdateProductAsync`, `DeleteProductAsync`, `GetOrderByIdAsync`. Uses typed `SqlParameter` definitions (`SqlDbType`, explicit `Size`/`Precision`/`Scale`) with zero string concatenation. |
| **Disconnected data retrieval with `SqlDataAdapter` & `DataSet` for read-heavy endpoints** | `CommerceRepository`: `GetProductsCatalogDisconnected` (`GET /api/products`) and `GetCatalogSummaryDisconnected` (`GET /api/reports/catalog-summary`). Uses `SqlDataAdapter.Fill(DataSet)` with `TableMappings` and shapes `DataTable` rows into typed JSON DTOs. |
| **Transaction handling modifying multiple tables with atomic commit/rollback** | `CommerceRepository`: `PlaceOrderAsync` (`POST /api/orders`) atomically updates `dbo.Products` stock (`UPDLOCK, ROWLOCK`), inserts `dbo.Orders`, and inserts `dbo.OrderItems`. `CancelOrderAsync` (`POST /api/orders/{id}/cancel`) atomically cancels `dbo.Orders` and restores `dbo.Products` stock. Any error triggers `SqlTransaction.RollbackAsync`. |
| **At least 3 REST endpoints returning JSON** | Exposes 9 REST endpoints across `ProductsController`, `OrdersController`, and `ReportsController`. |
| **Caching on GET endpoints with configurable expiration** | Configured in `appsettings.json` (`OutputCache` section), bound & validated via `OutputCacheSettings`, applied to `GET` endpoints via `[OutputCache(PolicyName = ...)]`, and automatically evicted via `IOutputCacheStore.EvictByTagAsync` on writes. |

---

## API Endpoints

| Method | Route | ADO.NET Model | Output Cache Policy |
| --- | --- | --- | --- |
| `GET` | `/api/products` | Disconnected (`SqlDataAdapter` + `DataSet`) | `CatalogPolicy` (default 60s / Dev 30s, varies by `category`, `onlyActive`, `page`, `pageSize`) |
| `GET` | `/api/products/{id}` | Connected (`SqlCommand` + `SqlDataReader`) | `ProductDetailsPolicy` (default 120s / Dev 60s) |
| `POST` | `/api/products` | Connected (`SqlCommand`) | Evicts `products` & `reports` tags |
| `PUT` | `/api/products/{id}` | Connected (`SqlCommand`) | Evicts `products` & `reports` tags |
| `DELETE` | `/api/products/{id}` | Connected (`SqlCommand`) | Evicts `products` & `reports` tags |
| `GET` | `/api/orders/{id}` | Connected (`SqlDataReader.NextResultAsync`) | `OrderDetailsPolicy` (default 60s / Dev 30s) |
| `POST` | `/api/orders` | Transactional (`SqlTransaction` across 3 tables) | Evicts `products`, `orders`, `reports` tags |
| `POST` | `/api/orders/{id}/cancel` | Transactional (`SqlTransaction` across 2 tables) | Evicts `products`, `orders`, `reports` tags |
| `GET` | `/api/reports/catalog-summary` | Disconnected (`SqlDataAdapter` + 3-table `DataSet`) | `SummaryReportPolicy` (default 300s / Dev 120s) |

---

## Prerequisites & Setup

1. **.NET 8 SDK** (8.0+)
2. **SQL Server** (SQL Server LocalDB on Windows, SQL Server Developer/Express, or SQL Server in Docker)

### 1. Create and Seed the Database

Run `database/01_SchemaAndSeed.sql` using SQL Server Management Studio (SSMS), Azure Data Studio, or `sqlcmd`:

```bash
sqlcmd -S localhost -E -C -i database/01_SchemaAndSeed.sql
```

### 2. Configure the Connection String

Update `ConnectionStrings:DefaultConnection` in `src/AdoNetDataService.Api/appsettings.Development.json` (or `appsettings.json`) to match your SQL Server instance:

- **Windows LocalDB (default in `appsettings.Development.json`)**:
  `Server=(localdb)\\MSSQLLocalDB;Database=AdoNetCommerceDb;Trusted_Connection=True;TrustServerCertificate=True;`
- **SQL Server with SQL Authentication (e.g., Docker on macOS/Linux)**:
  `Server=localhost,1433;Database=AdoNetCommerceDb;User Id=sa;Password=YourStrongPassword!;TrustServerCertificate=True;`

### 3. Build and Run

```bash
cd src/AdoNetDataService.Api
dotnet restore
dotnet build
dotnet run
```

Open Swagger UI in Development at `http://localhost:5280/swagger` (or use `src/AdoNetDataService.Api/AdoNetDataService.Api.http`).

---

## Verifying Key Features

### Output Caching Expiration & Invalidation
1. Call `GET /api/reports/catalog-summary` twice within the configured expiration window (`OutputCache:SummaryReportExpirationSeconds`).
   - Observe `generatedAtUtc` in the JSON body stays identical and the HTTP response includes an `Age` header, confirming the response was served from ASP.NET Core Output Cache without executing SQL.
2. Call `POST /api/orders` or `POST /api/products`.
   - Write endpoints call `IOutputCacheStore.EvictByTagAsync(...)`, immediately invalidating affected `GET` caches.
3. Call `GET /api/reports/catalog-summary` again — `generatedAtUtc` updates with fresh database totals.

### Atomic Transaction Rollback
Send `POST /api/orders` with one valid in-stock product (`productId: 1, quantity: 1`) and one out-of-stock product (`productId: 7, quantity: 5`, seeded with `StockQuantity = 0`):
- The API returns `409 Conflict` (`Insufficient stock for product ...`).
- `dbo.Products` stock for `productId: 1` remains unchanged and no partial row exists in `dbo.Orders` or `dbo.OrderItems`.
