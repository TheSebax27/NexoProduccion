using ClosedXML.Excel;
using Dapper;
using NexoApi.Common.Data;
using NexoApi.Features.Reportes.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NexoApi.Features.Reportes;

public interface IReportesService
{
    IEnumerable<ReporteInfo> ListarReportes();
    Task<IEnumerable<Dictionary<string, object?>>> EjecutarAsync(ReporteRequest req);
    Task<byte[]> ExportarExcelAsync(ReporteRequest req);
    Task<byte[]> ExportarPdfAsync(ReporteRequest req);
    Task<IEnumerable<ComparativoSedeItem>> ComparativoSedesAsync(DateTime desde, DateTime hasta);
}

public class ReportesService : IReportesService
{
    private readonly IDbConnectionFactory _db;

    public ReportesService(IDbConnectionFactory db) => _db = db;

    private static readonly ReporteInfo[] _reportes =
    [
        new("stock_actual",            "Stock Actual",
            "Existencias actuales por artículo con estado de stock.", ["SKU","Articulo","Stock","StockMinimo","Estado"]),
        new("ventas_por_periodo",      "Ventas por Período",
            "Totales diarios de ventas NEXO y unidades vendidas por Visions POS.", ["Fecha","TotalNEXO","FacturasNEXO","TotalVisions","UnidadesVisions"]),
        new("ventas_por_articulo",     "Ventas por Artículo",
            "Cantidad vendida por canal (NEXO y Visions) y valor total.", ["SKU","Articulo","CantidadNEXO","CantidadVisions","CantidadTotal","TotalFacturado"]),
        new("ventas_por_cliente",      "Ventas por Cliente",
            "Total facturado y documentos por cliente en el período (NEXO + Visions).", ["Cliente","NIT","TotalFacturado","NumDocumentos","UltimaFactura"]),
        new("top_articulos",           "Top Artículos",
            "Artículos más vendidos en el período combinando todos los canales.", ["SKU","Articulo","CantidadTotal","TotalFacturado","CanalPrincipal"]),
        new("articulos_sin_movimiento","Artículos sin Movimiento",
            "Artículos sin kardex desde el inicio del período.", ["SKU","Articulo","Stock","UltimoMovimiento","DiasParado"]),
        new("rotacion_inventario",     "Rotación de Inventario",
            "Velocidad de rotación y días de inventario por artículo.", ["SKU","Articulo","Stock","CantidadVendida","Rotacion","DiasInventario"]),
        new("clientes_todos",          "Todos los Clientes",
            "Lista completa de clientes con tipo y ciudad.", ["Cliente","NIT","Tipo","Ciudad","Responsable","Estado"]),
        new("clientes_nuevos",         "Clientes por Período",
            "Clientes registrados en el período con ciudad y tipo.", ["Cliente","NIT","Tipo","Ciudad","FechaRegistro"]),
        new("tickets_por_estado",      "Tickets por Estado/Prioridad",
            "Conteo de tickets agrupados por estado y prioridad.", ["Estado","Prioridad","Total"]),
        new("oportunidades_embudo",    "Embudo de Ventas",
            "Oportunidades activas por etapa con valor estimado.", ["Etapa","Total","ValorEstimado"]),
        new("nps_resumen",             "NPS por Período",
            "Puntuaciones de satisfacción promedio y distribución.", ["Mes","Anio","Promedio","Total","Promotores","Detractores"]),
        new("kardex_individual",       "Kardex por Artículo",
            "Movimientos de un artículo en el período. Busca por referencia o nombre.", ["Fecha","TipoMovimiento","Entrada","Salida","Saldo","CostoUnitario","Observacion"]),
    ];

    public IEnumerable<ReporteInfo> ListarReportes() => _reportes;

