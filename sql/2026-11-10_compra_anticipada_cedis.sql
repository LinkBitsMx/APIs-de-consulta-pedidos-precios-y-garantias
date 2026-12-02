/* =====================================================================
   Modulo: Preorder Purchase  --  09 - SURTIDO DESDE CEDIS
   Desplegar en BD: bambooErp   (SQL Server 2019 / compat 150)

   Por que: hasta ahora toda preorden se surtia en la TIENDA (almacen del
   departamento del vendedor, congelado en PreorderPurchases.WarehouseId).
   Hay sucursales que hacen RECOLECCIONES en un CEDIS: la venta es de la
   tienda pero la mercancia sale del CEDIS, asi que el CEDIS es quien la
   asigna, surte y valida, y en K3 el inventario es del CEDIS.

   Que agrega:
     PreorderPurchases.FulfillmentType   'TIENDA' (default, todo lo existente)
                                          | 'CEDIS'
       WarehouseId sigue siendo el almacen QUE SURTE: en una preorden CEDIS
       es el almacen del CEDIS (starnet_warehouses.category = 'CEDIS'),
       elegido al crearla (API .NET: POST /api/compra-anticipada/preordenes).

     PreorderPurchaseWarehouseUsers      almacenista -> almacen(es) que atiende.
       Los CEDIS no estan ligados a ningun departamento, asi que un
       almacenista de CEDIS se da de alta aqui.

     fn_PreorderUserWarehouses(@UserId)  almacenes que atiende un usuario:
       1) los que tenga en PreorderPurchaseWarehouseUsers (si tiene alguno,
          SOLO esos), si no
       2) el de su departamento (catUsers.BranchID -> departments.warehouseId),
          el mismo criterio con el que se congela WarehouseId al crear.
       Sin ninguno -> conjunto vacio -> el ERP no filtra (ve todo, como hoy).

   El filtro de los tableros de almacen (asignacion, surtido, validacion) lo
   aplica el ERP solo si config.php trae 'preorderFilterByWarehouse' => true.

   Idempotente: se puede correr varias veces. Va despues de 01..08.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ------------------- FulfillmentType (cabecera) --------------------- */
IF COL_LENGTH('dbo.PreorderPurchases', 'FulfillmentType') IS NULL
    ALTER TABLE dbo.PreorderPurchases
        ADD FulfillmentType VARCHAR(10) NOT NULL
            CONSTRAINT DF_PreorderPurchases_Fulfillment DEFAULT('TIENDA')
            WITH VALUES;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
                WHERE name = 'CK_PreorderPurchases_Fulfillment'
                  AND parent_object_id = OBJECT_ID('dbo.PreorderPurchases'))
    ALTER TABLE dbo.PreorderPurchases ADD CONSTRAINT CK_PreorderPurchases_Fulfillment
        CHECK (FulfillmentType IN ('TIENDA', 'CEDIS'));
GO

/* Los tableros de almacen filtran por el almacen que surte. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes
                WHERE name = 'IX_PreorderPurchases_Warehouse'
                  AND object_id = OBJECT_ID('dbo.PreorderPurchases'))
    CREATE INDEX IX_PreorderPurchases_Warehouse
        ON dbo.PreorderPurchases(WarehouseId, LocalStatus)
        INCLUDE (FulfillmentType);
GO

/* --------------- almacenista -> almacen(es) que atiende ------------- */
IF OBJECT_ID('dbo.PreorderPurchaseWarehouseUsers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PreorderPurchaseWarehouseUsers
    (
        UserId      INT          NOT NULL,   -- catUsers.idUsuario (almacenista)
        WarehouseId INT          NOT NULL,   -- starnet_warehouses.id
        CreatedAt   DATETIME2(0) NOT NULL
                    CONSTRAINT DF_PreorderPurchaseWarehouseUsers_Created DEFAULT(SYSUTCDATETIME()),
        CONSTRAINT PK_PreorderPurchaseWarehouseUsers PRIMARY KEY CLUSTERED (UserId, WarehouseId)
    );
END
GO

/* ------------------- almacenes que atiende un usuario --------------- */
CREATE OR ALTER FUNCTION dbo.fn_PreorderUserWarehouses (@UserId INT)
RETURNS TABLE
AS
RETURN
    SELECT wu.WarehouseId
    FROM dbo.PreorderPurchaseWarehouseUsers wu
    WHERE wu.UserId = @UserId
    UNION
    SELECT d.warehouseId
    FROM dbo.catUsers cu
    JOIN dbo.departments d ON d.id = cu.BranchID
    WHERE cu.idUsuario = @UserId
      AND d.warehouseId > 0
      AND NOT EXISTS (SELECT 1 FROM dbo.PreorderPurchaseWarehouseUsers x
                       WHERE x.UserId = @UserId);
GO

/* Ejemplo: dar de alta a un almacenista del CEDIS Vallejo
INSERT dbo.PreorderPurchaseWarehouseUsers (UserId, WarehouseId)
SELECT 1234, w.id FROM dbo.starnet_warehouses w WHERE w.code = '80105';
*/
