using Dapper;
using NexoSyncAgent.NexoApiClient;
using NexoSyncAgent.NexoApiClient.Dtos;
using NexoSyncAgent.VisionsData;

namespace NexoSyncAgent.Tareas;

public class TareaSincronizarStockVisions
{
    private readonly INexoApiClient _apiClient;
    private readonly IVisionsConnectionFactory _visionsDb;
    private readonly ILogger<TareaSincronizarStockVisions> _logger;

    public TareaSincronizarStockVisions(
        INexoApiClient apiClient, IVisionsConnectionFactory visionsDb,
        ILogger<TareaSincronizarStockVisions> logger)
    {
        _apiClient = apiClient;
        _visionsDb = visionsDb;
        _logger = logger;
    }

    public async Task EjecutarAsync(int centroCostoVisions, CancellationToken ct)
    {
        using var conn = _visionsDb.CreateConnection();
        var items = (await conn.QueryAsync<StockArticuloVisions>(
            @"SELECT RTRIM(REFERENCIA) AS CodigoArticulo, ISNULL(EXISTENCIAS, 0) AS Existencias
              FROM dbo.TARJETA
              WHERE CENTROCOSTO = @CC",
            new { CC = centroCostoVisions })).ToList();

        if (items.Count == 0)
        {
            _logger.LogWarning("SincronizarStockVisions: sin artículos en TARJETA para CC {CC}", centroCostoVisions);
            return;
        }

        _logger.LogInformation("SincronizarStockVisions: sincronizando {N} artículos con Visions EXISTENCIAS para CC {CC}", items.Count, centroCostoVisions);
        var actualizados = await _apiClient.SincronizarStockDesdeVisionsAsync(items, ct);
        _logger.LogInformation("SincronizarStockVisions: {Actualizados}/{Total} filas actualizadas en InventarioStock", actualizados, items.Count);
    }
}