    public async Task<IEnumerable<Dictionary<string, object?>>> EjecutarAsync(ReporteRequest req)
    {
        using var con = _db.CreateConnection();
        var desde  = req.Desde  ?? DateTime.Today.AddMonths(-3);
        var hasta  = req.Hasta  ?? DateTime.Today;
        var limite = req.Limite ?? 500;
        var filtro = string.IsNullOrWhiteSpace(req.Filtro) ? (string?)null : req.Filtro;

        var sql = req.Tipo switch
        {
            "stock_actual" => @"
                SELECT TOP (@Limite) t.Referencia AS SKU, t.Nombre AS Articulo,
                    CAST(ISNULL(stk.Existencias, 0) AS DECIMAL(18,2)) AS Stock,
                    CAST(ISNULL(t.StockMinimo, 0) AS DECIMAL(18,2)) AS StockMinimo,
                    CASE WHEN ISNULL(stk.Existencias, 0) = 0 THEN 'Sin Stock'
                         WHEN ISNULL(stk.Existencias, 0) < ISNULL(t.StockMinimo, 0) THEN 'Bajo Stock'
                         ELSE 'OK' END AS Estado
                FROM Catalogo.Tarjetas t
                LEFT JOIN (
                    SELECT ArticuloID, SUM(CantidadActual) AS Existencias
                    FROM Inventario.InventarioStock
                    GROUP BY ArticuloID
                ) stk ON stk.ArticuloID = t.ArticuloID
                WHERE t.Estado = 1
                ORDER BY ISNULL(stk.Existencias, 0) ASC",

            "clientes_todos" => @"
                SELECT TOP (@Limite) c.Nombre AS Cliente, ISNULL(c.NIT,'') AS NIT,
                    ISNULL(c.TipoCliente,'') AS Tipo, ISNULL(c.Ciudad,'') AS Ciudad,
                    ISNULL(u.Nombres + ' ' + u.Apellidos,'') AS Responsable,
                    CASE WHEN c.Estado = 1 THEN 'Activo' ELSE 'Inactivo' END AS Estado
                FROM Crm.Clientes c
                LEFT JOIN Seguridad.Usuarios u ON u.UsuarioID = c.ResponsableID
                ORDER BY c.Nombre",

            "ventas_por_periodo" => @"
                SELECT TOP (@Limite) Fecha,
                    SUM(TotalNEXO)       AS TotalNEXO,
                    SUM(FacturasNEXO)    AS FacturasNEXO,
                    SUM(TotalVisions)    AS TotalVisions,
                    SUM(UnidadesVisions) AS UnidadesVisions
                FROM (
                    SELECT CAST(f.Fecha AS DATE) AS Fecha,
                        ISNULL(SUM(fl.Cantidad * fl.PrecioUnitario), 0) AS TotalNEXO,
                        COUNT(DISTINCT f.FacturaID)                      AS FacturasNEXO,
                        CAST(0 AS DECIMAL(18,2))                         AS TotalVisions,
                        CAST(0 AS DECIMAL(18,4))                         AS UnidadesVisions
                    FROM Facturacion.Facturas f
                    LEFT JOIN Facturacion.FacturaLineas fl ON fl.FacturaID = f.FacturaID
                    WHERE f.Fecha BETWEEN @Desde AND @Hasta
                      AND f.VisionsConfirmado = 0
                    GROUP BY CAST(f.Fecha AS DATE)
                    UNION ALL
                    SELECT CAST(e.FechaEventoOrigen AS DATE),
                        CAST(0 AS DECIMAL(18,2)),
                        0,
                        SUM(ISNULL(e.PrecioArticuloVisions, 0) * e.Cantidad),
                        SUM(e.Cantidad)
                    FROM Integracion.EventosEntrantes e
                    WHERE e.Procesado = 1 AND e.TipoEvento = 'VENTA'
                        AND e.TipDoc <> 'NOTA DEVOLUCION'
                        AND e.FechaEventoOrigen BETWEEN @Desde AND @Hasta
                    GROUP BY CAST(e.FechaEventoOrigen AS DATE)
                ) src
                GROUP BY Fecha
                ORDER BY Fecha DESC",

            "ventas_por_articulo" => @"
                SELECT TOP (@Limite)
                    a.Referencia AS SKU, a.Nombre AS Articulo,
                    CAST(ISNULL(nexo.CantidadNEXO, 0) AS DECIMAL(18,2))  AS CantidadNEXO,
                    CAST(ISNULL(vis.CantidadVisions, 0) AS DECIMAL(18,2)) AS CantidadVisions,
                    CAST(ISNULL(nexo.CantidadNEXO, 0) + ISNULL(vis.CantidadVisions, 0) AS DECIMAL(18,2)) AS CantidadTotal,
                    CAST(ISNULL(nexo.TotalNEXO, 0) + ISNULL(vis.TotalVisions, 0) AS DECIMAL(18,2)) AS TotalFacturado
                FROM Catalogo.Tarjetas a
                LEFT JOIN (
                    SELECT fl.ArticuloID,
                        SUM(fl.Cantidad)                     AS CantidadNEXO,
                        SUM(fl.Cantidad * fl.PrecioUnitario) AS TotalNEXO
                    FROM Facturacion.FacturaLineas fl
                    JOIN Facturacion.Facturas f ON f.FacturaID = fl.FacturaID
                    WHERE f.Fecha BETWEEN @Desde AND @Hasta
                      AND f.VisionsConfirmado = 0
                    GROUP BY fl.ArticuloID
                ) nexo ON nexo.ArticuloID = a.ArticuloID
                LEFT JOIN (
                    SELECT COALESCE(m.ArticuloID, t2.ArticuloID) AS ArticuloID,
                        SUM(e.Cantidad) AS CantidadVisions,
                        SUM(ISNULL(e.PrecioArticuloVisions, 0) * e.Cantidad) AS TotalVisions
                    FROM Integracion.EventosEntrantes e
                    LEFT JOIN Integracion.MapeoArticulos m
                        ON m.CodigoArticuloVisions = e.CodigoArticuloVisions AND m.CentroCostoID = e.CentroCostoID
                    LEFT JOIN Catalogo.Tarjetas t2 ON t2.Referencia = e.CodigoArticuloVisions
                    WHERE e.Procesado = 1 AND e.TipoEvento = 'VENTA'
                        AND e.TipDoc <> 'NOTA DEVOLUCION'
                        AND e.FechaEventoOrigen BETWEEN @Desde AND @Hasta
                    GROUP BY COALESCE(m.ArticuloID, t2.ArticuloID)
                ) vis ON vis.ArticuloID = a.ArticuloID
                WHERE a.Estado = 1 AND (nexo.ArticuloID IS NOT NULL OR vis.ArticuloID IS NOT NULL)
                ORDER BY CantidadTotal DESC",

            "ventas_por_cliente" => @"
                SELECT TOP (@Limite) Cliente, ISNULL(NIT,'') AS NIT,
                    SUM(TotalFacturado) AS TotalFacturado,
                    SUM(NumDocumentos)  AS NumDocumentos,
                    MAX(UltimaFactura)  AS UltimaFactura
                FROM (
                    SELECT c.Nombre AS Cliente, ISNULL(c.NIT,'') AS NIT,
                        ISNULL(SUM(fl.Cantidad * fl.PrecioUnitario), 0) AS TotalFacturado,
                        COUNT(DISTINCT f.FacturaID) AS NumDocumentos,
                        MAX(f.Fecha) AS UltimaFactura
                    FROM Facturacion.Facturas f
                    JOIN Crm.Clientes c ON c.ClienteID = f.ClienteID
                    LEFT JOIN Facturacion.FacturaLineas fl ON fl.FacturaID = f.FacturaID
                    WHERE f.Fecha BETWEEN @Desde AND @Hasta
                      AND f.VisionsConfirmado = 0
                    GROUP BY c.ClienteID, c.Nombre, c.NIT
                    UNION ALL
                    SELECT ISNULL(e.NombreCliente, 'CONSUMIDOR FINAL'),
                        ISNULL(e.NitCliente, ''),
                        SUM(ISNULL(e.PrecioArticuloVisions, 0) * e.Cantidad),
                        COUNT(DISTINCT e.NroDoc),
                        MAX(e.FechaEventoOrigen)
                    FROM Integracion.EventosEntrantes e
                    WHERE e.Procesado = 1 AND e.TipoEvento = 'VENTA'
                        AND e.TipDoc <> 'NOTA DEVOLUCION'
                        AND e.FechaEventoOrigen BETWEEN @Desde AND @Hasta
                    GROUP BY ISNULL(e.NombreCliente, 'CONSUMIDOR FINAL'), ISNULL(e.NitCliente, '')
                ) combined
                GROUP BY Cliente, NIT
                ORDER BY TotalFacturado DESC",

            "top_articulos" => @"
                SELECT TOP (@Limite)
                    a.Referencia AS SKU, a.Nombre AS Articulo,
                    CAST(ISNULL(nexo.Cantidad, 0) + ISNULL(vis.Cantidad, 0) AS DECIMAL(18,2)) AS CantidadTotal,
                    CAST(ISNULL(nexo.Total, 0) + ISNULL(vis.Total, 0) AS DECIMAL(18,2)) AS TotalFacturado,
                    CASE
                        WHEN ISNULL(nexo.Cantidad, 0) = 0 AND ISNULL(vis.Cantidad, 0) = 0 THEN 'Sin ventas'
                        WHEN ISNULL(vis.Cantidad, 0) >= ISNULL(nexo.Cantidad, 0) THEN 'POS Visions'
                        ELSE 'NEXO'
                    END AS CanalPrincipal
                FROM Catalogo.Tarjetas a
                LEFT JOIN (
                    SELECT fl.ArticuloID,
                        SUM(fl.Cantidad)                     AS Cantidad,
                        SUM(fl.Cantidad * fl.PrecioUnitario) AS Total
                    FROM Facturacion.FacturaLineas fl
                    JOIN Facturacion.Facturas f ON f.FacturaID = fl.FacturaID
                    WHERE f.Fecha BETWEEN @Desde AND @Hasta
                      AND f.VisionsConfirmado = 0
                    GROUP BY fl.ArticuloID
                ) nexo ON nexo.ArticuloID = a.ArticuloID
                LEFT JOIN (
                    SELECT COALESCE(m.ArticuloID, t2.ArticuloID) AS ArticuloID,
                        SUM(e.Cantidad) AS Cantidad,
                        SUM(ISNULL(e.PrecioArticuloVisions, 0) * e.Cantidad) AS Total
                    FROM Integracion.EventosEntrantes e
                    LEFT JOIN Integracion.MapeoArticulos m
                        ON m.CodigoArticuloVisions = e.CodigoArticuloVisions AND m.CentroCostoID = e.CentroCostoID
                    LEFT JOIN Catalogo.Tarjetas t2 ON t2.Referencia = e.CodigoArticuloVisions
                    WHERE e.Procesado = 1 AND e.TipoEvento = 'VENTA'
                        AND e.TipDoc <> 'NOTA DEVOLUCION'
                        AND e.FechaEventoOrigen BETWEEN @Desde AND @Hasta
                    GROUP BY COALESCE(m.ArticuloID, t2.ArticuloID)
                ) vis ON vis.ArticuloID = a.ArticuloID
                WHERE a.Estado = 1 AND (nexo.ArticuloID IS NOT NULL OR vis.ArticuloID IS NOT NULL)
                ORDER BY CantidadTotal DESC",

            "articulos_sin_movimiento" => @"
                SELECT TOP (@Limite)
                    t.Referencia AS SKU, t.Nombre AS Articulo,
                    CAST(ISNULL(SUM(stk.CantidadActual), 0) AS DECIMAL(18,2)) AS Stock,
                    MAX(k.Fecha) AS UltimoMovimiento,
                    ISNULL(DATEDIFF(DAY, MAX(k.Fecha), GETDATE()), 9999) AS DiasParado
                FROM Catalogo.Tarjetas t
                LEFT JOIN Kardex.KardexMovimientos k ON k.ArticuloID = t.ArticuloID
                LEFT JOIN Inventario.InventarioStock stk ON stk.ArticuloID = t.ArticuloID
                WHERE t.Estado = 1
                GROUP BY t.ArticuloID, t.Referencia, t.Nombre
                HAVING MAX(k.Fecha) < @Desde OR MAX(k.Fecha) IS NULL
                ORDER BY DiasParado DESC",

            "rotacion_inventario" => @"
                SELECT TOP (@Limite)
                    t.Referencia AS SKU, t.Nombre AS Articulo,
                    CAST(ISNULL(SUM(stk.CantidadActual), 0) AS DECIMAL(18,2)) AS Stock,
                    CAST(ISNULL(nexo.Cantidad, 0) + ISNULL(vis.Cantidad, 0) AS DECIMAL(18,2)) AS CantidadVendida,
                    CAST(CASE
                        WHEN ISNULL(SUM(stk.CantidadActual), 0) <= 0 THEN NULL
                        ELSE ROUND((ISNULL(nexo.Cantidad,0) + ISNULL(vis.Cantidad,0))
                             / NULLIF(SUM(stk.CantidadActual), 0), 2)
                    END AS DECIMAL(18,2)) AS Rotacion,
                    CASE
                        WHEN ISNULL(nexo.Cantidad,0) + ISNULL(vis.Cantidad,0) <= 0 THEN NULL
                        ELSE CAST(ROUND(
                            DATEDIFF(DAY, @Desde, @Hasta)
                            * ISNULL(SUM(stk.CantidadActual), 0)
                            / NULLIF(ISNULL(nexo.Cantidad,0) + ISNULL(vis.Cantidad,0), 0)
                        , 0) AS INT)
                    END AS DiasInventario
                FROM Catalogo.Tarjetas t
                LEFT JOIN Inventario.InventarioStock stk ON stk.ArticuloID = t.ArticuloID
                LEFT JOIN (
                    SELECT fl.ArticuloID, SUM(fl.Cantidad) AS Cantidad
                    FROM Facturacion.FacturaLineas fl
                    JOIN Facturacion.Facturas f ON f.FacturaID = fl.FacturaID
                    WHERE f.Fecha BETWEEN @Desde AND @Hasta
                      AND f.VisionsConfirmado = 0
                    GROUP BY fl.ArticuloID
                ) nexo ON nexo.ArticuloID = t.ArticuloID
                LEFT JOIN (
                    SELECT COALESCE(m.ArticuloID, t2.ArticuloID) AS ArticuloID, SUM(e.Cantidad) AS Cantidad
                    FROM Integracion.EventosEntrantes e
                    LEFT JOIN Integracion.MapeoArticulos m
                        ON m.CodigoArticuloVisions = e.CodigoArticuloVisions AND m.CentroCostoID = e.CentroCostoID
                    LEFT JOIN Catalogo.Tarjetas t2 ON t2.Referencia = e.CodigoArticuloVisions
                    WHERE e.Procesado = 1 AND e.TipoEvento = 'VENTA'
                        AND e.TipDoc <> 'NOTA DEVOLUCION'
                        AND e.FechaEventoOrigen BETWEEN @Desde AND @Hasta
                    GROUP BY COALESCE(m.ArticuloID, t2.ArticuloID)
                ) vis ON vis.ArticuloID = t.ArticuloID
                WHERE t.Estado = 1
                GROUP BY t.ArticuloID, t.Referencia, t.Nombre, nexo.Cantidad, vis.Cantidad
                ORDER BY Rotacion DESC",

            "clientes_nuevos" => @"
                SELECT TOP (@Limite) c.Nombre AS Cliente, ISNULL(c.NIT,'') AS NIT,
                    ISNULL(c.TipoCliente,'') AS Tipo, ISNULL(c.Ciudad,'') AS Ciudad,
                    ISNULL(c.FechaCreacion, c.FechaModificacion) AS FechaRegistro
                FROM Crm.Clientes c
                WHERE ISNULL(c.FechaCreacion, c.FechaModificacion) BETWEEN @Desde AND @Hasta
                ORDER BY ISNULL(c.FechaCreacion, c.FechaModificacion) DESC",

            "tickets_por_estado" => @"
                SELECT Estado, Prioridad, COUNT(*) AS Total
                FROM Soporte.Tickets
                WHERE FechaCreacion BETWEEN @Desde AND @Hasta
                GROUP BY Estado, Prioridad
                ORDER BY
                    CASE Estado WHEN 'ABIERTO' THEN 1 WHEN 'EN_PROGRESO' THEN 2 WHEN 'RESUELTO' THEN 3 ELSE 4 END,
                    CASE Prioridad WHEN 'CRITICA' THEN 1 WHEN 'ALTA' THEN 2 WHEN 'MEDIA' THEN 3 ELSE 4 END",

            "oportunidades_embudo" => @"
                SELECT Etapa, COUNT(*) AS Total, SUM(ISNULL(ValorEstimado,0)) AS ValorEstimado
                FROM Crm.Oportunidades
                WHERE Etapa NOT IN ('GANADA','PERDIDA')
                GROUP BY Etapa
                ORDER BY CASE Etapa
                    WHEN 'PROSPECCION' THEN 1 WHEN 'CALIFICACION' THEN 2
                    WHEN 'PROPUESTA' THEN 3 WHEN 'NEGOCIACION' THEN 4 ELSE 5 END",

            "nps_resumen" => @"
                SELECT YEAR(FechaRespuesta) AS Anio, MONTH(FechaRespuesta) AS Mes,
                    AVG(CAST(Puntuacion AS FLOAT)) AS Promedio,
                    COUNT(*) AS Total,
                    SUM(CASE WHEN Puntuacion >= 9 THEN 1 ELSE 0 END) AS Promotores,
                    SUM(CASE WHEN Puntuacion <= 6 THEN 1 ELSE 0 END) AS Detractores
                FROM Soporte.EncuestasNPS
                WHERE FechaRespuesta BETWEEN @Desde AND @Hasta
                GROUP BY YEAR(FechaRespuesta), MONTH(FechaRespuesta)
                ORDER BY Anio DESC, Mes DESC",

            "kardex_individual" => @"
                SELECT TOP (@Limite)
                    CAST(k.Fecha AS DATE) AS Fecha,
                    tm.Nombre AS TipoMovimiento,
                    CASE WHEN k.Cantidad > 0 THEN CAST(k.Cantidad AS DECIMAL(18,4)) ELSE CAST(0 AS DECIMAL(18,4)) END AS Entrada,
                    CASE WHEN k.Cantidad < 0 THEN CAST(ABS(k.Cantidad) AS DECIMAL(18,4)) ELSE CAST(0 AS DECIMAL(18,4)) END AS Salida,
                    CAST(ISNULL(k.CantidadSaldo, 0) AS DECIMAL(18,4)) AS Saldo,
                    CAST(k.CostoUnitario AS DECIMAL(18,4)) AS CostoUnitario,
                    ISNULL(k.ObservacionDetallada, '') AS Observacion
                FROM Kardex.KardexMovimientos k
                JOIN Catalogo.Tarjetas a ON a.ArticuloID = k.ArticuloID
                JOIN Kardex.TiposMovimientoKardex tm ON tm.TipoMovID = k.TipoMovID
                WHERE k.Fecha BETWEEN @Desde AND @Hasta
                  AND (@Filtro IS NULL OR a.Referencia LIKE '%' + @Filtro + '%' OR a.Nombre LIKE '%' + @Filtro + '%')
                ORDER BY k.Fecha ASC, k.KardexID ASC",

            _ => throw new ArgumentException($"Tipo de reporte no reconocido: {req.Tipo}")
        };

        var rows = await con.QueryAsync(sql, new { Desde = desde, Hasta = hasta, Limite = limite, Filtro = filtro });
        return rows.Select(r =>
        {
            var dict = new Dictionary<string, object?>();
            foreach (var prop in (IDictionary<string, object>)r)
                dict[prop.Key] = prop.Value is DBNull ? null : prop.Value;
            return dict;
        });
    }

