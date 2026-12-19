using Dapper;
using NexoSyncAgent.NexoApiClient;
using NexoSyncAgent.NexoApiClient.Dtos;
using NexoSyncAgent.VisionsData;

namespace NexoSyncAgent.Tareas;

/// <summary>
/// Detecta tres tipos de inconsistencia entre Visions y NEXO:
/// 1. Anulaciones: documento borrado de MOVDETALLES → emite NOTA DEVOLUCION en NEXO.
/// 2. Modificaciones de cantidad: cantidad editada en MOVDETALLES → emite ajuste en NEXO.
/// 3. Eventos huérfanos: EventosEntrantes procesados en NEXO sin tracking en NEXO_VentasExportadas.
/// </summary>
public class TareaDetectarAnulaciones
{
    private record VentaAnulada(
        int CENTROCOSTO, string TIPDOC, string NRODOC, int ORDEN, string REFERENCIA, decimal CANTIDAD,
        string? DetalleTarjeta, decimal? CostoTarjeta, decimal? PPublicoTarjeta);

    private record VentaModificada(
        int CENTROCOSTO, string TIPDOC, string NRODOC, int ORDEN, string REFERENCIA,
        decimal CantidadExportada, decimal CantidadActual,
        string? DetalleTarjeta, decimal? CostoTarjeta, decimal? PPublicoTarjeta);

    private record VentaPrecioModificada(
        int CENTROCOSTO, string TIPDOC, string NRODOC, int ORDEN, string REFERENCIA,
        decimal PrecioRealExportado, decimal PrecioRealActual,
        string? DetalleTarjeta, decimal? CostoTarjeta);

    private readonly INexoApiClient _apiClient;
    private readonly IVisionsConnectionFactory _visionsDb;
    private readonly ILogger<TareaDetectarAnulaciones> _logger;

    public TareaDetectarAnulaciones(
        INexoApiClient apiClient, IVisionsConnectionFactory visionsDb, ILogger<TareaDetectarAnulaciones> logger)
    {
        _apiClient = apiClient;
        _visionsDb = visionsDb;
        _logger = logger;
    }

    public async Task EjecutarAsync(int centroCostoVisions, CancellationToken ct)
    {
        using var connection = _visionsDb.CreateConnection();

        // COTIZACION no descuenta stock en NEXO. Limpiar entradas residuales del tracking.
        await connection.ExecuteAsync(
            "DELETE FROM dbo.NEXO_VentasExportadas WHERE CENTROCOSTO = @CC AND TIPDOC = 'COTIZACION'",
            new { CC = centroCostoVisions });

        await DetectarAnuladasAsync(connection, centroCostoVisions, ct);
        await DetectarModificadasAsync(connection, centroCostoVisions, ct);
        await DetectarPrecioModificadoAsync(connection, centroCostoVisions, ct);
    }

    // ─── 1. Anulaciones ───────────────────────────────────────────────────────

