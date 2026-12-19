-- Patch: ampliar CK_Facturas_TipDoc para incluir TIQUETE, ENTREGA, COTIZACION
-- Ejecutar en BD: cucharita  (45.171.180.182\VISIONS, login sas)
-- Fecha: 2026-10-31

ALTER TABLE [Facturacion].[Facturas] DROP CONSTRAINT [CK_Facturas_TipDoc];
GO

ALTER TABLE [Facturacion].[Facturas] WITH CHECK ADD CONSTRAINT [CK_Facturas_TipDoc] CHECK
(([TipDoc]='SEPARADOS' OR [TipDoc]='REMISION' OR [TipDoc]='PERDIDA INVENTARIO'
    OR [TipDoc]='ORDEN COMPRA' OR [TipDoc]='NOTA DEVOLUCION' OR [TipDoc]='NOTA DEBITO'
    OR [TipDoc]='GARANTIA' OR [TipDoc]='FACTURA' OR [TipDoc]='EGRESO'
    OR [TipDoc]='DEVOLUCION PROVEEDOR' OR [TipDoc]='TIQUETE' OR [TipDoc]='ENTREGA'
    OR [TipDoc]='COTIZACION'));
GO

-- Semilla CF-SYS si no existe (para fallback de clienteIdFactura)
IF NOT EXISTS (SELECT 1 FROM [Crm].[Clientes] WHERE [NIT] = 'CF-SYS')
    INSERT INTO [Crm].[Clientes] ([Nombre],[NIT],[TipoPersona],[TipoCliente],[FuenteContacto],[Estado])
    VALUES (N'CONSUMIDOR FINAL', N'CF-SYS', N'Natural', N'CLIENTE', N'SISTEMA', 1);
GO