    public async Task<IEnumerable<ComparativoSedeItem>> ComparativoSedesAsync(DateTime desde, DateTime hasta)
    {
        const string sql = @"
            SELECT
                cc.CentroCostoID,
                cc.Nombre                                               AS CentroCosto,
                CAST(ISNULL(v.TotalVentasNeto,  0) AS DECIMAL(18,2))   AS TotalVentasNeto,
                ISNULL(v.CantidadFacturas, 0)                          AS CantidadFacturas,
                CAST(ISNULL(e.TotalEntradas,    0) AS DECIMAL(18,2))   AS TotalEntradas,
                CAST(ISNULL(e.CantidadEntradas, 0) AS DECIMAL(18,4))   AS CantidadEntradas,
                CAST(ISNULL(s.StockValorActual, 0) AS DECIMAL(18,2))   AS StockValorActual
            FROM Organizacion.CentrosCosto cc
            LEFT JOIN (
                SELECT f.CentroCostoID,
                       SUM(fl.Cantidad * fl.PrecioUnitario) AS TotalVentasNeto,
                       COUNT(DISTINCT f.FacturaID)           AS CantidadFacturas
                FROM Facturacion.Facturas f
                JOIN Facturacion.FacturaLineas fl ON fl.FacturaID = f.FacturaID
                WHERE f.Fecha >= @Desde AND f.Fecha < DATEADD(DAY, 1, @Hasta)
                  AND f.TipDoc IN ('FACTURA','REMISION')
                GROUP BY f.CentroCostoID
            ) v ON v.CentroCostoID = cc.CentroCostoID
            LEFT JOIN (
                SELECT km.CentroCostoID,
                       SUM(ABS(km.Cantidad) * km.CostoUnitario) AS TotalEntradas,
                       SUM(ABS(km.Cantidad))                    AS CantidadEntradas
                FROM Kardex.KardexMovimientos km
                JOIN Kardex.TiposMovimientoKardex tm ON tm.TipoMovID = km.TipoMovID AND tm.Codigo = 'ENTRADA_OC'
                WHERE km.Fecha >= @Desde AND km.Fecha < DATEADD(DAY, 1, @Hasta)
                GROUP BY km.CentroCostoID
            ) e ON e.CentroCostoID = cc.CentroCostoID
            LEFT JOIN (
                SELECT b.CentroCostoID,
                       SUM(ist.CantidadActual * ist.CostoUnitarioLote) AS StockValorActual
                FROM Inventario.InventarioStock ist
                JOIN Inventario.Bodegas b ON b.BodegaID = ist.BodegaID
                GROUP BY b.CentroCostoID
            ) s ON s.CentroCostoID = cc.CentroCostoID
            WHERE cc.Estado = 1
            ORDER BY cc.Nombre";

        using var con = _db.CreateConnection();
        return await con.QueryAsync<ComparativoSedeItem>(sql, new { Desde = desde, Hasta = hasta });
    }

