namespace ApisConsulta.Infrastructure.Mapping;

/// <summary>
/// Maps the status of a replenishment request (<c>replenishment_orders.statusId</c> →
/// <c>startnet_sales_orders_status</c>) to the English stage published by the API.
/// It goes by id, not by name: the same names are shared with the sales orders.
/// </summary>
public static class ReplenishmentStatusMapper
{
    private static readonly Dictionary<string, int[]> IdsByStatus = new()
    {
        ["DRAFT"]      = [53],              // Borrador
        ["PENDING"]    = [1],               // Sin procesar
        ["IN_PICKING"] = [30, 2],           // Surtido sin proceso, Surtido en proceso
        ["PICKED"]     = [6, 8, 10, 34],    // Surtido, Validar proceso, Validado por Seguridad, Sin enviar
        ["SHIPPED"]    = [35],              // Enviado
        ["RECEIVED"]   = [36],              // Recibido
        ["CANCELLED"]  = [23],              // Cancelado
    };

    public const int DraftStatusId = 53;

    public static string Map(int statusId)
        => IdsByStatus.FirstOrDefault(kv => kv.Value.Contains(statusId)).Key ?? "UNKNOWN";

    /// <summary>Status ids of the given English statuses, comma separated for STRING_SPLIT.</summary>
    public static string? IdsCsv(IEnumerable<string> statuses)
    {
        var ids = statuses
            .Where(IdsByStatus.ContainsKey)
            .SelectMany(s => IdsByStatus[s])
            .Distinct()
            .ToList();

        return ids.Count == 0 ? null : string.Join(",", ids);
    }
}
