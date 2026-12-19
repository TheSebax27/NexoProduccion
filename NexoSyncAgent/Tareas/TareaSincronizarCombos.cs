using Dapper;
using NexoSyncAgent.NexoApiClient;
using NexoSyncAgent.NexoApiClient.Dtos;
using NexoSyncAgent.VisionsData;

namespace NexoSyncAgent.Tareas;

// Sincronización combos bidireccional.
// Paso 1 Visions→NEXO: envía combos con Origen='VISIONS' pendientes de exportar.
// Paso 2 NEXO→Visions: upsert combos de NEXO en NEXO_Combos/NEXO_CombosLineas y marca ExportadoVisions.
public class TareaSincronizarCombos
{
    private readonly INexoApiClient _apiClient;
    private readonly IVisionsConnectionFactory _visionsDb;
    private readonly ILogger<TareaSincronizarCombos> _logger;

    public TareaSincronizarCombos(
        INexoApiClient apiClient, IVisionsConnectionFactory visionsDb,
        ILogger<TareaSincronizarCombos> logger)
    {
        _apiClient = apiClient;
        _visionsDb = visionsDb;
        _logger    = logger;
    }

    public async Task EjecutarAsync(DateTime? ultimaSync, CancellationToken ct)
    {
        using var conn = _visionsDb.CreateConnection();

        // ── PASO 1: Visions → NEXO (combos creados en Visions, Origen='VISIONS') ──────
        await SincronizarVisionsANexoAsync(conn, ct);

        // ── PASO 2: NEXO → Visions (combos pendientes de exportar o modificados) ───────
        var combos = await _apiClient.ListarCombosParaVisionsAsync(ultimaSync, ct);
        if (combos.Count == 0)
        {
            _logger.LogInformation("Combos NEXO→Visions: sin cambios desde {Desde}", ultimaSync);
            return;
        }

        int exportados = 0;
        foreach (var combo in combos)
        {
            try
            {
                // Buscar si ya existe en NEXO_Combos por NexoComboID
                var existente = await conn.QueryFirstOrDefaultAsync<(int ComboID, string Origen)>(
                    "SELECT ComboID, Origen FROM dbo.NEXO_Combos WHERE NexoComboID = @NexoComboID AND Eliminado = 0",
                    new { NexoComboID = combo.ComboID });

                int localComboId;

                var precioBase     = combo.PrecioManual ?? 0m;
                var precioEfectivo = combo.PorcentajeDescuento > 0
                    ? precioBase * (1m - combo.PorcentajeDescuento / 100m)
                    : precioBase;

                if (existente == default)
                {
                    // INSERT nuevo
                    localComboId = await conn.ExecuteScalarAsync<int>(
                        """
                        INSERT INTO dbo.NEXO_Combos
                            (NexoComboID, ReferenciaVisions, Nombre, Descripcion, PrecioManual, Estado, Origen, FechaModificacion, Exportado, Eliminado)
                        VALUES
                            (@NexoComboID, @ReferenciaVisions, @Nombre, @Descripcion, @PrecioManual, @Estado, 'NEXO', @FechaMod, 0, 0);
                        SELECT SCOPE_IDENTITY();
                        """,
                        new
                        {
                            NexoComboID       = combo.ComboID,
                            ReferenciaVisions = combo.ComboID.ToString(),
                            Nombre            = combo.Nombre ?? "",
                            Descripcion       = combo.Descripcion ?? "",
                            PrecioManual      = precioEfectivo,
                            Estado            = combo.Estado ?? "Activo",
                            FechaMod          = combo.FechaModificacion
                        });
                }
                else
                {
                    localComboId = existente.ComboID;
                    // No sobreescribir combos creados en Visions
                    if (!existente.Origen.Equals("NEXO", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogDebug("Combo {NexoId} tiene Origen='{Origen}' en Visions; saltando sobreescritura", combo.ComboID, existente.Origen);
                        continue;
                    }
                    await conn.ExecuteAsync(
                        """
                        UPDATE dbo.NEXO_Combos
                        SET Nombre = @Nombre, Descripcion = @Descripcion, PrecioManual = @PrecioManual,
                            Estado = @Estado, FechaModificacion = @FechaMod, Exportado = 0
                        WHERE ComboID = @ComboID
                        """,
                        new
                        {
                            Nombre       = combo.Nombre ?? "",
                            Descripcion  = combo.Descripcion ?? "",
                            PrecioManual = precioEfectivo,
                            Estado       = combo.Estado ?? "Activo",
                            FechaMod     = combo.FechaModificacion,
                            ComboID      = localComboId
                        });
                }

                // Reemplazar líneas en transacción: si falla a mitad, el combo no queda incompleto
                if (conn.State != System.Data.ConnectionState.Open) conn.Open();
                using var tx = conn.BeginTransaction();
                try
                {
                    await conn.ExecuteAsync(
                        "DELETE FROM dbo.NEXO_CombosLineas WHERE ComboID = @ComboID",
                        new { ComboID = localComboId }, tx);

                    int orden = 0;
                    foreach (var item in combo.Items)
                    {
                        await conn.ExecuteAsync(
                            """
                            INSERT INTO dbo.NEXO_CombosLineas (ComboID, Orden, Referencia, Cantidad)
                            VALUES (@ComboID, @Orden, @Referencia, @Cantidad)
                            """,
                            new
                            {
                                ComboID    = localComboId,
                                Orden      = orden++,
                                Referencia = item.ReferenciaVisions ?? "",
                                Cantidad   = item.Cantidad
                            }, tx);
                    }
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }

                // Marcar ExportadoVisions en NEXO
                await _apiClient.MarcarComboExportadoVisionsAsync(
                    combo.ComboID,
                    new MarcarComboExportadoRequest(localComboId, localComboId.ToString()),
                    ct);

                await conn.ExecuteAsync(
                    "UPDATE dbo.NEXO_Combos SET Exportado = 1 WHERE ComboID = @ComboID",
                    new { ComboID = localComboId });

                exportados++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al sincronizar combo NEXO→Visions ComboID={Id}", combo.ComboID);
            }
        }

        _logger.LogInformation("Combos NEXO→Visions: {N} procesados de {Total}", exportados, combos.Count);
    }

    private async Task SincronizarVisionsANexoAsync(System.Data.IDbConnection conn, CancellationToken ct)
    {
        try
        {
            // Combos nuevos o modificados pendientes de exportar a NEXO
            var pendientes = (await conn.QueryAsync<(int ComboID, int? NexoComboID, string Nombre, string Descripcion, decimal PrecioManual, string Estado, DateTime FechaMod)>(
                """
                SELECT ComboID, NexoComboID, Nombre, Descripcion, PrecioManual, Estado, FechaModificacion
                FROM dbo.NEXO_Combos
                WHERE Origen = 'VISIONS' AND Eliminado = 0 AND Exportado = 0
                """)).ToList();

            foreach (var c in pendientes)
            {
                try
                {
                    var lineas = (await conn.QueryAsync<(string Referencia, decimal Cantidad)>(
                        "SELECT Referencia, Cantidad FROM dbo.NEXO_CombosLineas WHERE ComboID = @ComboID ORDER BY Orden",
                        new { c.ComboID })).ToList();

                    var req = new SyncComboDesdeVisionsRequest(
                        CodigoVisions   : c.ComboID,
                        ReferenciaVisions: c.ComboID.ToString(),
                        Nombre          : c.Nombre,
                        Descripcion     : string.IsNullOrEmpty(c.Descripcion) ? null : c.Descripcion,
                        PrecioManual    : c.PrecioManual == 0 ? null : c.PrecioManual,
                        Estado          : c.Estado,
                        FechaCambio     : c.FechaMod,
                        Items           : lineas.Select(l => new SyncComboItemVisionsDto(l.Referencia, l.Cantidad)).ToList()
                    );

                    await _apiClient.SyncComboDesdeVisionsAsync(req, ct);

                    await conn.ExecuteAsync(
                        "UPDATE dbo.NEXO_Combos SET Exportado = 1 WHERE ComboID = @ComboID",
                        new { c.ComboID });

                    _logger.LogInformation("Visions→NEXO combo: ComboID={Id} '{Nombre}' exportado", c.ComboID, c.Nombre);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al exportar combo Visions→NEXO ComboID={Id}", c.ComboID);
                }
            }

            // Combos marcados como eliminados en Visions que ya estaban en NEXO
            var eliminados = (await conn.QueryAsync<(int ComboID, int? NexoComboID)>(
                "SELECT ComboID, NexoComboID FROM dbo.NEXO_Combos WHERE Origen = 'VISIONS' AND Eliminado = 1 AND NexoComboID IS NOT NULL")).ToList();

            foreach (var e in eliminados)
            {
                try
                {
                    await _apiClient.EliminarComboVisionsAsync(e.ComboID, ct);
                    await conn.ExecuteAsync(
                        "UPDATE dbo.NEXO_Combos SET NexoComboID = NULL WHERE ComboID = @ComboID",
                        new { e.ComboID });
                    _logger.LogInformation("Visions→NEXO combo: eliminado ComboID={Id}", e.ComboID);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al eliminar combo Visions→NEXO ComboID={Id}", e.ComboID);
                }
            }

            if (pendientes.Count > 0 || eliminados.Count > 0)
                _logger.LogInformation("Visions→NEXO combos: {NExport} exportados, {NDel} eliminados", pendientes.Count, eliminados.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en sync Visions→NEXO combos");
        }
    }
}
