-- Ampliar CHECK de EventosSalientes para incluir todos los tipos de movimiento de inventario.
-- Los tipos BAJA_INVENTARIO y AJUSTE_INVENTARIO ya eran generados por InventarioService
-- pero eran rechazados silenciosamente por este constraint. CONSUMO_INSUMO es nuevo.
-- Ejecutar en NEXO_ERP local y en producción (45.171.180.182\VISIONS, BD de cada cliente).
SET NOCOUNT ON;

ALTER TABLE Integracion.EventosSalientes DROP CONSTRAINT CK_EventosSalientes_TipoEvento;

ALTER TABLE Integracion.EventosSalientes ADD CONSTRAINT CK_EventosSalientes_TipoEvento CHECK (
    TipoEvento IN (
        'SINCRONIZAR_ARTICULO',
        'TRASPASO_RECIBIDO',
        'ENTRADA_PRODUCTO_TERMINADO',
        'BAJA_INVENTARIO',
        'AJUSTE_INVENTARIO',
        'ENTRADA_INVENTARIO',
        'CONSUMO_INSUMO',
        'RECEPCION_COMPRA'
    )
);

PRINT 'CHECK constraint CK_EventosSalientes_TipoEvento actualizado correctamente.';
GO
