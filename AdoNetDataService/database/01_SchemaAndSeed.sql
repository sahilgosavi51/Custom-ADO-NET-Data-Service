/*
  ADO.NET Custom Data Service - SQL Server Schema & Seed Script
  Idempotent script: safe to execute multiple times in SSMS, Azure Data Studio, or sqlcmd.
*/

IF DB_ID(N'AdoNetCommerceDb') IS NULL
BEGIN
    CREATE DATABASE AdoNetCommerceDb;
END;
GO

USE AdoNetCommerceDb;
GO

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products
    (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
        Sku           NVARCHAR(40)      NOT NULL,
        Name          NVARCHAR(150)     NOT NULL,
        Category      NVARCHAR(80)      NOT NULL,
        Description   NVARCHAR(500)     NULL,
        Price         DECIMAL(18, 2)    NOT NULL,
        StockQuantity INT               NOT NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
        CreatedAtUtc  DATETIME2(3)      NOT NULL CONSTRAINT DF_Products_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        UpdatedAtUtc  DATETIME2(3)      NOT NULL CONSTRAINT DF_Products_UpdatedAtUtc DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT UQ_Products_Sku UNIQUE (Sku),
        CONSTRAINT CK_Products_Price CHECK (Price >= 0),
        CONSTRAINT CK_Products_StockQuantity CHECK (StockQuantity >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Products_Category_IsActive'
      AND object_id = OBJECT_ID(N'dbo.Products')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Products_Category_IsActive
        ON dbo.Products (Category, IsActive)
        INCLUDE (Sku, Name, Price, StockQuantity);
END;
GO

IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders
    (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
        OrderNumber   NVARCHAR(32)      NOT NULL,
        CustomerName  NVARCHAR(120)     NOT NULL,
        CustomerEmail NVARCHAR(200)     NOT NULL,
        Status        NVARCHAR(30)      NOT NULL CONSTRAINT DF_Orders_Status DEFAULT (N'Confirmed'),
        TotalAmount   DECIMAL(18, 2)    NOT NULL,
        CreatedAtUtc  DATETIME2(3)      NOT NULL CONSTRAINT DF_Orders_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT UQ_Orders_OrderNumber UNIQUE (OrderNumber),
        CONSTRAINT CK_Orders_Status CHECK (Status IN (N'Pending', N'Confirmed', N'Cancelled')),
        CONSTRAINT CK_Orders_TotalAmount CHECK (TotalAmount >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderItems
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderItems PRIMARY KEY,
        OrderId   INT               NOT NULL,
        ProductId INT               NOT NULL,
        Quantity  INT               NOT NULL,
        UnitPrice DECIMAL(18, 2)    NOT NULL,
        LineTotal AS (CONVERT(DECIMAL(18, 2), Quantity * UnitPrice)) PERSISTED,

        CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders(Id) ON DELETE CASCADE,
        CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products(Id),
        CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_OrderItems_OrderId'
      AND object_id = OBJECT_ID(N'dbo.OrderItems')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_OrderItems_OrderId
        ON dbo.OrderItems (OrderId)
        INCLUDE (ProductId, Quantity, UnitPrice, LineTotal);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_OrderItems_ProductId'
      AND object_id = OBJECT_ID(N'dbo.OrderItems')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_OrderItems_ProductId
        ON dbo.OrderItems (ProductId)
        INCLUDE (OrderId, Quantity, UnitPrice, LineTotal);
END;
GO

/* Seed initial products if table is empty */
IF NOT EXISTS (SELECT 1 FROM dbo.Products)
BEGIN
    INSERT INTO dbo.Products (Sku, Name, Category, Description, Price, StockQuantity, IsActive)
    VALUES
        (N'ELEC-KB-001', N'Mechanical Keyboard TKL',     N'Electronics', N'Hot-swappable tenkeyless mechanical keyboard with tactile switches.', 89.99,  45, 1),
        (N'ELEC-MS-002', N'Ergonomic Wireless Mouse',    N'Electronics', N'Low-latency dual-mode wireless mouse with USB-C fast charging.',     49.50,  70, 1),
        (N'ELEC-MN-003', N'27-inch QHD IPS Monitor',     N'Electronics', N'2560x1440 165Hz monitor with USB-C power delivery.',                299.00, 18, 1),
        (N'OFFC-CH-004', N'Mesh Lumbar Office Chair',    N'Furniture',   N'Breathable ergonomic chair with adjustable lumbar support.',        219.00, 12, 1),
        (N'OFFC-DK-005', N'Standing Desk Frame Dual',    N'Furniture',   N'Dual-motor sit-stand desk frame with memory presets.',              349.00,  8, 1),
        (N'ACCS-HB-006', N'USB-C 8-in-1 Aluminum Hub',   N'Accessories', N'4K HDMI, Gigabit Ethernet, SD card reader, and 100W PD.',           39.99, 120, 1),
        (N'ACCS-ST-007', N'Aluminum Laptop Riser Stand', N'Accessories', N'Foldable anodized aluminum stand for 13-17 inch laptops.',         29.99,   0, 1);
END;
GO

/* Seed sample orders if table is empty */
IF NOT EXISTS (SELECT 1 FROM dbo.Orders)
BEGIN
    DECLARE @Order1Id INT;
    DECLARE @Order2Id INT;
    DECLARE @KbId INT = (SELECT Id FROM dbo.Products WHERE Sku = N'ELEC-KB-001');
    DECLARE @MsId INT = (SELECT Id FROM dbo.Products WHERE Sku = N'ELEC-MS-002');
    DECLARE @HubId INT = (SELECT Id FROM dbo.Products WHERE Sku = N'ACCS-HB-006');
    DECLARE @ChairId INT = (SELECT Id FROM dbo.Products WHERE Sku = N'OFFC-CH-004');

    IF @KbId IS NOT NULL AND @MsId IS NOT NULL AND @HubId IS NOT NULL AND @ChairId IS NOT NULL
    BEGIN
        INSERT INTO dbo.Orders (OrderNumber, CustomerName, CustomerEmail, Status, TotalAmount)
        VALUES (N'ORD-20261201-100001', N'Aarav Sharma', N'aarav.sharma@example.com', N'Confirmed', 179.48);
        SET @Order1Id = SCOPE_IDENTITY();

        INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
        VALUES
            (@Order1Id, @KbId,  1, 89.99),
            (@Order1Id, @MsId,  1, 49.50),
            (@Order1Id, @HubId, 1, 39.99);

        INSERT INTO dbo.Orders (OrderNumber, CustomerName, CustomerEmail, Status, TotalAmount)
        VALUES (N'ORD-20261202-100002', N'Priya Nair', N'priya.nair@example.com', N'Confirmed', 438.00);
        SET @Order2Id = SCOPE_IDENTITY();

        INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
        VALUES
            (@Order2Id, @ChairId, 2, 219.00);
    END;
END;
GO
