# ApisConsulta - APIs de Consulta BambooERP

API REST para consultar información del sistema BambooERP desde canales externos.

## APIs Disponibles

- **API 1:** Consulta de Pedidos
- **API 2:** Estatus de Pedidos
- **API 3:** Consulta de Envíos
- **API 4:** Precios de Productos
- **API 5:** Garantías
- **API 6:** Pre-órdenes (alta de órdenes sin confirmar)
- **API 7:** Sales (detalle, totales y estatus por almacén — endpoints en inglés)
- **API 8:** Payments (alta y consulta de pagos, con filtro por estatus — endpoints en inglés)
- **API 9:** Credit Sales (ventas a crédito con sus abonos y métricas de cobranza — endpoints en inglés)
- **API 10:** Estado de Cuenta por cliente (movimientos con cargo, abono y saldo acumulado)
- **API 11:** Customers (información básica del cliente y sus direcciones — endpoints en inglés)
- **API 12:** Shipping (paqueterías, peso/volumen de productos y cálculo del envío con las reglas del ERP — endpoints en inglés)
- **API 13:** Sellers (vendedores y sus clientes asignados — endpoints en inglés)
- **API 14:** Compra Anticipada (pre-órdenes que vende una sucursal y se surten y recogen en un CEDIS)
- **API 15:** Inventory (existencia por almacén, categorías, almacenes y lo apartado por pedidos — endpoints en inglés)

## Requisitos

- .NET 8.0 SDK
- SQL Server con BD BambooERP

## Ejecución

```bash
cd ApisConsulta.Api
dotnet run
```

Servidor: `http://localhost:5200`  
Swagger: `http://localhost:5200/swagger`

## Autenticación

Todas las APIs requieren uno de estos métodos:

**API Key:**

```
X-API-Key: <tu-api-key>
```

**JWT (Login):**

```
POST /api/auth/login
{
  "username": "usuario",
  "password": "contraseña"
}
```

## API 1: Consulta de Pedido

```
GET /api/pedidos/{folio}
```

**Respuesta (200):**

```json
{
  "pedidoId": 78832,
  "folio": "2605-00005",
  "cliente": "JESUS ADIEL DOMINGO MONSIVAIS",
  "fecha": "2026-05-08T16:27:21.947",
  "total": 450.0,
  "estatus": "ACTIVO"
}
```

## API 2: Estatus de Pedido

```
GET /api/pedidos/{folio}/estatus
```

**Respuesta (200):**

```json
{
  "pedidoId": 78832,
  "estatus": "En proceso de surtido",
  "fechaEstatus": "2026-05-08T16:27:54.58"
}
```

**Valores posibles de `estatus`:**

- `En proceso de cotizacion`
- `Se mando a surtir al CEDIS`
- `En proceso de surtido`
- `En proceso de empacado o revision`
- `En proceso de guias de envio`
- `Entregado`
- `Cancelado`
- `Desconocido`

## API 3: Consulta de Envío

```
GET /api/envios/{folio}
```

**Respuesta (200):**

```json
[
  {
    "pedidoId": "25086",
    "paqueteria": "FLETERA",
    "guias": [
      {
        "guia": "Sin guia",
        "trackingUrl": null
      }
    ],
    "estatusEnvio": "activo",
    "fechaPedido": "2025-09-18T12:35:39.553"
  },
  {
    "pedidoId": "25087",
    "paqueteria": "PAQUETEXPRESS",
    "guias": [
      {
        "guia": "MEX01PP3469501006006",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006006"
      },
      {
        "guia": "MEX01PP3469501006005",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006005"
      },
      {
        "guia": "MEX01PP3469501006004",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006004"
      },
      {
        "guia": "MEX01PP3469501006003",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006003"
      },
      {
        "guia": "MEX01PP3469501006002",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006002"
      },
      {
        "guia": "MEX01PP3469501006001",
        "trackingUrl": "https://www.paquetexpress.com.mx/rastreo/MEX01PP3469501006001"
      }
    ],
    "estatusEnvio": "activo",
    "fechaPedido": "2025-09-18T12:35:39.557"
  }
]
```

## API 4: Precios de Producto

```
GET /api/precios/productos/{codigo|sku}
```

**Respuesta (200):**

La respuesta incluye los precios del producto separados por sucursal.

```json
{
  "productoId": "1871813",
  "codigo": "003553",
  "nombre": "BOCINA X1",
  "sku": "X1",
  "descripcion": "*	Bocina mini portátil
*	Conectividad: Bluetooth con función TWS
*	Potencia de salida: 3W
*	Batería: Litio 300 mAh, 3.7V
*	Colores disponibles: Negro, rosa, morado",
  "preciosPorSucursal": [
    {
      "sucursal": "México",
      "precioMayoreo": 21.5,
      "precioCaja": 18.0,
      "moneda": "MXN",
      "incluyeIva": true
    },
    {
      "sucursal": "Sucursal Monterrey",
      "precioMayoreo": 22.0,
      "precioCaja": 18.5,
      "moneda": "MXN",
      "incluyeIva": true
    }
  ]
}
```

| Campo | Descripción |
|---|---|
| `descripcion` | Descripción del producto (`starnet_products.descrip_corta`): la lista de características de la ficha, en un solo texto. Conserva los saltos de línea (`
`) y las viñetas `*` tal como se capturaron en el ERP; se recortan los espacios y saltos de línea al inicio y al final. `null` si el producto no tiene descripción. |

## API 5: Consulta de Garantía

```
GET /api/garantias/{folioTicket}
```

**Respuesta (200):**

La respuesta incluye todos los productos asociados al folio de garantía.

```json
{
  "folioTicket": "CMIC1E101898-D20260401-ID8503",
  "productos": [
    {
      "producto": "BOCINA KTS-1853",
      "fechaIngreso": "2026-04-01T10:07:13.94",
      "resultado": "No reparado",
      "estatus": "finalizado"
    },
    {
      "producto": "FOCO LED S48W02",
      "fechaIngreso": "2026-04-01T10:07:13.94",
      "resultado": "No reparado",
      "estatus": "finalizado"
    },
    {
      "producto": "TIRA LED T2835RGB06",
      "fechaIngreso": "2026-04-01T10:07:13.94",
      "resultado": "No reparado",
      "estatus": "finalizado"
    }
  ]
}
```

**Valores posibles de `estatus`:**

- `pendiente`
- `revision`
- `activo`
- `finalizado`

**Valores posibles de `resultado`:**

- `Reparado`
- `No reparado`
- `No aplica`
- `Otros`
- `Nota de credito`

## API 6: Pre-órdenes

Permite que un sistema externo de clientes envíe **pre-órdenes** (órdenes sin
confirmar). Quedan en estatus `PENDIENTE` hasta que el vendedor las toma y las
convierte en una cotización.

> Requiere ejecutar una sola vez el script `database/request_quotation.sql` sobre
> la BD BambooERP para crear las tablas `request_quotation` y `request_quotation_items`.

### Crear pre-orden

```
POST /api/preordenes
```

**Body:**

```json
{
  "customerCode": "C00123",
  "email": "compras@cliente.com",
  "phone": "8112345678",
  "notes": "Entregar en horario matutino",
  "items": [
    { "productCode": "000001", "quantity": 2, "unitPrice": 560.0 },
    { "productCode": "FDA07", "quantity": 5, "unitPrice": 120.0 }
  ]
}
```

`customerCode` e `items` (mínimo uno) son obligatorios. El `total` se calcula en el
servidor a partir de `quantity * unitPrice` de cada item. La respuesta incluye un
`folio` legible (`customerCode` + id, ej. `C00123-00012`) generado por el servidor
para identificar la solicitud.

**Respuesta (201 Created):**

```json
{
  "id": 12,
  "folio": "C00123-00012",
  "customerCode": "C00123",
  "email": "compras@cliente.com",
  "phone": "8112345678",
  "notes": "Entregar en horario matutino",
  "status": "PENDIENTE",
  "isApproved": false,
  "total": 1720.0,
  "createdAt": "2026-06-26T10:15:00.000",
  "items": [
    { "id": 31, "productCode": "000001", "quantity": 2, "unitPrice": 560.0, "amount": 1120.0 },
    { "id": 32, "productCode": "FDA07", "quantity": 5, "unitPrice": 120.0, "amount": 600.0 }
  ]
}
```

### Pre-orden v2 (Catalogos 2.0): entrega, dirección, pagos y nota

> Requiere ejecutar `sql/2026-10-19_preordenes_catalogos_v2.sql` (idempotente). Agrega
> columnas a `request_quotation` y crea `request_quotation_address` y
> `request_quotation_payments`.

Todos los campos nuevos son **opcionales**: el body anterior sigue funcionando igual.
En el ejemplo, los items suman $880 y los pagos también.

```json
{
  "customerCode": "AAA2A101505",
  "notes": "Pedido Catalogo #43 / KARINA SANDRA MARTINEZ CEDILLO",
  "branchCode": "801010306",
  "deliveryMethod": "PAQUETERIA",
  "deliveryServiceId": 4,
  "shippingAddress": {
    "recipient": "Karina Martínez",
    "phone": "5512345678",
    "postalCode": "06000",
    "street": "Izazaga 89",
    "neighborhood": "Centro",
    "city": "Cuauhtémoc",
    "state": "CDMX",
    "references": "Portón negro"
  },
  "payments": [
    { "method": "EFECTIVO", "amount": 680.0, "paymentDate": "2026-10-20" },
    { "method": "TRANSFERENCIA", "amount": 200.0, "paymentDate": "2026-10-20" }
  ],
  "paymentSchedule": "Turno matutino",
  "branchNote": "Llamar antes de entregar",
  "items": [
    { "productCode": "BS-19", "quantity": 1, "unitPrice": 198.0 },
    { "productCode": "SM-2110", "quantity": 1, "unitPrice": 250.0 },
    { "productCode": "BS-05", "quantity": 1, "unitPrice": 432.0 }
  ]
}
```