    public async Task<byte[]> ExportarExcelAsync(ReporteRequest req)
    {
        var filas  = (await EjecutarAsync(req)).ToList();
        var info   = _reportes.FirstOrDefault(r => r.Tipo == req.Tipo);
        var desde  = req.Desde ?? DateTime.Today.AddMonths(-3);
        var hasta  = req.Hasta ?? DateTime.Today;
        var nombre = info?.Nombre ?? req.Tipo;

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(nombre.Length > 31 ? nombre[..31] : nombre);

        // ── Fila 1: título ───────────────────────────────────────────────
        var titleCell = ws.Cell(1, 1);
        titleCell.Value = nombre;
        titleCell.Style.Font.Bold     = true;
        titleCell.Style.Font.FontSize = 14;
        titleCell.Style.Font.FontColor = XLColor.FromArgb(37, 99, 235);

        // ── Fila 2: rango de fechas ──────────────────────────────────────
        ws.Cell(2, 1).Value = $"Período: {desde:dd/MM/yyyy}  —  {hasta:dd/MM/yyyy}";
        ws.Cell(2, 1).Style.Font.Italic = true;
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.FromArgb(100, 116, 139);

        // ── Fila 3: vacía (separador) ────────────────────────────────────

        const int dataStartRow = 4;   // headers en fila 4, datos desde fila 5

        if (filas.Count == 0)
        {
            ws.Cell(dataStartRow, 1).Value = "Sin datos para el período seleccionado.";
        }
        else
        {
            var headers = filas[0].Keys.ToList();
            for (int c = 0; c < headers.Count; c++)
            {
                var cell = ws.Cell(dataStartRow, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromArgb(37, 99, 235);
                cell.Style.Font.FontColor = XLColor.White;
            }

            // Combinar celdas de título y fecha sobre el ancho de los datos
            if (headers.Count > 1)
            {
                ws.Range(1, 1, 1, headers.Count).Merge();
                ws.Range(2, 1, 2, headers.Count).Merge();
            }

            for (int r = 0; r < filas.Count; r++)
            {
                var fila = filas[r];
                for (int c = 0; c < headers.Count; c++)
                {
                    var val  = fila[headers[c]];
                    var cell = ws.Cell(r + dataStartRow + 1, c + 1);
                    switch (val)
                    {
                        case decimal d:   cell.Value = d;   cell.Style.NumberFormat.Format = "#,##0.00"; break;
                        case double dbl:  cell.Value = dbl; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                        case int i:       cell.Value = i;   break;
                        case long l:      cell.Value = l;   break;
                        case DateTime dt: cell.Value = dt;  cell.Style.NumberFormat.Format = "yyyy-MM-dd"; break;
                        case null:        cell.Value = "";  break;
                        default:          cell.Value = val.ToString(); break;
                    }
                }
                if (r % 2 == 1)
                    ws.Row(r + dataStartRow + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(241, 245, 249);
            }

            ws.Columns().AdjustToContents();
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static readonly string AccentHex = "#2563EB";
    private static readonly string TextoHex  = "#1E293B";
    private static readonly string MutedHex  = "#64748B";
    private static readonly string StripeBg  = "#F8FAFC";
    private static readonly string HeaderBg  = "#2563EB";

    public async Task<byte[]> ExportarPdfAsync(ReporteRequest req)
    {
        var filas  = (await EjecutarAsync(req)).ToList();
        var info   = _reportes.FirstOrDefault(r => r.Tipo == req.Tipo);
        var desde  = req.Desde ?? DateTime.Today.AddMonths(-3);
        var hasta  = req.Hasta ?? DateTime.Today;
        var nombre = info?.Nombre ?? req.Tipo;

        var headers = filas.Count > 0
            ? filas[0].Keys.ToList()
            : (info?.Columnas?.ToList() ?? new List<string>());

        int colCount = headers.Count;
        bool landscape = colCount > 5;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontFamily("Arial").FontSize(8).FontColor(TextoHex));

                page.Header().Column(hdr =>
                {
                    hdr.Item().Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text(nombre)
                               .Bold().FontSize(14).FontColor(AccentHex);
                            col.Item().Text($"Período: {desde:dd/MM/yyyy}  —  {hasta:dd/MM/yyyy}")
                               .FontSize(9).FontColor(MutedHex).Italic();
                        });
                        row.ConstantItem(120).AlignRight().AlignMiddle()
                           .Text($"Generado: {DateTime.Today:dd/MM/yyyy}")
                           .FontSize(8).FontColor(MutedHex);
                    });
                    hdr.Item().PaddingTop(4).LineHorizontal(1).LineColor(AccentHex);
                });

