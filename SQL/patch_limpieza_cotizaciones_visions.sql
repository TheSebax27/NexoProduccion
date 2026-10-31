-- ============================================================
-- LIMPIEZA NEXO: bloquear cotizaciones convertidas antes de Fix A (oct 2026)
-- Ejecutar en CADA BD cliente en 45.171.180.182\VISIONS (nexo_xxx)
-- NO tocar visionsdbl1
-- ============================================================

-- PASO 1 — DIAGNÓSTICO: ver qué cotizaciones se bloquearían
-- Muestra stagings TipDoc='COTIZACION' que el agente podría re-exportar
-- aunque ya existe una FACTURA equivalente en NEXO
SELECT
    f.FacturaID,
    f.TipDoc,
    f.Fecha,
    f.VisionsConfirmado,
    f.CentroCostoID,
    c.CotizacionID,
    c.Estado AS EstadoCotizacion
FROM Facturacion.Facturas f
LEFT JOIN Crm.Cotizaciones c ON c.FacturaID = f.FacturaID
WHERE f.TipDoc = 'COTIZACION'
  AND f.VisionsConfirmado = 0
  AND f.CentroCostoID IS NOT NULL
  AND NOT EXISTS (
    SELECT 1 FROM Facturacion.FacturasExportadasVisions fev
    WHERE fev.FacturaID = f.FacturaID AND fev.CentroCostoID = f.CentroCostoID)
ORDER BY f.Fecha DESC;

-- Revisar el resultado:
--  EstadoCotizacion = 'ACEPTADA' o NULL → cotizacion ya convertida o huerfana → bloquear
--  EstadoCotizacion = 'PENDIENTE' / 'ENVIADA' → cotizacion activa → NO bloquear (el WHERE la excluye)

-- PASO 2 — FIX: insertar en FacturasExportadasVisions para que el agente no las re-exporte
-- Solo afecta cotizaciones ACEPTADAS/RECHAZADAS/CANCELADAS o sin referencia activa
-- Cotizaciones pendientes de conversion quedan intactas (el NOT EXISTS las protege)
INSERT INTO Facturacion.FacturasExportadasVisions (FacturaID, CentroCostoID, FechaExportado)
SELECT f.FacturaID, f.CentroCostoID, GETDATE()
FROM Facturacion.Facturas f
WHERE f.TipDoc = 'COTIZACION'
  AND f.VisionsConfirmado = 0
  AND f.CentroCostoID IS NOT NULL
  AND NOT EXISTS (
    SELECT 1 FROM Facturacion.FacturasExportadasVisions fev
    WHERE fev.FacturaID = f.FacturaID AND fev.CentroCostoID = f.CentroCostoID)
  AND NOT EXISTS (
    -- Proteger cotizaciones que aun no han sido convertidas
    SELECT 1 FROM Crm.Cotizaciones c
    WHERE c.FacturaID = f.FacturaID
      AND c.Estado NOT IN ('ACEPTADA', 'RECHAZADA', 'CANCELADA'));

SELECT @@ROWCOUNT AS FilasBloqueadas;

-- RESULTADO ESPERADO:
--  FilasBloqueadas >= 0 → esas cotizaciones ya no reaparecen en la cola del agente
--  La FACTURA equivalente ya fue o será exportada por separado con TipDoc='FACTURA'
--  VISIONS mueve inventario una sola vez (solo al confirmar la FACTURA)
--  Las cotizaciones confirmadas en VISIONS (VisionsConfirmado=1) ya estaban seguras,
--  el fix las excluye automaticamente (WHERE f.VisionsConfirmado = 0)