| Campo | Valores / reglas | En ERP-MX |
|---|---|---|
| `branchCode` | `departments.code` (ej. `801010306` Sucursal Izazaga). Debe existir. **Obligatorio** con `RECOLECCION`. | `quotation.DepartamentoId` (`departments.id`) |
| `deliveryMethod` | `RECOLECCION`, `PAQUETERIA`, `FLETERA` | Forma de Entrega 1 Recolección / 2 Paqueterías / 3 Fleteras |
| `deliveryServiceId` | **Obligatorio** con `PAQUETERIA` (y solo con ella): `delivery_services_config.Id` activo y con cobertura en el C.P. de la dirección. `4` = Entrega a Domicilio (servicio propio). | `Address.deliveryId` / `Paqueteria` |
| `fleteraCode` | **Obligatorio** con `FLETERA` (y solo con ella): código de la fletera del catálogo. | `ctedomicilios.FleteraCode` |
| `shippingAddress` | **Obligatoria** con `PAQUETERIA` o `FLETERA`; no se acepta con `RECOLECCION` ni sin `deliveryMethod`. `recipient` siempre es obligatorio y `postalCode` también con `PAQUETERIA`. `businessName` y `taxId` (razón social y RFC) son para fletera. | Campos de `ctedomicilios` |
| `payments[]` | `method`: `EFECTIVO`, `TARJETA_CREDITO`, `TARJETA_DEBITO`, `TRANSFERENCIA`, `DEPOSITO`. `amount` > 0. Si se envían, la suma debe cuadrar (±0.01) con el `total`. | `sat_FormaPago.ID` 1, 4, 18, 3, 23 |
| `paymentSchedule` | Horario / turno, texto libre (máx. 100). | — |
| `branchNote` | Nota para la sucursal (máx. 1000). | — |

Si alguna regla no se cumple, la respuesta es `400` con `{ "message": "..." }`.

La respuesta (y `GET /api/preordenes/{id}`) agrega: `branchCode`, `branchName`,
`deliveryMethod`, `deliveryServiceId`, `deliveryServiceName`, `fleteraCode`,
`shippingAddress`, `payments[]` (`method`, `paymentFormId`, `amount`, `paymentDate`),
`paymentSchedule` y `branchNote`.

En `GET /api/preorders/detail` los mismos campos salen en inglés: `deliveryMethod` como
`PICKUP` / `PARCEL` / `FREIGHT`, y `payments[].method` como `CASH` /
`CREDIT_CARD` / `DEBIT_CARD` / `TRANSFER` / `CASH_DEPOSIT`.

### Opciones de entrega

```
GET /api/preordenes/opciones-entrega?postalCode=06000
```

Lo que el catálogo puede ofrecer, con los mismos filtros que usa ERP-MX en la cotización:

- `paqueterias[]`: servicios activos de `delivery_services_config` con cobertura
  habilitada en ese C.P. (`delivery_coverage`); `id` es el `deliveryServiceId`. Vacía si
  no se manda `postalCode`.
- `fleteras[]`: fleteras de la categoría de envíos; `code` es el `fleteraCode`.

```json
{
  "postalCode": "06000",
  "paqueterias": [
    { "id": 4, "name": "Entrega a Domicilio" },
    { "id": 3, "name": "PAQUETEEXPRESS" }
  ],
  "fleteras": [
    { "code": "FLT-0001", "name": "FLETERA EJEMPLO" }
  ]
}
```

### Listar pre-órdenes

```
GET /api/preordenes
GET /api/preordenes?status=PENDIENTE
```

**Respuesta (200):**

```json
[
  {
    "id": 12,
    "folio": "C00123-00012",
    "customerCode": "C00123",
    "status": "PENDIENTE",
    "isApproved": false,
    "total": 1720.0,
    "totalItems": 2,
    "createdAt": "2026-06-26T10:15:00.000"
  }
]
```

### Detalle de todas las pre-órdenes (endpoint en inglés)

```
GET /api/preorders/detail
GET /api/preorders/detail?status=PENDING
```

> Este endpoint está **en inglés** (rutas, campos y valores de estado) porque lo revisa
> el equipo de China. El resto de endpoints de pre-órdenes sigue en español.

Devuelve **todas** las pre-órdenes (filtrables por estatus) con el mismo detalle
enriquecido por item que el endpoint de detalle individual (existencias por almacén,
cantidad cubierta/faltante, estado de surtido y reparto sugerido). El stock de todos los
items se resuelve en una sola consulta.

**Filtro `status`** (inglés): `PENDING`, `TAKEN`, `CONVERTED`, `CANCELLED`.

Cada item incluye:

- `availableStock`: stock entregable sumando todos los almacenes de venta.
- `coveredQuantity`: cuánto de lo pedido sí se cubre.
- `shortageQuantity`: cuánto **no** se cubre (faltante).
- `fulfillmentStatus`: `COVERED`, `DISTRIBUTE`, `PARTIALLY_COVERED` u `OUT_OF_STOCK`.
- `warehouses[]`: solo almacenes con stock, ordenados de mayor a menor, cada uno con
  `availableStock` y `quantityToFulfill` (reparto sugerido).

**Respuesta (200):**

```json
[
  {
    "id": 21,
    "folio": "NLN2A101766-00021",
    "customerCode": "NLN2A101766",
    "status": "PENDING",
    "isApproved": false,
    "total": 153190.0,
    "createdAt": "2026-07-27T09:40:00.000",
    "items": [
      {
        "id": 84,
        "productCode": "001135",
        "quantity": 40,
        "unitPrice": 929.0,
        "amount": 37160.0,
        "availableStock": 1710,
        "coveredQuantity": 40,
        "shortageQuantity": 0,
        "fulfillmentStatus": "COVERED",
        "warehouses": [
          { "warehouseId": 1540424, "warehouse": "Almacen San Martin", "availableStock": 819, "quantityToFulfill": 40 },
          { "warehouseId": 1540418, "warehouse": "Cedis Vallejo",       "availableStock": 283, "quantityToFulfill": 0 }
        ]
      }
    ]
  }
]
```

### Detalle de una pre-orden

```
GET /api/preordenes/{id}
```

Devuelve la pre-orden con sus items. Además de los datos base, **cada item incluye
el desglose de existencias por almacén de venta** (`sales_enabled = 1`), tomando el
stock entregable (`deliverable_qty`):

- `stockDisponible`: piezas entregables sumando todos los almacenes de venta.
- `cantidadCubierta`: cuánto de lo pedido sí alcanza a cubrirse.
- `cantidadAgotada`: cuánto **no** alcanza (faltante/agotado).
- `estadoSurtido`: `CUBIERTA` (un solo almacén cubre todo), `DISTRIBUIR` (hay stock
  suficiente pero repartido en varios almacenes), `AGOTADO_PARCIAL` (falta stock) o
  `SIN_STOCK` (ningún almacén tiene existencia).
- `almacenes[]`: solo almacenes con stock, ordenados de mayor a menor. Cada uno trae
  `stockDisponible` y `cantidadSurtir` (reparto sugerido, greedy del que más tiene al
  que menos).

**Respuesta (200):**

```json
{
  "id": 16,
  "folio": "VER1B100210-00016",
  "customerCode": "VER1B100210",
  "status": "PENDIENTE",
  "isApproved": false,
  "total": 28572.0,
  "createdAt": "2026-07-20T17:57:55.87",
  "items": [
    {
      "id": 66,
      "productCode": "001104",
      "quantity": 36,
      "unitPrice": 182.0,
      "amount": 6552.0,
      "stockDisponible": 2244,
      "cantidadCubierta": 36,
      "cantidadAgotada": 0,
      "estadoSurtido": "CUBIERTA",
      "almacenes": [
        { "almacenId": 1540424, "almacen": "Almacen San Martin",    "stockDisponible": 1236, "cantidadSurtir": 36 },
        { "almacenId": 1540421, "almacen": "Almacen Gonzalez Gallo", "stockDisponible": 900,  "cantidadSurtir": 0 },
        { "almacenId": 1540457, "almacen": "Almacen Ramon Corona",   "stockDisponible": 108,  "cantidadSurtir": 0 }
      ]
    },
    {
      "id": 65,
      "productCode": "000411",
      "quantity": 60,
      "unitPrice": 83.0,
      "amount": 4980.0,
      "stockDisponible": 0,
      "cantidadCubierta": 0,
      "cantidadAgotada": 60,
      "estadoSurtido": "SIN_STOCK",
      "almacenes": []
    }
  ]
}
```

**Valores posibles de `status`:** `PENDIENTE`, `TOMADA`, `CONVERTIDA`, `CANCELADA`

## API 7: Sales

Detailed query of the sales in the system: header, customer, totals, invoicing, the
line-by-line detail and —the important part— **the status of each warehouse**.

> This API is **in English** (routes, fields and status values) because it is handled by
> the China team, same as `GET /api/preorders/detail`. The rest of the endpoints stay in
> Spanish.

### How a sale is modelled in BambooERP

- The sale lives in `quotation` (header, totals and **overall status**) and its detail in
  `quotation_detail`, where every line holds the warehouse fulfilling it.
- While the sale is a **quotation**, that overall status is the only one there is:
  `isQuotation: true` and `warehouses[]` comes back empty.
- Once the quotation is validated **the order is split and each warehouse keeps its own
  status** (`startnet_sales_orders_picking_assignment`, one row per sale and warehouse).
  At that point `isQuotation` turns `false` and `warehouses[]` carries the current status
  of each one.

In practice the sales not split yet sit in status `Sin procesar` and the split ones in
`Pago Validado`, but the `isQuotation` flag is computed from the actual existence of
per-warehouse orders, not from the status name.

Every status is returned twice: `statusRaw` is the name exactly as stored in BambooERP
(in Spanish) and `status` is that same value normalized to the English stages below.

**Possible values of `status`:**

