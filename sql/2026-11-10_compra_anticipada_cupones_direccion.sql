/* =====================================================================
   Modulo: Preorder Purchase  --  10 - ALMACEN POR RENGLON, CUPONES Y DIRECCION
   Desplegar en BD: bambooErp   (SQL Server 2019 / compat 150)
   Va despues de 09_cedis.sql. Idempotente.

   Lo pidio el equipo de China para las preordenes CEDIS (igual que REGIONES):

   1) Almacen por renglon: PreorderPurchaseItems.WarehouseId = almacen del que
      sale ESE sku. NULL = el de la cabecera (PreorderPurchases.WarehouseId).
      Cada renglon va a K3 con su FStockId / FStockOrgId, y cada almacen ve la
      preorden en su tablero si tiene al menos un renglon.

   2) Cupones: la orden nace en Bamboo y el POS no puede aplicar el cupon, asi
      que Bamboo tiene que generarlo, publicarlo y recuperarlo en Kingdee.
      Aqui se guarda lo que manda el sistema de origen y el avance en K3
      (KdCode / Status). COMO se refleja en el CMK_LS_OrderBill esta PENDIENTE
      de definir con el equipo de China: mientras tanto el ERP NO manda a K3
      una preorden con cupones vivos (el POS cobraria el precio completo).

   3) Direccion de entrega del cliente (mismos campos que REGIONES).
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ------------------- 1) almacen por renglon ------------------------- */
IF COL_LENGTH('dbo.PreorderPurchaseItems', 'WarehouseId') IS NULL
    ALTER TABLE dbo.PreorderPurchaseItems ADD WarehouseId INT NULL;   -- starnet_warehouses.id
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes
                WHERE name = 'IX_PreorderPurchaseItems_Warehouse'
                  AND object_id = OBJECT_ID('dbo.PreorderPurchaseItems'))
    CREATE INDEX IX_PreorderPurchaseItems_Warehouse
        ON dbo.PreorderPurchaseItems(WarehouseId) INCLUDE (OrderId);
GO

/* ------------------- 2) cupones ------------------------------------- */
IF COL_LENGTH('dbo.PreorderPurchases', 'CouponDiscount') IS NULL
    ALTER TABLE dbo.PreorderPurchases ADD CouponDiscount DECIMAL(19,4) NULL;  -- suma de FaceValue
GO

IF OBJECT_ID('dbo.PreorderPurchaseCoupons', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PreorderPurchaseCoupons
    (
        CouponId    BIGINT IDENTITY(1,1) NOT NULL,
        OrderId     BIGINT        NOT NULL,
        Code        NVARCHAR(100) NOT NULL,          -- folio del cupon en el sistema de origen
        FaceValue   DECIMAL(19,4) NOT NULL,
        MinTotal    DECIMAL(19,4) NULL,
        ValidFrom   DATE          NULL,
        ValidUntil  DATE          NULL,
        ScopeCount  INT           NULL,              -- productos designados; 0/NULL = general
        ScopeTotal  DECIMAL(19,4) NULL,
        -- Avance en Kingdee (CreateGiftTicket -> CreateTicketsPublish -> CreateTicketsReturn)
        KdCode      NVARCHAR(40)  NULL,              -- folio RT... en Kingdee
        Status      VARCHAR(20)   NOT NULL
                    CONSTRAINT DF_PreorderPurchaseCoupons_Status DEFAULT('PENDIENTE'),
        LastError   NVARCHAR(1000) NULL,
        CancelledAt DATETIME2(0)  NULL,
        CreatedAt   DATETIME2(0)  NOT NULL
                    CONSTRAINT DF_PreorderPurchaseCoupons_Created DEFAULT(SYSUTCDATETIME()),
        UpdatedAt   DATETIME2(0)  NOT NULL
                    CONSTRAINT DF_PreorderPurchaseCoupons_Updated DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT PK_PreorderPurchaseCoupons PRIMARY KEY CLUSTERED (CouponId),
        CONSTRAINT FK_PreorderPurchaseCoupons_Order FOREIGN KEY (OrderId)
            REFERENCES dbo.PreorderPurchases(OrderId),
        CONSTRAINT CK_PreorderPurchaseCoupons_Status CHECK
            (Status IN ('PENDIENTE','CREADO','PUBLICADO','CONSUMIDO','DEVUELTO','CANCELADO'))
    );
    CREATE INDEX IX_PreorderPurchaseCoupons_Order ON dbo.PreorderPurchaseCoupons(OrderId);
    CREATE INDEX IX_PreorderPurchaseCoupons_Code  ON dbo.PreorderPurchaseCoupons(Code);
END
GO

/* ------------------- 3) direccion de entrega ------------------------ */
IF OBJECT_ID('dbo.PreorderPurchaseAddress', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PreorderPurchaseAddress
    (
        OrderId      BIGINT         NOT NULL,
        Recipient    NVARCHAR(250)  NOT NULL,
        Phone        NVARCHAR(200)  NULL,
        PostalCode   NVARCHAR(10)   NULL,
        Street       NVARCHAR(500)  NULL,
        Neighborhood NVARCHAR(250)  NULL,
        City         NVARCHAR(250)  NULL,
        State        NVARCHAR(250)  NULL,
        [References] NVARCHAR(1000) NULL,
        BusinessName NVARCHAR(250)  NULL,
        TaxId        NVARCHAR(20)   NULL,
        CreatedAt    DATETIME2(0)   NOT NULL
                     CONSTRAINT DF_PreorderPurchaseAddress_Created DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT PK_PreorderPurchaseAddress PRIMARY KEY CLUSTERED (OrderId),
        CONSTRAINT FK_PreorderPurchaseAddress_Order FOREIGN KEY (OrderId)
            REFERENCES dbo.PreorderPurchases(OrderId)
    );
END
GO
