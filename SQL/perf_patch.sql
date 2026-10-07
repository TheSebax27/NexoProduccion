-- Optimizaciones de performance NEXO ERP
-- Ejecutar en hokma, nexoVisions, vecco (45.171.180.182\VISIONS, login sas)
-- Ejecutar tambien en local (.\JONATHAN) si se quiere mejorar el ambiente de desarrollo

-- 1. MapeoArticulos: el NOT EXISTS en ArticulosFaltantes (ObtenerEstadoIntegracionAsync)
--    escanea la tabla entera por cada agente. Con miles de mapeos = O(n^2).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_MapeoArticulos_Articulo_CC_Estado' AND object_id = OBJECT_ID('Integracion.MapeoArticulos'))
    CREATE NONCLUSTERED INDEX [IX_MapeoArticulos_Articulo_CC_Estado]
    ON [Integracion].[MapeoArticulos] (ArticuloID, CentroCostoID, Estado);
GO

-- 2. EventosSalientes: ProcesadosHoy usa CAST(FechaEnvio AS DATE) pero el indice
--    existente (Estado, CentroCostoID) no incluye FechaEnvio -> key lookup por cada fila.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EventosSalientes_CC_Estado_FechaEnvio' AND object_id = OBJECT_ID('Integracion.EventosSalientes'))
    CREATE NONCLUSTERED INDEX [IX_EventosSalientes_CC_Estado_FechaEnvio]
    ON [Integracion].[EventosSalientes] (CentroCostoID, Estado, FechaEnvio)
    INCLUDE (TipoEvento);
GO

-- 3. EventosEntrantes: VentasHoy filtra (CentroCostoID, TipoEvento, Procesado, FechaRecepcion)
--    pero no existe un indice que cubra esa combinacion.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EventosEntrantes_CC_Tipo_Proc_Fecha' AND object_id = OBJECT_ID('Integracion.EventosEntrantes'))
    CREATE NONCLUSTERED INDEX [IX_EventosEntrantes_CC_Tipo_Proc_Fecha]
    ON [Integracion].[EventosEntrantes] (CentroCostoID, TipoEvento, Procesado, FechaRecepcion);
GO

-- 4. Tarjetas: TipoArticuloID sin indice -> scans completos al filtrar por tipo
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Tarjetas_TipoArticulo_Estado' AND object_id = OBJECT_ID('Catalogo.Tarjetas'))
    CREATE NONCLUSTERED INDEX [IX_Tarjetas_TipoArticulo_Estado]
    ON [Catalogo].[Tarjetas] (TipoArticuloID, Estado)
    INCLUDE (Nombre, Referencia, PPublico, CostoPromedio);
GO

PRINT 'perf_patch aplicado OK';