- `IN_QUOTATION`
- `SENT_TO_CEDIS`
- `IN_PICKING`
- `IN_PACKING_OR_REVIEW`
- `IN_SHIPPING_LABEL`
- `DELIVERED`
- `CANCELLED`
- `UNKNOWN`

### List sales

```
GET /api/sales
GET /api/sales?startDate=2026-07-01&endDate=2026-07-31
GET /api/sales?customerCode=SLP2A101255&page=1&pageSize=50
```

**Filters (all optional):**

| Parameter | Description |
| --- | --- |
| `startDate` / `endDate` | Range over the sale date. If `endDate` comes without a time part, the whole day is taken. |
| `customerCode` | Exact customer code. |
| `folio` | Partial match on the folio. |
| `statusId` | Estatus **general** de la venta (`quotation.status_id`). Solo toma 5 valores: `1` Sin procesar, `27` Pago Validado, `23` Cancelado, `28` Pago no valido, `29` Pago sin proceso. |
| `warehouseStatusId` | Estatus de las **órdenes por almacén**: deja las ventas donde al menos un almacén está hoy en ese estatus. Ej. `21` (Recolectado). |
| `warehouseId` | Only sales with lines fulfilled by that warehouse. |
| `includePayments` | `true` agrega `payments[]` y `paymentsTotal` a cada venta del listado. Default `false`. |
| `branchCode` | Branch code (`starnet_branches.code`). Example: `801.10.02` |
| `onlyQuotations` | `true` keeps only the ones still in quotation. |
| `page` / `pageSize` | Paging. Default 50, maximum 200. |

**Response (200):**

```json
{
  "page": 1,
  "pageSize": 50,
  "totalRecords": 46,
  "totalPages": 1,
  "sales": [
    {
      "saleId": 78989,
      "folio": "2607-00037",
      "date": "2026-07-21T15:58:26.343",
      "customerCode": "SLP2A101255",
      "customer": "JESUS ADIEL DOMINGO MONSIVAIS",
      "branchCode": "801.10.02",
      "branch": "Sucursal Florida",
      "sellerId": 167,
      "seller": "Fernando Dominguez Garcia",
      "statusId": 27,
      "statusRaw": "Pago Validado",
      "status": "SENT_TO_CEDIS",
      "isQuotation": false,
      "units": 7600,
      "totalLines": 7,
      "total": 130997.0,
      "warehouses": [
        {
          "warehouseId": 1540420,
          "warehouse": "Cedis Motevideo",
          "statusId": 17,
          "statusRaw": "Guia en proceso",
          "status": "IN_SHIPPING_LABEL"
        },
        {
          "warehouseId": 1540418,
          "warehouse": "Cedis Vallejo",
          "statusId": 11,
          "statusRaw": "Empacado sin procesar",
          "status": "IN_PACKING_OR_REVIEW"
        }
      ]
    }
  ]
}
```

### Sale detail

```
GET /api/sales/{folio}
```

On top of the header and the full detail, `warehouses[]` summarizes each per-warehouse
order (status, units, lines and amount it accounts for) and every item states the
warehouse fulfilling it along with the status of that order.

**Sucursal y departamento:** la venta llega a su sucursal a través del departamento —
`quotation.DepartamentoId` → `departments.branchId` → `starnet_branches.id`. El filtro
`branchCode` usa `starnet_branches.code` (ej. `801.10.02`). El listado devuelve
`branchCode` y `branch`; el detalle agrega el objeto `branch` (id, código, nombre) y el
`department` del que proviene (id, código, nombre, zona).

De 59,324 ventas, 109 no resuelven sucursal (20 sin departamento y 89 con un
`DepartamentoId` que ya no existe en `departments`); en esas, `branch` y `department`
regresan `null`.

> **`statusId` vs `warehouseStatusId`:** las etapas de surtido (`21` Recolectado, `18`
> Guia Generada, `15` Empacado Finalizado…) **nunca aparecen en `quotation.status_id`** —
> viven en las órdenes por almacén. Filtrar `statusId=21` devuelve siempre 0 ventas; para
> eso se usa `warehouseStatusId=21`.

**Vendedor:** `quotation.usuarioId` → `catUsers`. El listado devuelve `sellerId` y
`seller` (nombre completo); el detalle agrega código de vendedor, correo y usuario.

**Pagos:** el detalle incluye `payments[]` con los pagos registrados contra la venta y su
forma de pago. La relación es `quotation.id` → `rel_quotes_to_payments.Quote_id` y de ahí
**`VoucherId` → `Payments.Id`** (las filas con `VoucherId = 0` son placeholders y se
omiten). La forma de pago sale de `sat_FormaPago` — `paymentFormCode` es el código SAT
(`01` efectivo, `03` transferencia, `17` saldo a favor…) — y el estatus de `catEstatus`,
publicado como `statusRaw` (crudo) y `status`: `VALID`, `REJECTED`, `PENDING`,
`IN_PROCESS`, `CANCELLED` o `UNKNOWN`.

`totals.paymentsTotal` es la suma de `payments[].amount`. **Puede no coincidir con
`total`**: una venta puede quedar parcialmente pagada o traer pagos registrados por
encima de su total.

**Totals:** `productsSubtotal`, `servicesTotal`, `units` and `lineDiscount` are computed
by summing the detail (lines with `isService: true` are shipping, freight, etc.);
`total`, `deliveryTotal`, `assuredTotal`, `freightCarrierTotal` and `initialTotal` are the
`total`, `total_deliver`, `total_of_assured`, `total_fletera` and `total_initial` columns
of `quotation` exactly as BambooERP stores them.

**Response (200):**

```json
{
  "saleId": 78989,
  "folio": "2607-00037",
  "date": "2026-07-21T15:58:26.343",
  "customer": {
    "customerCode": "SLP2A101255",
    "name": "JESUS ADIEL DOMINGO MONSIVAIS",
    "email": "",
    "phone": "",
    "branch": null
  },
  "seller": {
    "sellerId": 167,
    "name": "Fernando Dominguez Garcia",
    "code": "testLuisilloPillo",
    "email": "Fernando.DominguezGarcia@gmail.com",
    "username": "1369"
  },
  "branch": {
    "branchId": 1148512,
    "code": "801.10.02",
    "name": "Sucursal Florida"
  },
  "department": {
    "departmentId": 10,
    "code": "801010302",
    "name": "Sucursal Florida",
    "zone": "CDMX"
  },
  "status": {
    "statusId": 27,
    "statusRaw": "Pago Validado",
    "status": "SENT_TO_CEDIS",
    "isQuotation": false,
    "statusDate": "2026-07-21T16:37:14.49"
  },
  "totals": {
    "units": 7600,
    "totalLines": 7,
    "productsSubtotal": 129700.0,
    "servicesTotal": 6127.0,
    "lineDiscount": 0.0,
    "paymentsTotal": 135827.0,
    "deliveryTotal": 0.0,
    "assuredTotal": 1297.0,
    "freightCarrierTotal": 0.0,
    "total": 130997.0,
    "initialTotal": null,
    "hasDiscount": false
  },
  "invoicing": {
    "requiresInvoice": false,
    "invoiced": false,
    "isCredit": false,
    "isDirectSale": false
  },
  "warehouses": [
    {
      "warehouseId": 1540418,
      "warehouse": "Cedis Vallejo",
      "statusId": 11,
      "statusRaw": "Empacado sin procesar",
      "status": "IN_PACKING_OR_REVIEW",
      "assignedAt": "2026-07-21T16:26:10.67",
      "units": 5400,
      "totalLines": 3,
      "amount": 34900.0
    }
  ],
  "items": [
    {
      "itemId": 711380,
      "productCode": "000449",
      "sku": "B03W10",
      "product": "FOCO LED B03W10",
      "quantity": 5000,
      "unitPrice": 5.0,
      "discount": 0.0,
      "amount": 25000.0,
      "isService": false,
      "warehouseId": 1540418,
      "warehouse": "Cedis Vallejo",
      "warehouseStatus": "IN_PACKING_OR_REVIEW",
      "notes": null
    },
    {
      "itemId": 711385,
      "productCode": "LB00001",
      "sku": null,
      "product": "ENVIO %",
      "quantity": 1,
      "unitPrice": 1297.0,
      "discount": 0.0,
      "amount": 1297.0,
      "isService": true,
      "warehouseId": null,
      "warehouse": null,
      "warehouseStatus": null,
      "notes": null
    }
  ],
  "payments": [
    {
      "paymentId": 34049,
      "folio": "PAY-0726-000010",
      "paymentDate": "2026-07-21T00:00:00",
      "amount": 135827.0,
      "paymentFormCode": "01",
      "paymentForm": "Efectivo",
      "statusId": 29,
      "statusRaw": "Valido",
      "status": "VALID",
      "reference": null,
      "paymentType": "payment",
      "createdAt": "2026-07-21T16:36:06.54"
    }
  ]
}
```

## API 8: Payments

Registra pagos en la tabla `Payments` de BambooERP, con el mismo flujo que usa el ERP
hoy: el pago se crea **pendiente de validación** (`statusId = 4`) y el `folio` lo genera
la base de datos.

> Este endpoint está **en inglés** (rutas, campos y valores de estado) porque lo revisa
> el equipo de China.

Lo que hace la base de datos por sí sola (triggers ya existentes, la API no lo duplica):

- `trg_GenerarFolioPayments` asigna el folio con formato `PAY-MMYY-NNNNNN`
  (consecutivo por mes), por eso el `folio` no se envía en el body.
- `trg_AfterInsert_Payments_InsertRelation` relaciona el pago con la venta en
  `rel_quotes_to_payments` **solo si se envía `saleFolio`**, y en ese caso mueve la
  cotización a `status_id = 29`.

### Registrar pago

```
POST /api/payments
```

**Body:**