    private async Task DetectarAnuladasAsync(
        System.Data.IDbConnection connection, int centroCostoVisions, CancellationToken ct)
    {
        const string sql = @"
            SELECT v.CENTROCOSTO, v.TIPDOC, v.NRODOC, v.ORDEN, v.REFERENCIA, v.CANTIDAD,
                   t.DETALLE  AS DetalleTarjeta,
                   t.COSTO    AS CostoTarjeta,
                   t.PPUBLICO AS PPublicoTarjeta
            FROM dbo.NEXO_VentasExportadas v
            LEFT JOIN dbo.TARJETA t
                   ON t.CENTROCOSTO = v.CENTROCOSTO AND t.REFERENCIA = v.REFERENCIA
            WHERE v.CENTROCOSTO = @CentroCosto
              AND v.TIPDOC <> 'COTIZACION'
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.MOVDETALLES m
                  WHERE m.CENTROCOSTO = v.CENTROCOSTO AND m.TIPDOC = v.TIPDOC
                    AND m.NRODOC = v.NRODOC AND m.ORDEN = v.ORDEN AND m.REFERENCIA = v.REFERENCIA
              )
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.NEXO_VentasAnuladas a
                  WHERE a.CENTROCOSTO = v.CENTROCOSTO AND a.TIPDOC = v.TIPDOC
                    AND a.NRODOC = v.NRODOC AND a.ORDEN = v.ORDEN AND a.REFERENCIA = v.REFERENCIA
              )";

        var anuladas = (await connection.QueryAsync<VentaAnulada>(sql, new { CentroCosto = centroCostoVisions })).ToList();
        if (anuladas.Count == 0) return;

        _logger.LogWarning("Detectadas {N} líneas anuladas en Visions sin reversa en NEXO", anuladas.Count);

        foreach (var v in anuladas)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                var idEventoExterno = $"{v.CENTROCOSTO}-ANU-{v.TIPDOC}-{v.NRODOC}-{v.ORDEN}-{v.REFERENCIA}";

                await _apiClient.RegistrarEventoEntranteAsync(new RegistrarEventoEntranteRequest(
                    IdEventoExterno:       idEventoExterno,
                    TipoEvento:            "VENTA",
                    CodigoArticuloVisions: v.REFERENCIA,
                    Cantidad:              v.CANTIDAD,
                    FechaEventoOrigen:     DateTime.Now,
                    NombreArticuloVisions: v.DetalleTarjeta ?? "",
                    CostoArticuloVisions:  v.CostoTarjeta ?? 0m,
                    PrecioArticuloVisions: v.PPublicoTarjeta,
                    ClienteNit:            null,
                    ClienteNombre:         null,
                    TipDoc:                "NOTA DEVOLUCION",
                    NroDoc:                v.NRODOC), ct);

                // Transacción: si falla cualquiera, el siguiente ciclo reintenta.
                // NEXO es idempotente por IdEventoExterno → no doble reversa.
                using var tx = connection.BeginTransaction();
                await connection.ExecuteAsync(
                    @"IF NOT EXISTS (SELECT 1 FROM dbo.NEXO_VentasAnuladas
                                    WHERE CENTROCOSTO=@CENTROCOSTO AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA)
                      INSERT INTO dbo.NEXO_VentasAnuladas (CENTROCOSTO, TIPDOC, NRODOC, ORDEN, REFERENCIA, CANTIDAD, FechaAnulacion)
                      VALUES (@CENTROCOSTO, @TIPDOC, @NRODOC, @ORDEN, @REFERENCIA, @CANTIDAD, GETDATE())", v, tx);

                await connection.ExecuteAsync(
                    @"DELETE FROM dbo.NEXO_VentasExportadas
                      WHERE CENTROCOSTO=@CENTROCOSTO AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA", v, tx);
                tx.Commit();

                _logger.LogInformation("Reversa anulación emitida: {NroDoc}-{Ref}", v.NRODOC, v.REFERENCIA);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo revertir anulación {NroDoc}-{Ref}", v.NRODOC, v.REFERENCIA);
            }
        }
    }

    // ─── 2. Modificaciones de cantidad ───────────────────────────────────────


    private async Task DetectarModificadasAsync(
        System.Data.IDbConnection connection, int centroCostoVisions, CancellationToken ct)
    {
        // Compara cantidad exportada vs cantidad actual en MOVDETALLES.
        // CANTIDADCAJA se convierte a unidades sueltas igual que en TareaExportarVentas.
        // Solo detecta modificaciones cuando hay exactamente 1 fila en MOVDETALLES
        // para la clave (TIPDOC,NRODOC,ORDEN,REFERENCIA). Si hay duplicados (bug de datos
        // en Visions), se omite: la cantidad exportada sigue siendo la correcta.
        const string sql = @"
            SELECT v.CENTROCOSTO, v.TIPDOC, v.NRODOC, v.ORDEN, v.REFERENCIA,
                   v.CANTIDAD AS CantidadExportada,
                   CAST(m.CANTIDAD + (m.CANTIDADCAJA * ISNULL(NULLIF(t.FRACCIONES, 0), 1)) AS DECIMAL(18,4)) AS CantidadActual,
                   t.DETALLE  AS DetalleTarjeta,
                   t.COSTO    AS CostoTarjeta,
                   t.PPUBLICO AS PPublicoTarjeta
            FROM dbo.NEXO_VentasExportadas v
            JOIN dbo.MOVDETALLES m
                ON m.CENTROCOSTO = v.CENTROCOSTO AND m.TIPDOC = v.TIPDOC
               AND m.NRODOC = v.NRODOC AND m.ORDEN = v.ORDEN AND m.REFERENCIA = v.REFERENCIA
            LEFT JOIN dbo.TARJETA t
                ON t.CENTROCOSTO = m.CENTROCOSTO AND t.REFERENCIA = m.REFERENCIA
            WHERE v.CENTROCOSTO = @CentroCosto
              AND v.TIPDOC <> 'COTIZACION'
              AND (SELECT COUNT(1) FROM dbo.MOVDETALLES x
                   WHERE x.CENTROCOSTO = v.CENTROCOSTO AND x.TIPDOC = v.TIPDOC
                     AND x.NRODOC = v.NRODOC AND x.ORDEN = v.ORDEN AND x.REFERENCIA = v.REFERENCIA) = 1
              AND ABS(v.CANTIDAD - CAST(m.CANTIDAD + (m.CANTIDADCAJA * ISNULL(NULLIF(t.FRACCIONES, 0), 1)) AS DECIMAL(18,4))) > 0.0001";

        var modificadas = (await connection.QueryAsync<VentaModificada>(sql, new { CentroCosto = centroCostoVisions })).ToList();
        if (modificadas.Count == 0) return;

        _logger.LogWarning("Detectadas {N} líneas con cantidad modificada en Visions", modificadas.Count);

        foreach (var v in modificadas)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                var delta = v.CantidadExportada - v.CantidadActual;
                // delta > 0: se exportó más de lo actual → Visions redujo → NOTA DEVOLUCION por delta
                // delta < 0: se exportó menos de lo actual → Visions aumentó → misma venta por |delta|
                var tipDocAjuste  = delta > 0 ? "NOTA DEVOLUCION" : v.TIPDOC;
                var cantidadAjuste = Math.Abs(delta);
                var prefijo = delta > 0 ? "MODMENOS" : "MODMAS";
                var idEventoExterno = $"{v.CENTROCOSTO}-{prefijo}-{v.TIPDOC}-{v.NRODOC}-{v.ORDEN}-{v.REFERENCIA}-{v.CantidadActual:0.####}";

                await _apiClient.RegistrarEventoEntranteAsync(new RegistrarEventoEntranteRequest(
                    IdEventoExterno:       idEventoExterno,
                    TipoEvento:            "VENTA",
                    CodigoArticuloVisions: v.REFERENCIA,
                    Cantidad:              cantidadAjuste,
                    FechaEventoOrigen:     DateTime.Now,
                    NombreArticuloVisions: v.DetalleTarjeta ?? "",
                    CostoArticuloVisions:  v.CostoTarjeta ?? 0m,
                    PrecioArticuloVisions: v.PPublicoTarjeta,
                    ClienteNit:            null,
                    ClienteNombre:         null,
                    TipDoc:                tipDocAjuste,
                    NroDoc:                v.NRODOC), ct);

                // Actualizar cantidad en tracking para que no vuelva a detectarse.
                await connection.ExecuteAsync(
                    @"UPDATE dbo.NEXO_VentasExportadas
                      SET CANTIDAD = @CantidadActual
                      WHERE CENTROCOSTO=@CENTROCOSTO AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA",
                    v);

                _logger.LogInformation(
                    "Ajuste cantidad emitido: {NroDoc}-{Ref} exportado={Exp} actual={Act} ajuste={Prefijo}+{Cant}",
                    v.NRODOC, v.REFERENCIA, v.CantidadExportada, v.CantidadActual, prefijo, cantidadAjuste);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo ajustar cantidad {NroDoc}-{Ref}", v.NRODOC, v.REFERENCIA);
            }
        }
    }

    // ─── 3. Modificaciones de precio ─────────────────────────────────────────
    // Compara PRECIOREAL exportado vs precio actual en MOVDETALLES.
    // PRECIOREAL = PRECIO*(1-DCTO/100) si PRECIO>0, sino PPUBLICO del catálogo.
    // Cuando difieren, emite TipoEvento=AJUSTE_PRECIO para que NEXO actualice
    // PrecioArticuloVisions en EventosEntrantes y PrecioUnitario en FacturaLineas.

    private async Task DetectarPrecioModificadoAsync(
        System.Data.IDbConnection connection, int centroCostoVisions, CancellationToken ct)
    {
        const string sql = @"
            SELECT v.CENTROCOSTO, v.TIPDOC, v.NRODOC, v.ORDEN, v.REFERENCIA,
                   p.PRECIOREAL AS PrecioRealExportado,
                   CAST(
                       CASE WHEN ISNULL(m.PRECIO, 0) > 0
                            THEN m.PRECIO * (1 - ISNULL(m.DCTO, 0) / 100.0)
                            WHEN ISNULL(m.SUBTOTAL, 0) > 0 AND ISNULL(m.CANTIDAD, 0) <> 0
                            THEN m.SUBTOTAL / m.CANTIDAD
                            ELSE ISNULL(t.PPUBLICO, 0)
                       END AS DECIMAL(18,4)
                   ) AS PrecioRealActual,
                   t.DETALLE AS DetalleTarjeta,
                   t.COSTO   AS CostoTarjeta
            FROM dbo.NEXO_VentasExportadas v
            JOIN dbo.NEXO_VentasExportadasPrecios p
                ON p.CENTROCOSTO = v.CENTROCOSTO AND p.TIPDOC = v.TIPDOC
               AND p.NRODOC = v.NRODOC AND p.ORDEN = v.ORDEN AND p.REFERENCIA = v.REFERENCIA
            JOIN dbo.MOVDETALLES m
                ON m.CENTROCOSTO = v.CENTROCOSTO AND m.TIPDOC = v.TIPDOC
               AND m.NRODOC = v.NRODOC AND m.ORDEN = v.ORDEN AND m.REFERENCIA = v.REFERENCIA
            LEFT JOIN dbo.TARJETA t
                ON t.CENTROCOSTO = m.CENTROCOSTO AND t.REFERENCIA = m.REFERENCIA
            WHERE v.CENTROCOSTO = @CentroCosto
              AND v.TIPDOC NOT IN ('COTIZACION', 'NOTA DEVOLUCION')
              AND ABS(p.PRECIOREAL -
                      CASE WHEN ISNULL(m.PRECIO, 0) > 0
                           THEN m.PRECIO * (1 - ISNULL(m.DCTO, 0) / 100.0)
                           ELSE ISNULL(t.PPUBLICO, 0)
                      END) > 0.0001
              AND (SELECT COUNT(1) FROM dbo.MOVDETALLES x
                   WHERE x.CENTROCOSTO = v.CENTROCOSTO AND x.TIPDOC = v.TIPDOC
                     AND x.NRODOC = v.NRODOC AND x.ORDEN = v.ORDEN AND x.REFERENCIA = v.REFERENCIA) = 1
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.NEXO_VentasAnuladas a
                  WHERE a.CENTROCOSTO = v.CENTROCOSTO AND a.TIPDOC = v.TIPDOC
                    AND a.NRODOC = v.NRODOC AND a.ORDEN = v.ORDEN AND a.REFERENCIA = v.REFERENCIA
              )";

        var modificadas = (await connection.QueryAsync<VentaPrecioModificada>(sql, new { CentroCosto = centroCostoVisions })).ToList();
        if (modificadas.Count == 0) return;

        _logger.LogWarning("Detectadas {N} líneas con precio modificado en Visions", modificadas.Count);

        foreach (var v in modificadas)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                var idEventoExterno = $"{v.CENTROCOSTO}-PRECMOD-{v.TIPDOC}-{v.NRODOC}-{v.ORDEN}-{v.REFERENCIA}-{v.PrecioRealActual:0.####}";

                await _apiClient.RegistrarEventoEntranteAsync(new RegistrarEventoEntranteRequest(
                    IdEventoExterno:       idEventoExterno,
                    TipoEvento:            "AJUSTE_PRECIO",
                    CodigoArticuloVisions: v.REFERENCIA,
                    Cantidad:              0m,
                    FechaEventoOrigen:     DateTime.Now,
                    NombreArticuloVisions: v.DetalleTarjeta ?? "",
                    CostoArticuloVisions:  v.CostoTarjeta ?? 0m,
                    PrecioArticuloVisions: v.PrecioRealActual,
                    ClienteNit:            null,
                    ClienteNombre:         null,
                    TipDoc:                v.TIPDOC,
                    NroDoc:                v.NRODOC), ct);

                // Actualizar tracking para que no se re-detecte el mismo cambio.
                await connection.ExecuteAsync(
                    @"UPDATE dbo.NEXO_VentasExportadasPrecios
                      SET PRECIOREAL = @NuevoPrecio
                      WHERE CENTROCOSTO=@CENTROCOSTO AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC
                        AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA",
                    new { NuevoPrecio = v.PrecioRealActual, v.CENTROCOSTO, v.TIPDOC, v.NRODOC, v.ORDEN, v.REFERENCIA });

                _logger.LogInformation(
                    "Ajuste precio emitido: {NroDoc}-{Ref} anterior={Ant} nuevo={Nvo}",
                    v.NRODOC, v.REFERENCIA, v.PrecioRealExportado, v.PrecioRealActual);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo ajustar precio {NroDoc}-{Ref}", v.NRODOC, v.REFERENCIA);
            }
        }
    }
}
