-- ============================================================
-- patch_comercio_v1.sql
-- Módulo Marketplace — NEXO ERP
-- Ejecutar en cada BD de cliente (nexoVisions, etc.)
-- ============================================================

-- ── Módulos en Seguridad.Modulos ─────────────────────────────
IF NOT EXISTS (SELECT 1 FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE')
    INSERT INTO Seguridad.Modulos (Codigo, Nombre, Ruta, ModuloPadreID, Icono, Orden, EsGrupo)
    VALUES ('MARKETPLACE', 'Marketplace', NULL, NULL, 'Storefront', 22, 1);

IF NOT EXISTS (SELECT 1 FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE.PEDIDOS')
    INSERT INTO Seguridad.Modulos (Codigo, Nombre, Ruta, ModuloPadreID, Icono, Orden, EsGrupo)
    VALUES ('MARKETPLACE.PEDIDOS', 'Pedidos Online', '/marketplace/pedidos',
            (SELECT ModuloID FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE'), NULL, 1, 0);

IF NOT EXISTS (SELECT 1 FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE.PRODUCTOS')
    INSERT INTO Seguridad.Modulos (Codigo, Nombre, Ruta, ModuloPadreID, Icono, Orden, EsGrupo)
    VALUES ('MARKETPLACE.PRODUCTOS', 'Productos Tienda', '/marketplace/productos',
            (SELECT ModuloID FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE'), NULL, 2, 0);

IF NOT EXISTS (SELECT 1 FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE.CONFIG')
    INSERT INTO Seguridad.Modulos (Codigo, Nombre, Ruta, ModuloPadreID, Icono, Orden, EsGrupo)
    VALUES ('MARKETPLACE.CONFIG', 'Configuración Tienda', '/marketplace/configuracion',
            (SELECT ModuloID FROM Seguridad.Modulos WHERE Codigo = 'MARKETPLACE'), NULL, 3, 0);

-- ── Schema ───────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'Comercio')
    EXEC('CREATE SCHEMA Comercio');

-- ── VisibleTienda en Catalogo.Tarjetas ───────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Catalogo.Tarjetas') AND name = 'VisibleTienda'
)
    ALTER TABLE Catalogo.Tarjetas ADD VisibleTienda bit NOT NULL DEFAULT 0;

-- ── Comercio.ConfiguracionTienda ─────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'ConfiguracionTienda'
)
BEGIN
    CREATE TABLE Comercio.ConfiguracionTienda (
        TiendaID        int           IDENTITY(1,1) PRIMARY KEY,
        CentroCostoID   int           NOT NULL UNIQUE
                                      REFERENCES Organizacion.CentrosCosto(CentroCostoID),
        NombreTienda    nvarchar(200) NOT NULL,
        LogoUrl         nvarchar(500) NULL,
        BannerUrl       nvarchar(500) NULL,
        ColorPrimario   nvarchar(7)   NOT NULL DEFAULT '#2563EB',
        -- Solo la public key va en BD; la private key va en appsettings (Wompi:PrivateKey)
        WompiPublicKey  nvarchar(200) NULL,
        BodegaID        int           NULL,   -- bodega de la que se muestra stock
        MostrarStock    bit           NOT NULL DEFAULT 1,
        PermiteRetiro   bit           NOT NULL DEFAULT 0, -- retiro en tienda física
        Activo          bit           NOT NULL DEFAULT 0,
        FechaCreacion   datetime2     NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

-- ── Comercio.Pedidos ─────────────────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'Pedidos'
)
BEGIN
    CREATE TABLE Comercio.Pedidos (
        PedidoID           int           IDENTITY(1,1) PRIMARY KEY,
        CentroCostoID      int           NOT NULL
                                         REFERENCES Organizacion.CentrosCosto(CentroCostoID),
        Fecha              datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
        Estado             nvarchar(30)  NOT NULL DEFAULT 'Pagado'
            CONSTRAINT CHK_Pedidos_Estado
            CHECK (Estado IN ('Pendiente','Pagado','Confirmado','Facturado','Despachado','Cancelado')),

        -- Datos capturados en checkout (snapshot; sin FK a Crm.Clientes porque puede ser cliente nuevo)
        ClienteNombre      nvarchar(200) NOT NULL,
        ClienteEmail       nvarchar(200) NOT NULL,
        ClienteTelefono    nvarchar(50)  NULL,
        ClienteDireccion   nvarchar(500) NULL,
        ClienteNIT         nvarchar(20)  NULL,  -- NULL = consumidor final

        -- Totales
        Subtotal           decimal(18,2) NOT NULL,
        Total              decimal(18,2) NOT NULL,

        -- Pago Wompi
        WompiReferencia    nvarchar(100) NULL,
        WompiTransaccionID nvarchar(100) NULL,
        MetodoPago         nvarchar(50)  NULL,  -- TARJETA / PSE / NEQUI / etc.

        -- Vinculación con factura NEXO (sin FK cross-schema, igual que patrón Crm→Facturacion)
        FacturaID          int           NULL,

        -- Despacho
        NumeroGuia         nvarchar(100) NULL,
        FechaDespacho      datetime2     NULL,
        TipoEntrega        nvarchar(20)  NOT NULL DEFAULT 'Domicilio'
            CONSTRAINT CHK_Pedidos_TipoEntrega CHECK (TipoEntrega IN ('Domicilio','Retiro')),

        Notas              nvarchar(1000) NULL,
        FechaModificacion  datetime2     NULL
    );

    CREATE INDEX IX_Pedidos_CentroCosto ON Comercio.Pedidos(CentroCostoID);
    CREATE INDEX IX_Pedidos_Estado      ON Comercio.Pedidos(Estado);
    CREATE INDEX IX_Pedidos_Fecha       ON Comercio.Pedidos(Fecha DESC);

    -- Evita duplicar un pedido si Wompi dispara el webhook dos veces
    CREATE UNIQUE INDEX UIX_Pedidos_WompiRef
        ON Comercio.Pedidos(WompiReferencia)
        WHERE WompiReferencia IS NOT NULL;
END

-- ── Comercio.PedidoLineas ────────────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'PedidoLineas'
)
BEGIN
    CREATE TABLE Comercio.PedidoLineas (
        LineaID        int            IDENTITY(1,1) PRIMARY KEY,
        PedidoID       int            NOT NULL REFERENCES Comercio.Pedidos(PedidoID),
        ArticuloID     int            NOT NULL REFERENCES Catalogo.Tarjetas(ArticuloID),
        -- Snapshot del nombre al momento del pedido (por si el artículo cambia de nombre)
        NombreArticulo nvarchar(300)  NOT NULL,
        Referencia     nvarchar(100)  NULL,
        Cantidad       decimal(18,4)  NOT NULL,
        PrecioUnitario decimal(18,2)  NOT NULL,
        Total          decimal(18,2)  NOT NULL
    );

    CREATE INDEX IX_PedidoLineas_Pedido ON Comercio.PedidoLineas(PedidoID);
END