```json
{
  "customerCode": "SIN2A100652",
  "paymentDate": "2026-08-05",
  "bankId": 7,
  "paymentFormId": 3,
  "amount": 504.70,
  "reference": "0123456789",
  "paymentType": "payment",
  "paymentFilePath": "comprobante-1785955090.jpeg",
  "saleFolio": "2608-00012",
  "uploadedById": 426,
  "sellerId": 123,
  "comentary": "Transferencia recibida",

  "kingdeeBillNo": "SKCZD000123",
  "bizOrgId": 847244,
  "bizOrgCode": "801",
  "settleOrgId": 847244,
  "settleOrgCode": "801",
  "cashierId": 1772,
  "cashierCode": "GW000041",
  "kingdeeAccountId": 100012,
  "kingdeeAccountCode": "BANK001",
  "receiveTypeId": 5,
  "receiveTypeCode": "SKFS03",
  "settleCurrencyId": 1,
  "settleCurrencyCode": "MXN",
  "receiveCurrencyId": 1,
  "receiveCurrencyCode": "MXN",
  "exchangeRate": 1.0,
  "cardId": 5001,
  "cardNumber": "6234567890",
  "memberId": 8801,
  "memberCardNumber": "VIP00034",
  "rechargeAmount": 504.70
}
```

Obligatorios: `customerCode`, `bankId`, `paymentFormId` y `uploadedById`. El resto es
opcional:

- `paymentDate`: por defecto la fecha de hoy.
- `amount`: opcional. El ERP lo deja vacío hasta que el pago se valida, así que puede
  omitirse y capturarse en la validación.
- `paymentType`: `payment` (default), `credit` o `advance`.
- `saleFolio`: folio de la venta (`quotation.billCode`). Si se envía, el pago queda
  relacionado con esa venta y la venta pasa a estatus 29.
- `departmentId`: por defecto la sucursal del usuario de `uploadedById`
  (`catUsers.BranchID`).
- `statusId`: por defecto `4` (PENDIENTE).
- `accountId` no se envía: se deriva del `bankId` (`bancos.id_origen`), que es la empresa
  receptora del depósito.

Se validan contra la BD el cliente, la cuenta bancaria (que exista y no esté
deshabilitada), la forma de pago, el usuario, el vendedor, el departamento, el estatus y
el folio de la venta. Cualquiera que no exista devuelve `400` con el detalle.

#### Campos de Kingdee

El equipo de Kingdee necesita mandar los campos de su documento de recarga (充值单). Seis
de ellos ya salen de lo que el pago guarda hoy y **no se envían**; el resto son
identificadores propios de Kingdee que se guardan en `Payments` tal cual llegan (Bamboo no
tiene catálogo contra el cual validarlos).

| Campo Kingdee | Campo del body | De dónde sale |
|---|---|---|
| `FBillNo` | `kingdeeBillNo` | Se envía. No sustituye a `folio`, que lo sigue generando el trigger. |
| `FDate` | — | `paymentDate` |
| `FBizOrgId` / `FBizOrg` | `bizOrgId` / `bizOrgCode` | Se envía |
| `FSETTLEORGID` / `FSETTLEORG` | `settleOrgId` / `settleOrgCode` | Se envía |
| `FBranchID` / `Fbranch` | — | `departmentId` → `departments.branchId` → `starnet_branches.id` / `.code` |
| `FSalerID` / `FSaler` | — | `sellerId` → `catUsers.code_seller` (`kingdeeId_kingdeeCode_branchId`) |
| `FCashierID` / `FCashier` | `cashierId` / `cashierCode` | Se envía. Es el cajero de Kingdee, distinto de `uploadedById`. |
| `FCustomerID` / `FCustomer` | — | `customerCode` → `customers.customer_id` / `customer_code` |
| `FSETTLECURRENCYID` / `FSETTLECURRENCY` | `settleCurrencyId` / `settleCurrencyCode` | Se envía |
| `FNote` | — | `comentary` |
| `FCardID` / `FCard` | `cardId` / `cardNumber` | Se envía |
| `FMemberID` / `FMember` | `memberId` / `memberCardNumber` | Se envía |
| `FAccountID` / `FAccount` | `kingdeeAccountId` / `kingdeeAccountCode` | Se envía. La cuenta de Kingdee, no el `accountId` de la respuesta (que es la empresa receptora). |
| `FRechargeAmount` | `rechargeAmount` | Se envía |
| `FReceiveTypeID` / `FReceiveType` | `receiveTypeId` / `receiveTypeCode` | Se envía. La forma de cobro de Kingdee, independiente de `paymentFormId` (SAT). |
| `FReceiveCurrencyID` / `FReceiveCurrency` | `receiveCurrencyId` / `receiveCurrencyCode` | Se envía. Por defecto toma la moneda de liquidación. |
| `FReceiveAmt` | — | `amount` |
| `FExchangeRate` | `exchangeRate` | Se envía. Por defecto `1` cuando ambas monedas coinciden; **obligatorio si difieren** (BambooERP no tiene tabla de tipo de cambio). |

Todos son opcionales: el body que ya usa el ERP sigue funcionando sin cambios. La
respuesta incluye el bloque `kingdee` con el documento armado y los nombres `F*` tal cual,
listo para empujarlo a Kingdee.

> Las columnas se agregan con `sql/2026-08-06_payments_kingdee_fields.sql`, que es
> idempotente y sólo agrega columnas nullable (no afecta al ERP ni a los triggers).

**Respuesta (201 Created):**

```json
{
  "paymentId": 34075,
  "folio": "PAY-0826-000023",
  "customerCode": "SIN2A100652",
  "customer": "BAUDELIO GONZALEZ VAZQUEZ",
  "paymentDate": "2026-08-05T00:00:00",
  "amount": 504.70,
  "paymentFormId": 3,
  "paymentFormCode": "03",
  "paymentForm": "Transferencia electrónica de fondos",
  "accountId": 3,
  "account": "XIAN INTERNATIONAL SA DE CV",
  "bankId": 7,
  "bank": "BBVA",
  "bankAccountNumber": "0124482190",
  "statusId": 4,
  "statusRaw": "PENDIENTE",
  "status": "PENDING",
  "reference": "0123456789",
  "paymentType": "payment",
  "saleId": 79021,
  "saleFolio": "2608-00012",
  "departmentId": 16,
  "department": "Sucursal Ramon Corona",
  "uploadedById": 426,
  "sellerId": 123,
  "paymentFilePath": "comprobante-1785955090.jpeg",
  "comentary": "Transferencia recibida",
  "observations": null,
  "createdAt": "2026-08-05T12:38:10.07",
  "kingdee": {
    "FBillNo": "SKCZD000123",
    "FDate": "2026-08-05T00:00:00",
    "FBizOrgId": 847244,
    "FBizOrg": "801",
    "FSETTLEORGID": 847244,
    "FSETTLEORG": "801",
    "FBranchID": 1148514,
    "Fbranch": "801.10.04",
    "FSalerID": 1772,
    "FSaler": "GW000041",
    "FCashierID": 1772,
    "FCashier": "GW000041",
    "FCustomerID": 5966485,
    "FCustomer": "SIN2A100652",
    "FSETTLECURRENCYID": 1,
    "FSETTLECURRENCY": "MXN",
    "FNote": "Transferencia recibida",
    "FCardID": 5001,
    "FCard": "6234567890",
    "FMemberID": 8801,
    "FMember": "VIP00034",
    "FAccountID": 100012,
    "FAccount": "BANK001",
    "FRechargeAmount": 504.70,
    "FReceiveTypeID": 5,
    "FReceiveType": "SKFS03",
    "FReceiveCurrencyID": 1,
    "FReceiveCurrency": "MXN",
    "FReceiveAmt": 504.70,
    "FExchangeRate": 1.0
  },
  "kingdeeSales": [
    {
      "saleId": 201363,
      "isPos": false,
      "folio": "XSCKD100949",
      "amountApplied": 5166.67,
      "appliedDate": "2026-05-18T17:29:44.433"
    }
  ]
}
```

El bloque `kingdee` sale con los nombres `F*` exactos (respeta mayúsculas y minúsculas
tal cual los pidieron), no en `camelCase` como el resto de la respuesta.

### Folio de la venta en Kingdee (`kingdeeSales`)

Las ventas contra las que se aplicó el pago salen de `PaymentApplications`, y el folio del
documento que se generó en Kingdee vive en una de dos tablas, según `isPOS`:

| `isPOS` | Tabla | Se busca por | Folio |
|---|---|---|---|
| `0` | `kingdee_sales_invoices` | `id = SaleId` | `bill_code`. Ejemplo: `XSCKD100949` |
| `1` | `KingDeeSalesPOS` | `Id = SaleId` | `Folio`. Ejemplo: `10040002604109633` |

Es una **lista**, no un campo: un mismo pago se puede repartir entre varias ventas. El pago
`PAY-0526-000011`, por ejemplo, está aplicado a tres facturas (`XSCKD100949`,
`XSCKD100955` y `XSCKD100950`) con su propio `amountApplied` cada una.

> `saleId: 0` con `folio: null` significa que el pago ya está aplicado pero **la venta
> todavía no se genera en Kingdee**. La aplicación se publica igual, en lugar de
> desaparecer, para que se distinga de un pago sin aplicar (que trae `kingdeeSales` vacío).

### Consultar pago

```
GET /api/payments/{id}
```

Devuelve el pago con la misma estructura de la respuesta anterior. `404` si no existe.

### Listar pagos por estatus

```
GET /api/payments?status=REJECTED,IN_PROCESS
```

Listado paginado de pagos. **El estatus se filtra y se publica en inglés**, nunca con el
nombre en español que BambooERP guarda en `catEstatus`:

| `status` | `catEstatus` | Qué es |
|---|---|---|
| `VALID` | 29 `Valido` | Pago validado |
| `REJECTED` | 30 `Rechazado` | Pago rechazado |
| `PENDING` | 4 `PENDIENTE` | Registrado, todavía sin revisar (es el estatus con el que nace un pago) |
| `IN_PROCESS` | 17 `EN PROCESO` | En proceso de validación |
| `CANCELLED` | 8 `CANCELADO` | Cancelado |

