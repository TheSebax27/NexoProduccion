-- Fix sp_PurgarVentasTestVisions: Facturas/Devoluciones tienen FK a Crm.Clientes,
-- deben borrarse ANTES que Crm.Clientes.
-- Ejecutar en hokma, nexoVisions, vecco (45.171.180.182\VISIONS, login sas)

IF OBJECT_ID('Integracion.sp_PurgarVentasTestVisions', 'P') IS NOT NULL
    DROP PROCEDURE Integracion.sp_PurgarVentasTestVisions;
GO

CREATE PROCEDURE Integracion.sp_PurgarVentasTestVisions
    @CentroCostoID INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    -- Kardex
    IF OBJECT_ID('Kardex.KardexMovimientos',          'U') IS NOT NULL EXEC('DELETE FROM Kardex.KardexMovimientos');
    IF OBJECT_ID('Kardex.BajasInventarioPerdidas',    'U') IS NOT NULL EXEC('DELETE FROM Kardex.BajasInventarioPerdidas');
    IF OBJECT_ID('Kardex.TraspasosDetalle',           'U') IS NOT NULL EXEC('DELETE FROM Kardex.TraspasosDetalle');
    IF OBJECT_ID('Kardex.Traspasos',                  'U') IS NOT NULL EXEC('DELETE FROM Kardex.Traspasos');

    -- Logistica (FK a Clientes y Tarjetas; antes que ambas)
    IF OBJECT_ID('Logistica.DespachoDetalle', 'U') IS NOT NULL EXEC('DELETE FROM Logistica.DespachoDetalle');
    IF OBJECT_ID('Logistica.Despachos',       'U') IS NOT NULL EXEC('DELETE FROM Logistica.Despachos');

    -- Planificacion / Proyectos
    IF OBJECT_ID('Planificacion.DemandaProyectada', 'U') IS NOT NULL EXEC('DELETE FROM Planificacion.DemandaProyectada');
    IF OBJECT_ID('Proyectos.Costos',                'U') IS NOT NULL EXEC('DELETE FROM Proyectos.Costos');

    -- Marketing combos (FK ComboID en FacturaLineas; antes que Facturas)
    IF OBJECT_ID('Marketing.ComboItems', 'U') IS NOT NULL EXEC('DELETE FROM Marketing.ComboItems');
    IF OBJECT_ID('Marketing.Combos',     'U') IS NOT NULL EXEC('DELETE FROM Marketing.Combos');

    -- Produccion (OrdenesProduccion tiene FK a Clientes; antes que Clientes)
    IF OBJECT_ID('Produccion.OrdenMaquinaria',          'U') IS NOT NULL EXEC('DELETE FROM Produccion.OrdenMaquinaria');
    IF OBJECT_ID('Produccion.OrdenEmpleado',            'U') IS NOT NULL EXEC('DELETE FROM Produccion.OrdenEmpleado');
    IF OBJECT_ID('Produccion.OrdenesProduccionConsumo', 'U') IS NOT NULL EXEC('DELETE FROM Produccion.OrdenesProduccionConsumo');
    DELETE FROM Produccion.OrdenesProduccion;

    -- CRM hijos (Cotizaciones tiene FK a Facturas; borrar antes que Facturas)
    DELETE FROM Crm.EjecucionesAutomatizacion;
    DELETE FROM Crm.Actividades;
    DELETE FROM Crm.CotizacionLineas;
    DELETE FROM Crm.Cotizaciones;
    DELETE FROM Crm.NotasLead;
    DELETE FROM Crm.Interacciones;
    DELETE FROM Crm.Contactos;
    DELETE FROM Crm.ClienteDocumentos;
    DELETE FROM Crm.LineasCredito;
    DELETE FROM Crm.Oportunidades;
    DELETE FROM Crm.Leads;

    -- Facturacion ANTES que Crm.Clientes (Facturas y Devoluciones tienen FK a Clientes)
    DELETE FROM Facturacion.DevolucionLineas;
    DELETE FROM Facturacion.Devoluciones;
    DELETE FROM Facturacion.Pagos;
    DELETE FROM Facturacion.FacturasExportadasVisions;
    DELETE FROM Facturacion.FacturaLineas;
    DELETE FROM Facturacion.Facturas;

    -- Clientes (ahora si, sin dependientes)
    DELETE FROM Crm.Clientes;

    -- Compras
    DELETE FROM Compras.OrdenesCompraDetalle;
    DELETE FROM Compras.OrdenesCompra;

    -- Marketing campanas
    IF OBJECT_ID('Marketing.Campanas', 'U') IS NOT NULL EXEC('DELETE FROM Marketing.Campanas');

    -- Integracion
    DELETE FROM Integracion.EventosEntrantes;
    DELETE FROM Integracion.EventosSalientes;
    IF OBJECT_ID('Integracion.PendientesLimpiezaVisions',  'U') IS NOT NULL EXEC('DELETE FROM Integracion.PendientesLimpiezaVisions');
    IF OBJECT_ID('Integracion.InventarioReportadoVisions', 'U') IS NOT NULL EXEC('DELETE FROM Integracion.InventarioReportadoVisions');

    -- Inventario
    DELETE FROM Inventario.InventarioStock;
    IF OBJECT_ID('Inventario.Lotes', 'U') IS NOT NULL EXEC('DELETE FROM Inventario.Lotes');

    -- Catalogo relaciones (antes de Tarjetas padre)
    DELETE FROM Integracion.MapeoArticulos;
    IF OBJECT_ID('Catalogo.ArticuloAdicionales', 'U') IS NOT NULL EXEC('DELETE FROM Catalogo.ArticuloAdicionales');
    IF OBJECT_ID('Catalogo.ArticuloEsAdicional', 'U') IS NOT NULL EXEC('DELETE FROM Catalogo.ArticuloEsAdicional');
    IF OBJECT_ID('Auditoria.HistorialPrecios',   'U') IS NOT NULL EXEC('DELETE FROM Auditoria.HistorialPrecios');
    IF OBJECT_ID('Catalogo.ArticuloProveedor',   'U') IS NOT NULL EXEC('DELETE FROM Catalogo.ArticuloProveedor');
    DELETE FROM Catalogo.Tarjetas;

    -- Proveedores
    DELETE FROM Catalogo.Proveedores;

    -- Reset flag
    UPDATE Integracion.AgentesSync
    SET PurgaVisionsRequerida = 0
    WHERE CentroCostoID = @CentroCostoID;

    COMMIT TRANSACTION;

    SELECT 1 AS PurgaCompletada;
END;
GO

PRINT 'purga_patch aplicado OK';
