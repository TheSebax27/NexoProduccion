-- ============================================================
-- patch_marketplace_v2.sql
-- Mejoras Marketplace: cupones, WhatsApp, reserva stock,
-- descuento en pedido.
-- Idempotente — seguro ejecutar varias veces.
-- ============================================================

-- ── ConfiguracionTienda: campo WhatsApp ──────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Comercio.ConfiguracionTienda') AND name = 'WhatsApp'
)
BEGIN
    ALTER TABLE Comercio.ConfiguracionTienda ADD WhatsApp nvarchar(20) NULL;
    PRINT '[OK] Columna WhatsApp agregada a Comercio.ConfiguracionTienda.';
END
ELSE
    PRINT '[SKIP] Columna WhatsApp ya existe.';
GO

-- ── ConfiguracionTienda: campo WompiPrivateKey ───────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Comercio.ConfiguracionTienda') AND name = 'WompiPrivateKey'
)
BEGIN
    ALTER TABLE Comercio.ConfiguracionTienda ADD WompiPrivateKey nvarchar(120) NULL;
    PRINT '[OK] Columna WompiPrivateKey agregada a Comercio.ConfiguracionTienda.';
END
ELSE
    PRINT '[SKIP] Columna WompiPrivateKey ya existe.';
GO

-- ── Pedidos: descuento y cupón ───────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Comercio.Pedidos') AND name = 'Descuento'
)
BEGIN
    ALTER TABLE Comercio.Pedidos ADD Descuento decimal(18,2) NOT NULL DEFAULT 0;
    PRINT '[OK] Columna Descuento agregada a Comercio.Pedidos.';
END
ELSE
    PRINT '[SKIP] Columna Descuento ya existe.';

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Comercio.Pedidos') AND name = 'CuponID'
)
BEGIN
    ALTER TABLE Comercio.Pedidos ADD CuponID int NULL;
    PRINT '[OK] Columna CuponID agregada a Comercio.Pedidos.';
END
ELSE
    PRINT '[SKIP] Columna CuponID ya existe.';
GO

-- ── Comercio.Cupones ─────────────────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'Cupones'
)
BEGIN
    CREATE TABLE Comercio.Cupones (
        CuponID       int           IDENTITY(1,1) PRIMARY KEY,
        CentroCostoID int           NOT NULL REFERENCES Organizacion.CentrosCosto(CentroCostoID),
        Codigo        nvarchar(50)  NOT NULL,
        Descripcion   nvarchar(200) NULL,
        Tipo          nvarchar(10)  NOT NULL
            CONSTRAINT CHK_Cupones_Tipo CHECK (Tipo IN ('PORCENTAJE', 'VALOR')),
        Valor         decimal(18,2) NOT NULL,   -- % o monto fijo COP
        MontoMinimo   decimal(18,2) NOT NULL DEFAULT 0,  -- pedido mínimo para aplicar
        UsosMaximos   int           NULL,        -- NULL = ilimitado
        UsosActuales  int           NOT NULL DEFAULT 0,
        FechaDesde    date          NULL,
        FechaHasta    date          NULL,
        Activo        bit           NOT NULL DEFAULT 1,
        FechaCreacion datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UIX_Cupones_Codigo UNIQUE (CentroCostoID, Codigo)
    );

    CREATE INDEX IX_Cupones_CentroCosto ON Comercio.Cupones(CentroCostoID);
    PRINT '[OK] Tabla Comercio.Cupones creada.';
END
ELSE
    PRINT '[SKIP] Comercio.Cupones ya existe.';
GO

-- ── Comercio.Cupones: campo EsAutomatico ────────────────────
-- Los descuentos automáticos se aplican sin que el cliente ingrese código
IF EXISTS (
    SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'Cupones'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Comercio.Cupones') AND name = 'EsAutomatico')
    BEGIN
        ALTER TABLE Comercio.Cupones ADD EsAutomatico bit NOT NULL DEFAULT 0;
        PRINT '[OK] Columna EsAutomatico agregada a Comercio.Cupones.';
    END
    ELSE PRINT '[SKIP] Columna EsAutomatico ya existe.';

    -- Envío gratis como tipo adicional
    -- (el CHECK constraint anterior solo permite PORCENTAJE/VALOR — hay que recrearlo)
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CHK_Cupones_Tipo')
    BEGIN
        ALTER TABLE Comercio.Cupones DROP CONSTRAINT CHK_Cupones_Tipo;
        ALTER TABLE Comercio.Cupones ADD CONSTRAINT CHK_Cupones_Tipo
            CHECK (Tipo IN ('PORCENTAJE', 'VALOR', 'ENVIO_GRATIS'));
        PRINT '[OK] Constraint CHK_Cupones_Tipo actualizado con ENVIO_GRATIS.';
    END
END
GO

-- ── Catalogo.Tarjetas: columnas para Marketplace ────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Catalogo.Tarjetas') AND name = 'ImagenUrl'
)
BEGIN
    ALTER TABLE Catalogo.Tarjetas ADD ImagenUrl nvarchar(500) NULL;
    PRINT '[OK] Columna ImagenUrl agregada a Catalogo.Tarjetas.';
END
ELSE
    PRINT '[SKIP] Columna ImagenUrl ya existe.';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Catalogo.Tarjetas') AND name = 'TallaOpcionID'
)
BEGIN
    ALTER TABLE Catalogo.Tarjetas ADD TallaOpcionID int NULL;
    PRINT '[OK] Columna TallaOpcionID agregada a Catalogo.Tarjetas.';
END
ELSE
    PRINT '[SKIP] Columna TallaOpcionID ya existe.';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Catalogo.Tarjetas') AND name = 'ColorOpcionID'
)
BEGIN
    ALTER TABLE Catalogo.Tarjetas ADD ColorOpcionID int NULL;
    PRINT '[OK] Columna ColorOpcionID agregada a Catalogo.Tarjetas.';
END
ELSE
    PRINT '[SKIP] Columna ColorOpcionID ya existe.';
GO

PRINT '================================================';
PRINT 'patch_marketplace_v2.sql completado.';
PRINT '================================================';
GO
