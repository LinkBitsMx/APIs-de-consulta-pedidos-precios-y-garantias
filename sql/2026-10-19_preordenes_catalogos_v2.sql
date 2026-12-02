/*
    Pre-órdenes v2 (Catalogos 2.0): sucursal, método de entrega (recolección, paquetería
    o fletera), dirección de entrega, formas de pago y nota para la sucursal.

    Todo es NULL / opcional, para que las pre-órdenes que ya existen y los clientes que
    todavía mandan el body anterior sigan funcionando sin cambios.

    Correspondencia con ERP-MX (para cuando la pre-orden se convierta en cotización):
      - department_id    -> quotation.DepartamentoId (departments.id; branch_code = departments.code)
      - delivery_method  -> Forma de Entrega de la cotización:
                              RECOLECCION = 1 Recolección
                              PAQUETERIA  = 2 Paqueterías: delivery_service_id es
                                            delivery_services_config.Id (4 = Entrega a Domicilio)
                              FLETERA     = 3 Fleteras: fletera_code es ctedomicilios.FleteraCode
      - request_quotation_address -> ctedomicilios (recipient, Telefono, CodigoPostal,
                              Domicilio, Colonia, Municipio, Estado, Referencias,
                              businessName, taxId)
      - request_quotation_payments.payment_form_id -> Payments.PaymentFormId (sat_FormaPago.ID)

    Sin este script, POST /api/preordenes y las consultas de detalle truenan con
    "Invalid column name" / "Invalid object name".

    El script es idempotente. Ejecutar sobre la base BambooERP del ambiente correspondiente.
*/

SET NOCOUNT ON;

IF COL_LENGTH('dbo.request_quotation', 'branch_code') IS NULL
    ALTER TABLE dbo.request_quotation ADD branch_code varchar(20) NULL;        -- departments.code (ej. 801010306)

IF COL_LENGTH('dbo.request_quotation', 'department_id') IS NULL
    ALTER TABLE dbo.request_quotation ADD department_id int NULL;              -- departments.id

IF COL_LENGTH('dbo.request_quotation', 'delivery_method') IS NULL
    ALTER TABLE dbo.request_quotation ADD delivery_method varchar(30) NULL;    -- RECOLECCION / PAQUETERIA / FLETERA

IF COL_LENGTH('dbo.request_quotation', 'delivery_service_id') IS NULL
    ALTER TABLE dbo.request_quotation ADD delivery_service_id int NULL;        -- delivery_services_config.Id (PAQUETERIA)

IF COL_LENGTH('dbo.request_quotation', 'fletera_code') IS NULL
    ALTER TABLE dbo.request_quotation ADD fletera_code varchar(50) NULL;       -- código de la fletera (FLETERA)

IF COL_LENGTH('dbo.request_quotation', 'payment_schedule') IS NULL
    ALTER TABLE dbo.request_quotation ADD payment_schedule varchar(100) NULL;  -- horario / turno

IF COL_LENGTH('dbo.request_quotation', 'branch_note') IS NULL
    ALTER TABLE dbo.request_quotation ADD branch_note varchar(1000) NULL;      -- nota para la sucursal
GO

IF OBJECT_ID('dbo.CK_request_quotation_delivery_method', 'C') IS NULL
    ALTER TABLE dbo.request_quotation
        ADD CONSTRAINT CK_request_quotation_delivery_method
        CHECK (delivery_method IS NULL OR delivery_method IN ('RECOLECCION', 'PAQUETERIA', 'FLETERA'));
GO

IF OBJECT_ID(N'dbo.request_quotation_address', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.request_quotation_address
    (
        id            INT            IDENTITY(1, 1) NOT NULL,
        request_id    INT            NOT NULL,
        recipient     VARCHAR(250)   NOT NULL,   -- Destinatario
        telefono      VARCHAR(200)   NULL,
        codigo_postal VARCHAR(10)    NULL,
        domicilio     VARCHAR(500)   NULL,       -- Calle y número
        colonia       NVARCHAR(250)  NULL,
        municipio     VARCHAR(250)   NULL,       -- Ciudad
        estado        VARCHAR(250)   NULL,
        referencias   VARCHAR(1000)  NULL,
        business_name VARCHAR(250)   NULL,       -- Razón social (fletera)
        tax_id        VARCHAR(20)    NULL,       -- RFC (fletera)
        created_at    DATETIME       NOT NULL CONSTRAINT DF_request_quotation_address_created DEFAULT (GETDATE()),
        CONSTRAINT PK_request_quotation_address PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_request_quotation_address_request_quotation
            FOREIGN KEY (request_id) REFERENCES dbo.request_quotation (id) ON DELETE CASCADE
    );

    -- Una sola dirección de entrega por pre-orden.
    CREATE UNIQUE INDEX UX_request_quotation_address_request ON dbo.request_quotation_address (request_id);
END
GO

IF OBJECT_ID(N'dbo.request_quotation_payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.request_quotation_payments
    (
        id              INT            IDENTITY(1, 1) NOT NULL,
        request_id      INT            NOT NULL,
        payment_method  VARCHAR(30)    NOT NULL,   -- EFECTIVO / TARJETA_CREDITO / TARJETA_DEBITO / TRANSFERENCIA / DEPOSITO
        payment_form_id INT            NOT NULL,   -- sat_FormaPago.ID (1, 4, 18, 3, 23)
        amount          DECIMAL(18, 2) NOT NULL,
        payment_date    DATE           NULL,
        created_at      DATETIME       NOT NULL CONSTRAINT DF_request_quotation_payments_created DEFAULT (GETDATE()),
        CONSTRAINT PK_request_quotation_payments PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_request_quotation_payments_request_quotation
            FOREIGN KEY (request_id) REFERENCES dbo.request_quotation (id) ON DELETE CASCADE
    );

    CREATE INDEX IX_request_quotation_payments_request ON dbo.request_quotation_payments (request_id);
END
GO

/* Verificación: deben salir las 7 columnas nuevas y las 2 tablas. */
SELECT c.name AS columna, t.name AS tipo, c.max_length, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID('dbo.request_quotation')
  AND c.name IN ('branch_code', 'department_id', 'delivery_method', 'delivery_service_id',
                 'fletera_code', 'payment_schedule', 'branch_note')
ORDER BY c.column_id;

SELECT name AS tabla
FROM sys.tables
WHERE name IN ('request_quotation_address', 'request_quotation_payments');