Se pueden pedir varios separados por coma (`status=REJECTED,IN_PROCESS`). Si se omite,
entran todos. Un valor fuera de la lista devuelve `400` en vez de una página vacía, para
que un typo no se lea como "no hay ninguno".

**Filtros**

| Parámetro | Descripción |
|---|---|
| `status` | Uno o varios estatus en inglés, separados por coma. |
| `statusId` | Estatus por id interno (`catEstatus.idEstatus`), para quien trabaje con el id. |
| `customerCode` | Cliente (`customers.customer_code`). |
| `folio` | Folio del pago, coincidencia parcial. Ej.: `PAY-0826`. |
| `saleFolio` | Folio de la venta de **BambooERP** a la que se aplicó el pago (`quotation.billCode`). Ej.: `2608-00022`. |
| `kingdeeSaleFolio` | Folio de la venta tal como se generó en **Kingdee**: `kingdee_sales_invoices.bill_code` (ej.: `XSCKD100949`) o `KingDeeSalesPOS.Folio` si es ticket POS (ej.: `10040002604109633`). |
| `branchCode` | Sucursal **del pago** (`starnet_branches.code`), vía `Payments.DepartmentId` → `departments.branchId`. Es la misma que sale en `kingdee.Fbranch`. Ej.: `801.10.02`. |
| `startDate` / `endDate` | Rango sobre la **fecha de pago** (`paymentDate`). |
| `saleStartDate` / `saleEndDate` | Rango sobre la **fecha de la venta de BambooERP** (`quotation.created_at`, la del `saleFolio`). Deja fuera los pagos sin venta relacionada. |
| `kingdeeSaleStartDate` / `kingdeeSaleEndDate` | Rango sobre la **fecha de la venta en Kingdee**: `kingdee_sales_invoices.bill_date` o `KingDeeSalesPOS.BillDate` según `isPOS`. Conserva el pago si al menos una de sus aplicaciones cae en el rango. |
| `paymentFormId` | Forma de pago SAT (`sat_FormaPago.ID`). |
| `bankId` | Cuenta bancaria (`bancos.id`). |
| `departmentId` | Sucursal/departamento del pago. |
| `sellerId` | Vendedor al que se acredita el pago. |
| `paymentType` | `payment`, `credit` o `advance`. |
| `page` / `pageSize` | Paginación. Default `1` / `50`, máximo `200`. |

**Respuesta**

Cada elemento de `payments[]` trae **el registro completo del pago**, idéntico al de
`GET /api/payments/{id}` (incluido el bloque `kingdee`). Además, `summary` desglosa
**todo lo que matcheó el filtro**, no solo la página, y `totalAmount` es la suma de esos
importes:

```json
{
  "page": 1,
  "pageSize": 50,
  "totalRecords": 1002,
  "totalPages": 21,
  "totalAmount": 6132011.20,
  "summary": [
    { "statusId": 17, "statusRaw": "EN PROCESO", "status": "IN_PROCESS", "count": 5, "amount": 0.00 },
    { "statusId": 30, "statusRaw": "Rechazado", "status": "REJECTED", "count": 997, "amount": 6132011.20 }
  ],
  "payments": [ ... ]
}
```

> `amount` viene vacío mientras el pago no se valida — el ERP lo llena al validarlo. Por
> eso `PENDING` e `IN_PROCESS` suman `0.00` aunque tengan pagos: es el dato real, no un
> error del cálculo.

Los tres rangos de fecha son **independientes y se combinan con AND**: se puede pedir, por
ejemplo, los pagos cobrados en agosto de ventas facturadas en Kingdee en mayo. `endDate`,
`saleEndDate` y `kingdeeSaleEndDate` incluyen el día completo cuando se mandan sin hora.

```
GET /api/payments?branchCode=801.10.02&status=VALID
GET /api/payments?saleFolio=2608-00022
GET /api/payments?kingdeeSaleFolio=XSCKD100949
GET /api/payments?saleStartDate=2026-07-01&saleEndDate=2026-07-31
GET /api/payments?kingdeeSaleStartDate=2026-05-01&kingdeeSaleEndDate=2026-05-31
```

Hay **dos folios de venta distintos** y cada uno tiene su filtro: `saleFolio` es la venta de
BambooERP (la que sale en la respuesta como `saleFolio`) y `kingdeeSaleFolio` es el
documento generado en Kingdee (el que sale en `kingdeeSales[].folio`). Ambos son
coincidencia exacta.

Cuando `kingdeeSaleFolio` se combina con `kingdeeSaleStartDate`/`kingdeeSaleEndDate`, las
condiciones se exigen sobre **la misma venta**: un pago repartido entre varias facturas no
entra por tener el folio en una y la fecha en otra.

> Los filtros `kingdeeSale*` consultan `PaymentApplications`, `kingdee_sales_invoices` y
> `KingDeeSalesPOS`. Si el ambiente no tiene esas tablas, esos filtros fallan; el resto del
> endpoint no las toca.

Los pagos salen del más nuevo al más viejo (`p.Id DESC`).

## API 9: Credit Sales

```
GET /api/credit-sales
```

Listado paginado de **las ventas que se fueron a crédito, cada una con sus abonos**, más
las métricas de todo lo que matcheó el filtro: cuántas ventas a crédito hay y cuánto tarda
el cliente en pagarlas. Endpoint en inglés (revisado por el equipo de China): rutas, campos
y estatus están en inglés.

### Qué es una venta a crédito

La venta a crédito **no es la `quotation`**. Es el documento generado en Kingdee
(`kingdee_sales_invoices` con `isCredit = 1` y sin cancelar) — la misma definición que usa
el ERP en su vista `ordersCredits`, y el único lugar donde viven el saldo (`balance`) y la
fecha de liquidación (`conclusion_date`) de la venta.

La venta de BambooERP (la que publica `/api/sales`) se alcanza por `quoteId` y sale como
`saleFolio`, así que hay **dos folios** en cada registro:

| Campo | Qué es | Ejemplo |
|---|---|---|
| `folio` | Folio de la venta en Kingdee (`kingdee_sales_invoices.bill_code`) | `XSCKD166673` |
| `saleFolio` | Folio de la misma venta en BambooERP (`quotation.billCode`) | `2605-05331` |
| `invoiceCode` | Folio de la factura fiscal, si se facturó | `MEX79556` |

Los abonos son las aplicaciones de un pago contra ese documento (`PaymentApplications` con
`StatusId = 1` e `isPOS = 0`, unidas a `Payments`). **Un pago se puede repartir entre varias
ventas**, así que lo que se publica por venta es la parte aplicada (`amount`), no el pago
completo (`paymentAmount`).

> El par legacy `applyPaymentsCredits`/`paymentsCredits` no se lee: sus filas se migraron a
> `PaymentApplications`, que es donde el ERP escribe hoy.

### Estatus

Se filtra y se publica **en inglés**, nunca con el nombre en español que el ERP calcula:

| `status` | ERP (`ordersCredits`) | Qué es |
|---|---|---|
| `PAID` | `Pagada` | `balance = 0`: la venta ya se liquidó |
| `OVERDUE` | `Pago vencido` | Todavía se debe y ya pasó la fecha de vencimiento |
| `PENDING` | `Pendiente de pago` | Todavía se debe, pero dentro del plazo |

Se pueden pedir varios separados por coma (`status=OVERDUE,PENDING` para todo lo que sigue
debiéndose). Si se omite, entran todos. Un valor fuera de la lista devuelve `400` en vez de
una página vacía, para que un typo no se lea como "no hay ninguna".

### Plazo y vencimiento

`dueDate` y `daysRemaining` se calculan **exactamente como lo hace el ERP**, para que la API
y la pantalla nunca discrepen:

- Cliente en **`Proceso CheckPlus`**: el plazo es `creditDays` planos desde `billDate`.
- Resto de los clientes: `creditDays + 3`, **sin contar domingos**.

Los días de crédito salen de la línea de crédito del cliente (`CreditLines.creditDays`) y el
proceso de su solicitud (`credits.processType`).

### Filtros

| Parámetro | Descripción |
|---|---|
| `status` | Uno o varios estatus en inglés, separados por coma. |
| `startDate` / `endDate` | Rango sobre la **fecha de la venta** (`billDate`). `endDate` incluye el día completo cuando se manda sin hora. |
| `customerCode` | Cliente (`customers.customer_code`). |
| `folio` | Folio de la venta en Kingdee, **coincidencia parcial**. Ej.: `XSCKD16`. |
| `saleFolio` | Folio de la venta en BambooERP (`quotation.billCode`), coincidencia exacta. |
| `branchCode` | Sucursal de la venta en Kingdee (`starnet_branches.code` vía `kingdee_sales_invoices.branch_id`). Es la sucursal **de primer nivel** — ej.: `801` — no el código por departamento que filtra `/api/sales`. |
| `sellerId` | Vendedor de la venta (`quotation.usuarioId`). |
| `minDaysToSettle` / `maxDaysToSettle` | Acota por `daysToSettle`. Una venta sin liquidar cuenta los días que lleva abierta. |
| `includePayments` | Traer los abonos de cada venta. Default `true`; ponerlo en `false` aligera la respuesta cuando solo importan las métricas. |
| `includeCustomerSummary` | Traer el bloque `byCustomer`. Default `true`; cuesta una agregación sobre todo el filtro. |
| `page` / `pageSize` | Paginación. Default `1` / `50`, máximo `200`. |

### Respuesta

