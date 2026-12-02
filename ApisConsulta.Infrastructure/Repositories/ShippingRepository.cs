using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Shipping;
using ApisConsulta.Application.Shipping.Response;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Data the ERP uses to price shipping.
///
/// <list type="bullet">
///   <item>Carriers: <c>delivery_services_config</c> (box weight, box volume, price per
///   box) and their coverage by postal code in <c>delivery_coverage</c>, the same
///   filter the quotation uses (ERP-MX, <c>getPaqueteriasNormalesByCP</c>).</item>
///   <item>Products: <c>starnet_products.weight</c> and <c>volume</c> are per BOX and
///   <c>alias_name</c> holds the pieces per box (1 when it is not a number), exactly as
///   <c>spUpdateSales</c> reads them. The catalog has one row per branch: the sale uses
///   the branch of its department.</item>
/// </list>
/// </summary>
public class ShippingRepository : IShippingRepository
{
    private readonly ApplicationDbContext _context;
    public ShippingRepository(ApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<CarrierResponse>> GetCarriersAsync(string? postalCode, bool onlyActive)
    {
        var rows = await _context.Database
            .SqlQuery<CarrierRow>($@"
                SELECT
                    dsc.id                                        AS Id,
                    ISNULL(dsc.name, '')                          AS Name,
                    ISNULL(dsc.codeProduct, '')                   AS ProductCode,
                    CAST(ISNULL(dsc.weight, 0) AS DECIMAL(18,6))  AS BoxMaxWeightKg,
                    CAST(ISNULL(dsc.volume, 0) AS DECIMAL(18,6))  AS BoxMaxVolumeM3,
                    CAST(ISNULL(dsc.price, 0) AS DECIMAL(18,2))   AS PricePerBox,
                    CAST(CASE WHEN dsc.statusId = 1 THEN 1 ELSE 0 END AS BIT) AS Active,
                    CAST(CASE
                        WHEN {postalCode} IS NULL THEN NULL
                        WHEN EXISTS (SELECT 1 FROM delivery_coverage dc
                                     WHERE dc.delivery_id = dsc.id
                                       AND dc.postal_code = {postalCode}
                                       AND dc.isEnable = 1) THEN 1
                        ELSE 0 END AS BIT)                        AS Covered
                FROM delivery_services_config dsc
                WHERE ({onlyActive} = 0 OR dsc.statusId = 1)
                ORDER BY dsc.name")
            .ToListAsync();

        return rows.Select(ToResponse).ToList();
    }

    public async Task<CarrierResponse?> GetCarrierAsync(int carrierId, string? postalCode)
    {
        var all = await GetCarriersAsync(postalCode, onlyActive: false);
        return all.FirstOrDefault(c => c.Id == carrierId);
    }

    public async Task<int?> GetBranchIdByDepartmentCodeAsync(string departmentCode)
    {
        return await _context.Database
            .SqlQuery<int?>($@"
                SELECT TOP 1 d.branchId AS [Value]
                FROM departments d
                WHERE d.code = {departmentCode}")
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<ShippingProductResponse>> GetProductsAsync(
        IReadOnlyCollection<string> codes, int? branchId)
    {
        if (codes.Count == 0)
            return [];

        // The codes travel as one comma separated parameter and are split in SQL.
        var codeList = string.Join(",", codes);

        // One row per code: the requested branch, or (without one) the branch that has
        // the weight captured, then the volume, then the lowest branch id.
        var rows = await _context.Database
            .SqlQuery<ProductRow>($@"
                SELECT Code, Name, BranchId, PiecesPerBox, BoxWeightKg, BoxVolumeM3
                FROM (
                    SELECT
                        sp.code                                                        AS Code,
                        ISNULL(sp.name, '')                                            AS Name,
                        sp.branch_id                                                   AS BranchId,
                        CAST(ISNULL(NULLIF(TRY_CAST(sp.alias_name AS DECIMAL(18,6)), 0), 1) AS DECIMAL(18,6)) AS PiecesPerBox,
                        CAST(ISNULL(sp.weight, 0) AS DECIMAL(18,6))                    AS BoxWeightKg,
                        CAST(ISNULL(sp.volume, 0) AS DECIMAL(18,6))                    AS BoxVolumeM3,
                        ROW_NUMBER() OVER (
                            PARTITION BY sp.code
                            ORDER BY CASE WHEN ISNULL(sp.weight, 0) > 0 THEN 0 ELSE 1 END,
                                     CASE WHEN ISNULL(sp.volume, 0) > 0 THEN 0 ELSE 1 END,
                                     sp.branch_id)                                     AS Rn
                    FROM starnet_products sp
                    INNER JOIN STRING_SPLIT({codeList}, ',') c ON c.value = sp.code
                    WHERE ({branchId} IS NULL OR sp.branch_id = {branchId})
                ) x
                WHERE x.Rn = 1")
            .ToListAsync();

        return rows.Select(r => new ShippingProductResponse
        {
            Code = r.Code,
            Name = r.Name.Trim(),
            BranchId = r.BranchId,
            PiecesPerBox = r.PiecesPerBox,
            BoxWeightKg = r.BoxWeightKg,
            BoxVolumeM3 = r.BoxVolumeM3,
            UnitWeightKg = r.BoxWeightKg / r.PiecesPerBox,
            UnitVolumeM3 = r.BoxVolumeM3 / r.PiecesPerBox,
            HasWeight = r.BoxWeightKg > 0,
            HasVolume = r.BoxVolumeM3 > 0
        }).ToList();
    }

    private static CarrierResponse ToResponse(CarrierRow r) => new()
    {
        Id = r.Id,
        Name = r.Name.Trim(),
        ProductCode = r.ProductCode.Trim(),
        BoxMaxWeightKg = r.BoxMaxWeightKg,
        BoxMaxVolumeM3 = r.BoxMaxVolumeM3,
        PricePerBox = r.PricePerBox,
        Active = r.Active,
        MandatoryInsurance = ShippingRules.HasMandatoryInsurance(r.Name),
        Covered = r.Covered
    };

    private sealed class CarrierRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ProductCode { get; set; } = string.Empty;
        public decimal BoxMaxWeightKg { get; set; }
        public decimal BoxMaxVolumeM3 { get; set; }
        public decimal PricePerBox { get; set; }
        public bool Active { get; set; }
        public bool? Covered { get; set; }
    }

    private sealed class ProductRow
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int BranchId { get; set; }
        public decimal PiecesPerBox { get; set; }
        public decimal BoxWeightKg { get; set; }
        public decimal BoxVolumeM3 { get; set; }
    }
}
