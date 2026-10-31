-- ============================================================
-- REPARACIÓN: cotizaciones procesadas como facturas
-- EJECUTAR EN ORDEN:
--   1. PARTE 0 — solo lectura, sin transacción
--      Revisa los resultados antes de continuar.
--   2. PARTE 1 — reparación con COMMIT
--      Ejecutar solo si los números de PARTE 0 son correctos.
-- ============================================================


-- ============================================================
-- PARTE 0 — DIAGNÓSTICO (solo lectura, sin transacción)
-- ============================================================

-- ── ¿Cuántos eventos cotización fueron procesados? ──────────
SELECT COUNT(*) AS EventosCotizacion
FROM Integracion.EventosEntrantes
WHERE TipDoc = 'COTIZACION' AND Procesado = 1;

-- ── ¿Cuántos movimientos Kardex hay que eliminar? ──────────
SELECT COUNT(*) AS MovimientosAEliminar
FROM Integracion.EventosEntrantes ee
JOIN Kardex.KardexMovimientos km
    ON km.ObservacionDetallada LIKE N'%Evento #' + CAST(ee.EventoEntranteID AS NVARCHAR(20))
WHERE ee.TipDoc = 'COTIZACION' AND ee.Procesado = 1;

-- ── Detalle artículo/bodega que se afecta en InventarioStock ─
SELECT
    t.Referencia, t.Nombre,
    b.Nombre AS Bodega,
    is_.CantidadActual AS StockActual,
    SUM(ABS(kc.Cantidad)) AS CantidadAReversar,
    is_.CantidadActual + SUM(ABS(kc.Cantidad)) AS StockResultante
FROM Integracion.EventosEntrantes ee
JOIN Kardex.KardexMovimientos kc
    ON kc.ObservacionDetallada LIKE N'%Evento #' + CAST(ee.EventoEntranteID AS NVARCHAR(20))
JOIN Inventario.InventarioStock is_
    ON is_.ArticuloID = kc.ArticuloID AND is_.BodegaID = kc.BodegaID AND is_.LoteID IS NULL
JOIN Catalogo.Tarjetas t ON t.ArticuloID = kc.ArticuloID
JOIN Inventario.Bodegas b ON b.BodegaID = kc.BodegaID
WHERE ee.TipDoc = 'COTIZACION' AND ee.Procesado = 1
  AND kc.Cantidad < 0
  AND NOT EXISTS (
      SELECT 1 FROM Kardex.KardexMovimientos k2
      JOIN Kardex.TiposMovimientoKardex tm2 ON tm2.TipoMovID = k2.TipoMovID AND tm2.Codigo = 'AJU_INV'
      WHERE k2.ArticuloID = kc.ArticuloID AND k2.BodegaID = kc.BodegaID
        AND k2.Fecha > ee.FechaEventoOrigen
  )
GROUP BY t.Referencia, t.Nombre, b.Nombre, is_.CantidadActual
ORDER BY t.Nombre;

-- ── ¿Cuántas facturas tienen StockDescontado=1 siendo cotización? ─
SELECT COUNT(*) AS FacturasACortegir
FROM Facturacion.Facturas
WHERE TipDoc = 'COTIZACION' AND StockDescontado = 1;

-- ──────────────────────────────────────────────────────────────────
-- Si los números anteriores parecen correctos, ejecutar PARTE 1.
-- ──────────────────────────────────────────────────────────────────


-- ============================================================
-- PARTE 1 — REPARACIÓN (ejecutar después de verificar PARTE 0)
-- ============================================================

BEGIN TRANSACTION;

-- Tabla temporal con los movimientos Kardex de cotizaciones
SELECT
    km.KardexID,
    km.ArticuloID,
    km.BodegaID,
    km.Cantidad,
    km.TipoMovID,
    km.CentroCostoID,
    ee.EventoEntranteID,
    ee.FechaEventoOrigen,
    ee.Cantidad AS CantidadEvento
INTO #km_cot
FROM Integracion.EventosEntrantes ee
JOIN Kardex.KardexMovimientos km
    ON km.ObservacionDetallada LIKE N'%Evento #' + CAST(ee.EventoEntranteID AS NVARCHAR(20))
WHERE ee.TipDoc    = 'COTIZACION'
  AND ee.Procesado = 1;

-- Paso 1: revertir InventarioStock (solo salidas sin ajuste físico posterior)
UPDATE is_
SET
    is_.CantidadActual           = is_.CantidadActual + ABS(kc.Cantidad),
    is_.FechaUltimaActualizacion = SYSUTCDATETIME()
FROM Inventario.InventarioStock is_
JOIN #km_cot kc ON kc.ArticuloID = is_.ArticuloID AND kc.BodegaID = is_.BodegaID AND is_.LoteID IS NULL
WHERE kc.Cantidad < 0
  AND NOT EXISTS (
      SELECT 1 FROM Kardex.KardexMovimientos k2
      JOIN Kardex.TiposMovimientoKardex tm2 ON tm2.TipoMovID = k2.TipoMovID AND tm2.Codigo = 'AJU_INV'
      WHERE k2.ArticuloID = kc.ArticuloID AND k2.BodegaID = kc.BodegaID
        AND k2.Fecha > kc.FechaEventoOrigen
  );

-- Paso 2: revertir InventarioReportadoVisions
UPDATE irv
SET
    irv.CantidadVendidaAcumulada = irv.CantidadVendidaAcumulada - grp.Total,
    irv.UltimaActualizacion      = SYSUTCDATETIME()
FROM Integracion.InventarioReportadoVisions irv
JOIN (
    SELECT kc.ArticuloID, kc.CentroCostoID, SUM(kc.CantidadEvento) AS Total
    FROM #km_cot kc
    JOIN Kardex.TiposMovimientoKardex tm ON tm.TipoMovID = kc.TipoMovID AND tm.Codigo = 'SALIDA_VENTA_VISIONS'
    GROUP BY kc.ArticuloID, kc.CentroCostoID
) grp ON grp.ArticuloID = irv.ArticuloID AND grp.CentroCostoID = irv.CentroCostoID;

-- Paso 3: eliminar movimientos Kardex de cotizaciones
DELETE km
FROM Kardex.KardexMovimientos km
JOIN #km_cot kc ON kc.KardexID = km.KardexID;

-- Paso 4: corregir StockDescontado en Facturas de cotizaciones
UPDATE Facturacion.Facturas
SET StockDescontado = 0
WHERE TipDoc = 'COTIZACION' AND StockDescontado = 1;

-- Resumen final
SELECT 'Kardex eliminados'       AS Concepto, COUNT(*)  AS N FROM #km_cot
UNION ALL
SELECT 'Stock revertido filas',    COUNT(DISTINCT ArticuloID) FROM #km_cot WHERE Cantidad < 0
UNION ALL
SELECT 'Facturas corregidas',      COUNT(*) FROM Facturacion.Facturas WHERE TipDoc='COTIZACION' AND StockDescontado=0;

COMMIT;

DROP TABLE IF EXISTS #km_cot;