```json
{
  "page": 1,
  "pageSize": 50,
  "totalRecords": 8957,
  "totalPages": 180,
  "summary": {
    "totalSales": 8957,
    "totalCustomers": 166,
    "totalAmount": 398789624.49,
    "paidAmount": 352466184.35,
    "outstandingBalance": 46323440.14,
    "paidCount": 7957,
    "overdueCount": 1000,
    "pendingCount": 0,
    "overdueBalance": 46323440.14,
    "avgDaysToSettle": 38.70,
    "weightedAvgDaysToSettle": 42.55,
    "maxDaysToSettle": 452,
    "avgDaysToFirstPayment": 33.54,
    "avgDaysToLastPayment": 35.85,
    "avgDaysOutstanding": 150.36,
    "paymentsCount": 10051,
    "paymentsTotal": 351504525.98
  },
  "byCustomer": [
    {
      "customerCode": "AAA2A102159",
      "customer": "WILLY JINCHAO WU LI",
      "creditLimit": 3000000.00,
      "creditUsed": 2811865.00,
      "creditDays": 30,
      "sales": 24,
      "totalAmount": 1802394.00,
      "outstandingBalance": 0.00,
      "paidCount": 24,
      "overdueCount": 0,
      "avgDaysToSettle": 23.21,
      "weightedAvgDaysToSettle": 22.34,
      "maxDaysToSettle": 31
    }
  ],
  "sales": [
    {
      "invoiceId": 267078,
      "folio": "XSCKD166673",
      "saleFolio": "2605-05331",
      "saleId": 98698,
      "billDate": "2026-05-30T12:44:49.483",
      "customerCode": "MIC3A100158",
      "customer": "QUINTANA CASILLAS IVAN",
      "branchCode": "801",
      "warehouse": "Cedis Ceylan",
      "seller": "Juan Osvaldo Perea Ceja",
      "total": 54400.00,
      "paid": 54400.00,
      "balance": 0.00,
      "creditDays": 30,
      "dueDate": "2026-07-07T00:00:00",
      "settledAt": "2026-06-11T16:05:32.33",
      "daysToSettle": 12,
      "isSettled": true,
      "daysRemaining": 21,
      "daysOverdue": 0,
      "status": "PAID",
      "statusRaw": "Pagada",
      "firstPaymentDate": "2026-06-04T00:00:00",
      "lastPaymentDate": "2026-06-04T00:00:00",
      "daysToFirstPayment": 5,
      "daysToLastPayment": 5,
      "paymentsCount": 1,
      "paymentsTotal": 54400.00,
      "payments": [
        {
          "paymentId": 44650,
          "folio": "PAY-0626-000900",
          "amount": 54400.00,
          "paymentAmount": 54400.00,
          "paymentDate": "2026-06-04T00:00:00",
          "appliedDate": "2026-06-11T16:05:32.357",
          "daysFromSale": 5,
          "paymentFormCode": "03",
          "paymentForm": "Transferencia electrónica de fondos",
          "bank": "MIFEL",
          "reference": "9069923",
          "paymentType": "credit",
          "statusId": 29,
          "statusRaw": "Valido",
          "status": "VALID"
        }
      ]
    }
  ]
}
```

`summary` y `byCustomer` cubren **todo lo que matcheó el filtro**, no solo la página. Las
ventas salen de la más nueva a la más vieja.

### Cuánto tarda un cliente en pagarnos

Hay **dos maneras de medirlo** y el endpoint publica las dos, porque no dan lo mismo:

| Métrica | Se mide sobre | Para qué sirve |
|---|---|---|
| `daysToSettle` | `billDate` → `settledAt` (`conclusion_date`) | El dato del ERP: cuándo quedó saldada la venta en el sistema. Es el que aparece en la pantalla de créditos. |
| `daysToLastPayment` | `billDate` → `paymentDate` del último abono | Cuándo pagó **el cliente** de verdad. |

La diferencia es el rezago del propio ERP en aplicar los pagos, no del cliente: en los datos
actuales el promedio global es **38.70 días** contra **35.85**. Por eso cada abono trae
`paymentDate` (cuándo pagó) y `appliedDate` (cuándo se aplicó) por separado.

Un par de detalles que conviene tener presentes al leer los números:

- **`daysToSettle` de una venta sin liquidar cuenta hasta hoy.** Así se lee como "cuánto
  lleva abierta". Para promediar solo lo ya cobrado está `avgDaysToSettle` (que solo toma
  las liquidadas); para lo que sigue abierto, `avgDaysOutstanding`.
- **`weightedAvgDaysToSettle` pondera por el importe de cada venta**, así que una factura
  grande pagada tarde pesa más que una chica. Es el número a leer como DSO; el promedio
  simple trata igual una venta de $500 que una de $500,000.
- **`daysFromSale` puede salir negativo**: el cliente pagó antes de que se facturara la
  venta (anticipos).
- **Una venta `PAID` puede traer `daysOverdue > 0`**: se liquidó, pero después de su fecha
  de vencimiento. Es la semántica del ERP, se conserva tal cual.

```
GET /api/credit-sales?status=OVERDUE
GET /api/credit-sales?status=OVERDUE,PENDING&includePayments=false
GET /api/credit-sales?customerCode=AAA2A102159
GET /api/credit-sales?startDate=2026-05-01&endDate=2026-05-31&status=PAID
GET /api/credit-sales?minDaysToSettle=60
GET /api/credit-sales?folio=XSCKD166
GET /api/credit-sales?saleFolio=2605-05331
```

> El endpoint consulta `kingdee_sales_invoices`, `PaymentApplications`, `Payments`,
> `CreditLines` y `credits`. En un ambiente donde `kingdee_sales_invoices` esté vacía o
> purgada devuelve cero ventas: no es un error del endpoint, es que ahí no hay ventas a
> crédito que reportar.

## API 10: Estado de Cuenta por Cliente

```
GET /api/estado-cuenta/{customerCode}
```

El estado de cuenta del cliente: los mismos datos de la pantalla del ERP — el resumen con
los saldos de la cuenta y los movimientos con su cargo, su abono y el saldo acumulado.
La API usa exactamente las mismas fuentes que la pantalla del ERP (`dbo.vw_customer_ledger`
para los movimientos y el saldo corrido, `dbo.spGetKpisCustomer` para las tarjetas del
resumen), por lo que los importes nunca discrepan de lo que ve el usuario en el ERP.

### Qué entra al estado de cuenta

`vw_customer_ledger` arma el libro con todos estos tipos de movimiento:

| Tipo | Cargo / Abono |
|---|---|
| `Venta` (contado) y `Credito` | Cargo por `bill_total_amount` de `kingdee_sales_invoices`. |
| `Venta POS` | Cargo por el total de `KingDeeSalesPOS`. |
| `Pago` (cuenta, anticipo o crédito) | Abono por el importe del pago (`Payments`). |
| `Pago (sobrante)` | Abono informativo por el sobrante disponible; no mueve el saldo. |
| `Devolucion` | Cargo por el importe reembolsado (`PaymentRefunds`). |
| `Saldo a Favor. (Garantias)` / `Cupon. (Garantias)` | Abono por el saldo a favor o cupón emitido. |
| `Aplicacion Nota Garantia` / `Aplicacion Nota Garantia SF` | Cargo al aplicar un cupón o saldo a favor. |

- **Saldo:** la vista lo acumula en orden cronológico sobre **toda** la historia del
  cliente. Los filtros `desde`/`hasta` y `buscar` solo acotan lo que se muestra: el saldo
  de cada renglón es el saldo real de la cuenta en ese momento, no el acumulado del rango.

- **Renglones excluidos:** igual que la pantalla y la exportación a Excel del ERP, se
  omiten los renglones `Pago (sobrante)`, los renglones en cero (`cargo = 0` y
  `abono = 0`) y los pagos derivados de otro pago (`Payments.OriginPaymentId <> 0`).

### Resumen

Las tarjetas salen del stored procedure `dbo.spGetKpisCustomer`, el mismo que alimenta
las tarjetas de la pantalla del ERP:

| Tarjeta | De dónde sale |
|---|---|
| `totalCompras` | Total facturado al cliente (`kpi_total`). |
| `saldoAFavor` | Saldo disponible a favor: garantías sin aplicar, sobrantes de pedidos ya facturados, anticipos sin aplicar y cupones vigentes (`kpi_favor`). |
| `creditoUsado` | Crédito usado según `vw_credits` (`kpi_credito_usado`). Cero si el cliente no tiene línea. |
| `creditoDisponible` | Línea de crédito menos crédito usado (`kpi_credito_dispo`). |
| `lineaCredito` | Línea de crédito autorizada (`kpi_credito_linea`). |
| `saldoActual` | Saldo corrido de la cuenta (`kpi_saldo_act`): positivo si el cliente debe, negativo si tiene pagos por encima de lo facturado. |

El resumen cubre toda la historia del cliente, no el rango filtrado.

### Filtros

| Parámetro | Descripción |
|---|---|
| `desde` / `hasta` | Rango sobre la fecha del movimiento. `hasta` incluye el día completo cuando se manda sin hora. |
| `buscar` | Coincidencia parcial sobre el documento, el concepto, el tipo o el estatus. |
| `pagina` / `tamanoPagina` | Paginación. Default `1` / `50`, máximo `200`. |

**Respuesta (200):**

```json
{
  "codigoCliente": "CUST0017",
  "cliente": "ITBS S.A. DE C.V.",
  "resumen": {
    "totalCompras": 54400.00,
    "saldoAFavor": 0.00,
    "creditoUsado": 2811865.00,
    "creditoDisponible": 188135.00,
    "lineaCredito": 3000000.00,
    "saldoActual": 0.00
  },
  "pagina": 1,
  "tamanoPagina": 50,
  "totalRegistros": 2,
  "totalPaginas": 1,
  "movimientos": [
    {
      "fecha": "2026-05-30T12:44:49.483",
      "tipo": "Credito",
      "concepto": "Credito",
      "documento": "XSCKD166673",
      "cargo": 54400.00,
      "abono": 0.00,
      "saldo": 54400.00,
      "estatus": "FINALIZADO"
    },
    {
      "fecha": "2026-06-04T10:12:00",
      "tipo": "Pago",
      "concepto": "Pago Cuenta.",
      "documento": "PAY-0626-000900",
      "cargo": 0.00,
      "abono": 54400.00,
      "saldo": 0.00,
      "estatus": "Aplicado"
    }
  ]
}
```