                page.Content().PaddingTop(8).Column(col =>
                {
                    if (filas.Count == 0)
                    {
                        col.Item().Text("Sin datos para el período seleccionado.")
                           .FontColor(MutedHex).Italic();
                        return;
                    }

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(def =>
                        {
                            for (int c = 0; c < colCount; c++)
                                def.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            foreach (var h in headers)
                                header.Cell().Background(HeaderBg).Padding(4)
                                      .Text(h).Bold().FontSize(7).FontColor("#FFFFFF");
                        });

                        for (int r = 0; r < filas.Count; r++)
                        {
                            var fila = filas[r];
                            string rowBg = r % 2 == 1 ? StripeBg : "#FFFFFF";

                            foreach (var h in headers)
                            {
                                var val = fila.TryGetValue(h, out var v) ? v : null;
                                string txt = val switch
                                {
                                    null       => "-",
                                    DateTime d => d.ToString("dd/MM/yyyy"),
                                    decimal d  => d.ToString("N2"),
                                    double d   => d.ToString("N2"),
                                    int i      => i.ToString("N0"),
                                    long l     => l.ToString("N0"),
                                    _          => val.ToString() ?? ""
                                };

                                bool isNum = val is decimal or double or int or long;
                                var cell = table.Cell().Background(rowBg).Padding(3);
                                if (isNum)
                                    cell.AlignRight().Text(txt).FontSize(7);
                                else
                                    cell.Text(txt).FontSize(7);
                            }
                        }
                    });

                    col.Item().PaddingTop(8)
                       .AlignRight()
                       .Text($"{filas.Count} registros")
                       .FontSize(7).FontColor(MutedHex).Italic();
                });

                page.Footer().AlignCenter()
                    .Text(t =>
                    {
                        t.Span("Página ").FontSize(7).FontColor(MutedHex);
                        t.CurrentPageNumber().FontSize(7).FontColor(MutedHex);
                        t.Span(" de ").FontSize(7).FontColor(MutedHex);
                        t.TotalPages().FontSize(7).FontColor(MutedHex);
                    });
            });
        }).GeneratePdf();
    }
}
