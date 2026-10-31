-- ============================================================
-- patch_price_tracking_v1.sql
-- Parte 1: ejecutar en visionsdbl1 (.\JONATHAN)
-- Parte 2: ejecutar en NEXO BD del cliente (45.171.180.182\VISIONS)
-- ============================================================

-- ── PARTE 1: [VISIONS: visionsdbl1] ─────────────────────────
-- Tabla de tracking de precios exportados por línea de venta.
-- Permite detectar cuando alguien edita el precio en Visions
-- después de que la venta ya fue exportada a NEXO.
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'NEXO_VentasExportadasPrecios')
CREATE TABLE dbo.NEXO_VentasExportadasPrecios (
    CENTROCOSTO smallint      NOT NULL,
    TIPDOC      varchar(40)   NOT NULL,
    NRODOC      varchar(20)   NOT NULL,
    ORDEN       int           NOT NULL,
    REFERENCIA  varchar(20)   NOT NULL,
    PRECIOREAL  decimal(18,4) NOT NULL CONSTRAINT DF_VentasExportadasPrecios_PRECIOREAL DEFAULT 0,
    CONSTRAINT PK_VentasExportadasPrecios
        PRIMARY KEY (CENTROCOSTO, TIPDOC, NRODOC, ORDEN, REFERENCIA)
)
GO

SELECT 'NEXO_VentasExportadasPrecios creada OK' AS Resultado
FROM sys.tables WHERE name = 'NEXO_VentasExportadasPrecios'
GO


-- ── PARTE 2: [NEXO: BD del cliente] ─────────────────────────
-- Ampliar constraint TipoEvento para aceptar AJUSTE_PRECIO.
-- El agente emite este tipo cuando detecta precio editado en Visions.
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_EventosEntrantes_TipoEvento')
BEGIN
    ALTER TABLE Integracion.EventosEntrantes DROP CONSTRAINT CK_EventosEntrantes_TipoEvento;
END
GO

ALTER TABLE Integracion.EventosEntrantes
    ADD CONSTRAINT CK_EventosEntrantes_TipoEvento
    CHECK (TipoEvento IN ('VENTA', 'AJUSTE_INVENTARIO', 'ENTRADA_COMPRA', 'AJUSTE_PRECIO'));
GO

SELECT 'Constraint CK_EventosEntrantes_TipoEvento actualizado OK' AS Resultado
FROM sys.check_constraints WHERE name = 'CK_EventosEntrantes_TipoEvento'
GO