`404` cuando el código de cliente no existe.

### Detalle del pago y de los recibos de Kingdee

Cada movimiento de la página trae además dos bloques (solo se llenan para los movimientos
de la página pedida, no para toda la historia):

- **`pago`** — solo en movimientos `Pago` (`null` en los demás): los datos de la pantalla
  *Información del Pago* del ERP (banco, número de cuenta, CLABE, forma de pago con su código
  SAT y el de Kingdee, referencia, cotización, quién lo subió y lo validó), más
  `sobrantes[]` (los pagos de sobrante nacidos de este, en toda la cadena
  `Payments.OriginPaymentId`) y `aplicaciones[]` (las ventas donde se aplicó el dinero, del
  pago y de sus sobrantes).
- **`recibosKingdee`** — los recibos de cobro (收款单, `CreateARReceiveBill`) tal como el ERP
  los mandó, leídos de la cola de envío: encabezado, estatus del envío, folio `SKD...` que
  regresó Kingdee y sus renglones (`carts[]`).
  - En una **venta** (`Venta`, `Credito`, `Venta POS`): los recibos amarrados al folio de la
    venta (`verify_no`) con todos sus renglones.
  - En un **pago**: los recibos donde viajó ese pago, con **solo los renglones de ese pago y
    de sus sobrantes** (en Kingdee el sobrante viaja con su propio folio en `memo`). Un recibo
    suele llevar varios pagos, así que `total` es la suma de los renglones que regresan, no el
    total del recibo.
  - Los recibos más viejos, mandados antes de que la cola guardara el documento, vienen con
    `tieneDetalle: false`: solo se conoce el folio `SKD`, la venta, el estatus y las fechas.

```
GET /api/estado-cuenta/CUST0017
GET /api/estado-cuenta/CUST0017?desde=2026-05-01&hasta=2026-05-31
GET /api/estado-cuenta/CUST0017?buscar=XSCKD16&pagina=1&tamanoPagina=10
```

## API 11: Customers

```
GET /api/customers
GET /api/customers/{customerCode}
```

Información básica del cliente (contacto, empresa, categoría, sucursal y datos fiscales)
junto con las direcciones registradas en `customer_addresses`.

### Las dos llaves de `customers`

La tabla `customers` carga dos llaves distintas y se confunden con facilidad:

| Campo | Columna | Para qué sirve |
|---|---|---|
| `id` | `customers.id` | Llave primaria del renglón. Es la que apunta `customer_addresses.customer_id`. |
| `customerId` | `customers.customer_id` | El id con el que se une el resto del ERP (ventas, pagos, estado de cuenta). |

Las direcciones **no** cuelgan de `customer_id` a pesar del nombre de la columna: cuelgan
de `customers.id`. La API resuelve la unión correcta y expone ambas llaves.

### Catálogos resueltos

- **Estatus:** `customers.statusId` → `catEstatus.vchNombre`. Los valores en uso son
  `1` (ACTIVO), `2` (ELIMINADO) y `8` (CANCELADO).
- **Categoría:** `customers.customer_categoryId` guarda el **código** (`C3`, `C5`, `C9`, …),
  no el id del catálogo, así que se une por `Customer_categories.code`. Ej.: `C5` → `MIEMBRO`.
- **Sucursal:** `branchName` viene desnormalizada en el propio renglón del cliente.

### Direcciones

Cada renglón de `customer_addresses` trae `addressType`, `street`, `neighborhood`,
`postalCode`, `city`, `state` y `country`.

`addressType` se devuelve **tal cual está almacenado**: `Punto de Venta`,
`Envío a domicilio`, `Facturación` o `POS`. Un puñado de renglones traen los acentos
doblemente codificados por importaciones viejas del ERP, así que conviene comparar contra
este campo de forma laxa.

### Filtros del listado

| Filtro | Qué hace |
|---|---|
| `search` | Coincidencia parcial sobre código, nombre, razón social, email, teléfono (`phone` o `phoneAlt`) o RFC. |
| `customerCode` | Código exacto del cliente. Es único en el catálogo. |
| `statusId` | Estatus del cliente (`1`, `2` u `8`). |
| `onlyActive` | Atajo de `statusId=1`. Se ignora si se manda `statusId`. |
| `categoryCode` | Código de categoría (`C5`, `C9`, …). |
| `branchId` | Sucursal del cliente. |
| `city` / `state` | Coincidencia parcial sobre la ciudad y el estado del cliente. |
| `startDate` / `endDate` | Rango sobre la fecha de alta (`createdAt`). `endDate` toma el día completo. |
| `includeAddresses` | Trae las direcciones de cada cliente de la página. Activo por default; ponlo en `false` para ahorrarte la consulta extra. |
| `page` / `pageSize` | Paginación. `pageSize` máximo 200. |

### Respuesta

```json
{
  "page": 1,
  "pageSize": 50,
  "totalRecords": 18,
  "totalPages": 1,
  "customers": [
    {
      "id": 1024,
      "customerId": 500123,
      "customerCode": "CUST0042",
      "name": "Laura Martinez Rios",
      "statusId": 1,
      "status": "ACTIVO",
      "phone": "8112345678",
      "phoneAlt": null,
      "email": "cliente@ejemplo.com",
      "address": "Av. Constitucion 100",
      "country": "Mexico",
      "state": "Nuevo León",
      "city": "Monterrey",
      "birthDate": "1990-01-01",
      "gender": "F",
      "companyName": null,
      "companyType": null,
      "companySize": null,
      "categoryCode": "C5",
      "category": "MIEMBRO",
      "branchId": 100,
      "branch": "Sucursal Monterrey",
      "assignedUserId": null,
      "createdAt": "2026-06-16T13:40:19.583",
      "updatedAt": "2026-06-16T13:40:19.583",
      "tax": {
        "invoiceRequired": true,
        "taxId": "XAXX010101000",
        "name": "LAURA MARTINEZ RIOS",
        "email": "facturas@ejemplo.com",
        "address": "Av. Constitucion 100",
        "zipCode": "64000",
        "regimeCode": "612",
        "useCode": "G03",
        "personType": "Física"
      },
      "addresses": [
        {
          "id": 2048,
          "addressType": "Punto de Venta",
          "street": "Av. Constitucion 100",
          "neighborhood": "Centro",
          "postalCode": "64000",
          "city": "Monterrey",
          "state": "Nuevo León",
          "country": "Mexico",
          "createdAt": "2026-06-16T13:40:19.583",
          "updatedAt": null
        }
      ]
    }
  ]
}
```

`GET /api/customers/{customerCode}` devuelve un solo objeto `customer` con la misma forma
(sin el envoltorio de paginación) y siempre con sus direcciones. Responde `404` cuando el
código de cliente no existe.

```
GET /api/customers?search=Martinez&onlyActive=true
GET /api/customers?categoryCode=C9&page=1&pageSize=20
GET /api/customers?city=Monterrey&includeAddresses=false
GET /api/customers/CUST0042
```

## API 12: Shipping

Paqueterías, peso y volumen de productos y **cálculo del envío con las mismas reglas que cobra el ERP** (`spUpdateSales` / `spPriceDelivery`). Solo lectura: no guarda nada. Endpoints y campos en inglés.

```
GET  /api/shipping/carriers?postalCode=81200
GET  /api/shipping/products?codes=04645,003553&departmentCode=801010307
POST /api/shipping/quote
```

**Reglas** (`ShippingRules`):

| Forma | Costo |
|---|---|
| Paquetería | Por almacén: peso y volumen de sus productos entre la capacidad de la caja de la paquetería. Cajas = la mayor de las dos proporciones, +1 si sobra 30% o más, mínimo 1. Costo = cajas × precio por caja. |
| Entrega local (`LB00365`) | Gratis desde 15,000 en productos; si no, 500 repartidos entre los almacenes. Sin seguro. |
| Fletera | 500 si los productos suman menos de 15,000; si no, gratis. |
| Recolección | 0 |
| Seguro | 1% de los productos, solo paquetería (no entrega local). SENDEX, PAQUETEEXPRESS y ENVIA siempre lo llevan. |

El peso y volumen de `starnet_products` son **por caja** y `alias_name` trae las piezas por caja; por pieza = valor de la caja / piezas por caja. FedEx: cuando su cotizador está encendido, el ERP cobra la tarifa en vivo de FedEx; esta API usa las cajas.

**Ejemplo** (validado contra la cotización real 129385):

```json
POST /api/shipping/quote
{
  "carrierId": 3,
  "postalCode": "77500",
  "departmentCode": "801010307",
  "productsTotal": 6240,
  "items": [{ "code": "04645", "quantity": 24, "warehouseId": 1540415 }]
}
```

```json
{
  "mode": "CARRIER",
  "carrier": { "id": 3, "name": "PAQUETEEXPRESS", "productCode": "LB00380", "boxMaxWeightKg": 42.0, "boxMaxVolumeM3": 0.22, "pricePerBox": 430.0, "active": true, "mandatoryInsurance": true, "covered": true },
  "postalCode": "77500",
  "covered": true,
  "productsTotal": 6240,
  "shippingCost": 2580.0,
  "insurance": 62.4,
  "total": 2642.4,
  "warehouses": [{ "warehouseId": 1540415, "weightKg": 112.32, "volumeM3": 1.335204, "boxes": 6, "pricePerBox": 430.0, "cost": 2580.0 }],
  "productsWithoutWeight": [],
  "productsNotFound": [],
  "notes": ["Boxes per warehouse: ...", "PAQUETEEXPRESS always carries insurance."]
}
```

