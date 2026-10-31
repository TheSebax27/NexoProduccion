-- ============================================================
-- REPARACIÓN: FACTURA procesada cuando ya existía ENTREGA previa
-- Artículos afectados: REF 473 (1 ud) y REF 630 (2 uds)
-- EJECUTAR EN ORDEN:
--   1. PARTE 0 — diagnóstico (solo lectura)
--   2. PARTE 1 — reparación con COMMIT
-- ============================================================


-- ============================================================
-- PARTE 0 — DIAGNÓSTICO (sin transacción)
-- ============================================================

-- Movimientos Kardex de FACTURAs que ya tenían ENTREGA previa
SELECT
    km.KardexID,
    t.Referencia,
    t.Nombre,
    km.Cantidad,
    km.Fecha,
    ee_f.TipDoc,
    ee_f.NroDoc,
    ee_f.EventoEntranteID AS EventoFactura
FROM Integracion.EventosEntrantes ee_f
JOIN Kardex.KardexMovimientos km
    ON km.ObservacionDetallada LIKE N'%Evento #' + CAST(ee_f.EventoEntranteID AS NVARCHAR(20))
JOIN Catalogo.Tarjetas t ON t.ArticuloID = km.ArticuloID
WHERE ee_f.TipDoc = 'FACTURA'
  AND ee_f.Procesado = 1
  AND ee_f.CodigoArticuloVisions IN ('473', '630')
  AND EXISTS (
      SELECT 1 FROM Integracion.EventosEntrantes ee_e
      WHERE ee_e.CodigoArticuloVisions = ee_f.CodigoArticuloVisions
        AND ee_e.CentroCostoID         = ee_f.CentroCostoID
        AND ee_e.TipDoc                = 'ENTREGA'
        AND ee_e.Procesado             = 1
        AND ABS(DATEDIFF(day, ee_e.FechaEventoOrigen, ee_f.FechaEventoOrigen)) <= 3
  )
  AND km.Cantidad < 0;

-- Stock actual de los artículos afectados
SELECT t.Referencia, t.Nombre, b.Nombre AS Bodega, is_.CantidadActual
FROM Inventario.InventarioStock is_
JOIN Catalogo.Tarjetas t ON t.ArticuloID = is_.ArticuloID
JOIN Inventario.Bodegas b ON b.BodegaID = is_.BodegaID
WHERE t.Referencia IN ('473','630') AND is_.LoteID IS NULL;

-- ──────────────────────────────────────────────────────────────────
-- Si los números son correctos, ejecutar PARTE 1.
-- ──────────────────────────────────────────────────────────────────


-- ============================================================
-- PARTE 1 — REPARACIÓN
-- ============================================================

BEGIN TRANSACTION;

SELECT
    km.KardexID,
    km.ArticuloID,
    km.BodegaID,
    km.Cantidad,
    ee_f.EventoEntranteID,
    ee_f.FechaEventoOrigen
INTO #km_dup
FROM Integracion.EventosEntrantes ee_f
JOIN Kardex.KardexMovimientos km
    ON km.ObservacionDetallada LIKE N'%Evento #' + CAST(ee_f.EventoEntranteID AS NVARCHAR(20))
WHERE ee_f.TipDoc = 'FACTURA'
  AND ee_f.Procesado = 1
  AND ee_f.CodigoArticuloVisions IN ('473', '630')
  AND EXISTS (
      SELECT 1 FROM Integracion.EventosEntrantes ee_e
      WHERE ee_e.CodigoArticuloVisions = ee_f.CodigoArticuloVisions
        AND ee_e.CentroCostoID         = ee_f.CentroCostoID
        AND ee_e.TipDoc                = 'ENTREGA'
        AND ee_e.Procesado             = 1
        AND ABS(DATEDIFF(day, ee_e.FechaEventoOrigen, ee_f.FechaEventoOrigen)) <= 3
  )
  AND km.Cantidad < 0;

-- Revertir InventarioStock
UPDATE is_
SET
    is_.CantidadActual           = is_.CantidadActual + ABS(kd.Cantidad),
    is_.FechaUltimaActualizacion = SYSUTCDATETIME()
FROM Inventario.InventarioStock is_
JOIN #km_dup kd ON kd.ArticuloID = is_.ArticuloID AND kd.BodegaID = is_.BodegaID AND is_.LoteID IS NULL;

-- Eliminar Kardex duplicados
DELETE km
FROM Kardex.KardexMovimientos km
JOIN #km_dup kd ON kd.KardexID = km.KardexID;

-- Resumen
SELECT 'Kardex eliminados' AS Concepto, COUNT(*) AS N FROM #km_dup
UNION ALL
SELECT 'Unidades revertidas', ABS(SUM(Cantidad)) FROM #km_dup;

COMMIT;

DROP TABLE IF EXISTS #km_dup;