Se manda **uno** de `carrierId`, `freightCarrierCode` o `pickup: true`. `productsTotal` es obligatorio para fletera y entrega local, y para calcular el seguro. Errores de la petición: **400** con `message`.

## API 13: Sellers

Vendedores y los clientes que tienen asignados (`customers.assigned_user_id` → `catUsers`). La asignación se mantiene en el ERP; esta API solo la lee. Endpoints y campos en inglés.

```
GET /api/sellers?onlyActive=true&page=1&pageSize=100
GET /api/sellers/customers?sellerId=413&onlyActiveCustomers=true&page=1&pageSize=200
GET /api/sellers/customers?page=1&pageSize=1000          # toda la asignación, para sincronizar
```

`/api/sellers` regresa `sellerId`, `name`, `sellerCode` (`catUsers.code_seller`), `email`, `active`, `customersCount` y `activeCustomersCount`. `/api/sellers/customers` regresa por renglón el vendedor y el cliente (`customerCode`, `customerName`, `companyName`, `customerStatus`, `branch`, `phone`, `email`, `city`, `state`).

## API 14: Compra Anticipada (surtido en CEDIS)

Son las pre-órdenes del módulo **Compra Anticipada** del ERP-MX (`PreorderPurchases`). **No son las de la API 6**, que viven en `request_quotation`. El ERP las crea, asigna, surte, valida y envía a K3 (`CMK_LS_OrderBill`).

Esta API da de alta las que **vende una sucursal pero se surten en un CEDIS**, porque el cliente las recoge ahí. Quedan con `FulfillmentType = 'CEDIS'` y `WarehouseId` igual al almacén del CEDIS. A partir de ahí el flujo del ERP es el mismo:

- Aparecen en los tableros de Asignación, Surtido y Validación **del CEDIS**, con el badge *Surte: Cedis X*.
- El surtido muestra stock y ubicaciones del almacén del CEDIS.
- En K3, `FSalOrgId`, `FBranchId` y `FPOS` son de la sucursal que vende. `FStockOrgId` (org `801`) y `FStockId` son del CEDIS.

```
GET  /api/compra-anticipada/cedis                       # valores válidos de cedisCode
POST /api/compra-anticipada/preordenes
GET  /api/compra-anticipada/preordenes?fulfillmentType=CEDIS&warehouseCode=80105&status=Creada&page=1&pageSize=50
GET  /api/compra-anticipada/preordenes/{orderId}
```

```json
POST /api/compra-anticipada/preordenes
{
  "branchCode": "801010308",
  "cedisCode": "80105",
  "sellerId": 426,
  "terminalCode": "100803",
  "customerCode": "C000123",
  "notes": "Recoge el jueves",
  "status": "Creada",
  "items": [ { "materialNumber": "000095", "qty": 3 } ]
}
```

| Campo | Qué es |
|---|---|
| `branchCode` | Sucursal que vende (`departments.code`). Da el folio (`{prefijo}-{año}-{######}`) y el catálogo de precios. |
| `cedisCode` | Almacén CEDIS que surte (`starnet_warehouses.code` con `category = 'CEDIS'`). |
| `sellerId` | Vendedor al que se atribuye la venta (`catUsers.idUsuario`, activo). `createdBy` es opcional; si no se manda, la captura queda a nombre del vendedor. |
| `terminalCode` | Terminal POS activa de la sucursal (`PosTerminals.PosCode`). K3 la usa como `FPOS`. |
| `customerCode` | Opcional. Define la lista de precios. |
| `status` | `Creada` (default) la manda al tablero de asignación del CEDIS. `Borrador` la guarda sin mandarla. |
| `items[].qty` | El **precio no se recibe**. Se calcula con la regla del ERP (`fn_PreorderPrecioCliente`: lista del cliente, promoción vigente y precio de caja). |
| `items[].warehouseCode` | Opcional. Almacén del que sale ese SKU. Si no viene, se usa `cedisCode`. Cada renglón va a K3 con su `FStockId` y la org dueña de ese almacén, y cada almacén con renglones ve la orden en su tablero. |
| `coupons`, `couponDiscount`, `orderDate` | Mismos campos y reglas que REGIONES (helper común `CuponesPreorden`). Un folio no puede estar vivo ni en Compra Anticipada ni en REGIONES. El cliente paga `totalAmount - couponDiscount` (`amountToPay`). |
| `shippingAddress` | Opcional. Dirección de entrega del cliente, con los mismos campos que REGIONES. |

**Cupones en K3: pendiente.** La orden nace en Bamboo, así que el POS no puede aplicar el cupón: Bamboo lo tiene que generar, publicar y recuperar en Kingdee. Falta definir con el equipo de China cómo se refleja en el `CMK_LS_OrderBill`. Mientras tanto ERP-MX **no envía a K3** una pre-orden con cupones vivos (`PreorderPurchaseCoupons.Status = 'PENDIENTE'`), para que el POS no cobre el precio completo.

Si algo no cuadra (sucursal, CEDIS, vendedor, terminal o cliente inexistentes, material fuera del catálogo o sin precio, materiales repetidos), la API responde `400` con `{ "message": "..." }`. El alta y la marca de CEDIS van en una sola transacción.

**Despliegue:** requiere `sync_preorders/sql/09_cedis.sql` y `10_cedis_cupones_direccion.sql` en la BD del ERP (copias en `sql/2026-11-10_*`). Ahí también está la tabla `PreorderPurchaseWarehouseUsers`, donde se da de alta qué almacén atiende cada almacenista de CEDIS. El filtro de tableros por almacén se enciende en el `config.php` del ERP con `'preorderFilterByWarehouse' => true`.

## API 15: Inventory

Existencias tal como las tiene Bamboo (su copia sincronizada de Kingdee). Solo lectura; requiere autenticación (API key o JWT) como el resto. Las usa el inventario parcial de Flowmo: el conteo a ciegas compara lo que cuenta el personal contra `erpStock`.

| Endpoint | Para qué |
|---|---|
| `GET /api/inventory/warehouses` | Todos los almacenes: `code`, `name`, `category` (p. ej. `CEDIS`) y `salesEnabled`. |
| `GET /api/inventory/categories?warehouseCode=80105` | Las categorías de los productos de la sucursal del almacén, con `products` y `productsWithStock`. |
| `GET /api/inventory/stock?warehouseCode=80105&categoryCodes=06002002,06002003` | Existencia por producto en el almacén. |
| `GET /api/inventory/reserved?warehouseCodes=80105` | Lo apartado por pedidos pagados que siguen en surtido (por SKU y almacén). |

### Existencia por almacén (`/api/inventory/stock`)

Filtros: `warehouseCode` (obligatorio), `categoryCodes` y `skus` (separados por coma, hasta 500) y `onlyWithStock` (`true` = solo productos con existencia distinta de 0). Sin `warehouseCode`, o con un almacén que no existe, responde `400` con `{ "message": "..." }`.

```json
{
  "generatedAt": "2026-12-01T12:10:00",
  "warehouseCode": "80105",
  "warehouseName": "Almacen San Martin",
  "items": [
    {
      "sku": "001439",
      "name": "Audifonos de monitoreo",
      "unit": "PZA",
      "categoryCode": "06002002",
      "categoryName": "Audifonos",
      "erpStock": 24,
      "deliverableQty": 20,
      "reservedQty": 4
    }
  ]
}
```

- `erpStock`: lo que Kingdee tiene en el almacén (`starnet_inventories.actual_inventory_qty`). **Un conteo físico se compara contra esta cifra**: lo apartado sigue en el anaquel hasta que sale.
- `deliverableQty`: lo que Bamboo puede entregar desde ese almacén (`deliverable_qty`).
- `reservedQty`: lo apartado por pedidos pagados en surtido, con la misma regla que `/reserved`.
- Los productos son por sucursal (`starnet_products.branch_id`): se listan los de la sucursal del almacén, uno por código (si el código está repetido, el de menor id). Un producto sin renglón en `starnet_inventories` sale con existencia 0.
- El nombre de la categoría sale de `starnet_products_categories` por su código; si el código no tiene nombre, `categoryName` va vacío.
- `unit`: unidad del producto (`starnet_products.unit`); puede venir vacía.
- **Costo unitario: no está en Bamboo.** `starnet_products` solo tiene precios de venta (`retail_price`, `wholesale_price`, `vip_price`, `price4`…`price8`); para valorizar faltantes y sobrantes a costo hay que traerlo de Kingdee.
- **Frescura:** es la copia de Kingdee que guarda Bamboo. Revisado el 2026-12-01: `starnet_inventories.updated_at` solo cambió en 8 de 67,477 renglones en 48 h, así que esa columna no sirve para saber cada cuánto se sincroniza. Confirmar con quien mantiene la sincronización antes de usarlo como «tiempo real».
- Probado contra BambooERP (2026-12-01, almacén 80111 San Martín): 73 almacenes, 282 categorías, 657 productos con existencia; existencia y apartado iguales a `/reserved` en 40 de 40 SKUs; respuestas de 50 a 600 ms.

## Testing

```powershell
.\test-apis.ps1
```

## Errores Comunes

- **401 Unauthorized:** Falta `X-API-Key` o JWT inválido
- **404 Not Found:** Folio/código no existe en BD
- **500 Internal Server:** Revisar logs en consola

## Configuración

Editar `ApisConsulta.Api/appsettings.json` con los siguientes valores:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=BambooERP;User Id=...;Password=...;"
  },
  "ApiKey": {
    "ApiKey": "<api-key>"
  },
  "JwtSettings": {
    "SecretKey": "<secret-key-minimo-32-caracteres>",
    "Issuer": "ApisConsulta",
    "Audience": "ApisConsultaClients",
    "ExpirationMinutes": 60
  }
}
```

## Estructura

- **ApisConsulta.Api:** Controladores REST + Autenticación
- **ApisConsulta.Application:** CQRS con MediatR + DTOs
- **ApisConsulta.Infrastructure:** Acceso a datos (SQL queries contra BambooERP)
