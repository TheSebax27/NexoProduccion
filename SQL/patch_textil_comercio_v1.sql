-- ============================================================
-- patch_textil_comercio_v1.sql
-- Módulo Textil + Módulo Marketplace — NEXO ERP
-- Ejecutar en cada BD de cliente (nexoVisions, etc.)
-- Idempotente: seguro ejecutar varias veces
-- ============================================================

-- ════════════════════════════════════════════════════════════
-- PARTE 1 — MÓDULO TEXTIL
-- ════════════════════════════════════════════════════════════

-- 1.1 Columna SistemaTextil
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Organizacion.ConfiguracionEmpresa')
      AND name = 'SistemaTextil'
)
BEGIN
    ALTER TABLE Organizacion.ConfiguracionEmpresa
        ADD SistemaTextil bit NOT NULL DEFAULT 0;
    PRINT '[OK] Columna SistemaTextil agregada.';
END
ELSE
    PRINT '[SKIP] Columna SistemaTextil ya existe.';
GO

-- 1.2 Schema Textil
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'Textil')
BEGIN
    EXEC('CREATE SCHEMA Textil');
    PRINT '[OK] Schema Textil creado.';
END
ELSE
    PRINT '[SKIP] Schema Textil ya existe.';
GO

-- 1.3 Ejes de variantes
IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID('Textil.VarianteEjes') AND type = 'U')
BEGIN
    CREATE TABLE Textil.VarianteEjes (
        EjeID   int           IDENTITY(1,1) PRIMARY KEY,
        Nombre  nvarchar(50)  NOT NULL,
        Orden   int           NOT NULL DEFAULT 0,
        Activo  bit           NOT NULL DEFAULT 1
    );

    INSERT INTO Textil.VarianteEjes (Nombre, Orden) VALUES
        ('Talla', 1),
        ('Color', 2);

    PRINT '[OK] Tabla Textil.VarianteEjes creada.';
END
ELSE
    PRINT '[SKIP] Textil.VarianteEjes ya existe.';
GO

-- 1.4 Opciones por eje
IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID('Textil.VarianteOpciones') AND type = 'U')
BEGIN
    CREATE TABLE Textil.VarianteOpciones (
        OpcionID  int           IDENTITY(1,1) PRIMARY KEY,
        EjeID     int           NOT NULL REFERENCES Textil.VarianteEjes(EjeID),
        Valor     nvarchar(50)  NOT NULL,
        Codigo    nvarchar(10)  NOT NULL,
        Orden     int           NOT NULL DEFAULT 0,
        Activo    bit           NOT NULL DEFAULT 1
    );

    -- Tallas (EjeID = 1)
    INSERT INTO Textil.VarianteOpciones (EjeID, Valor, Codigo, Orden) VALUES
        (1, 'XS',  'XS',  1),
        (1, 'S',   'S',   2),
        (1, 'M',   'M',   3),
        (1, 'L',   'L',   4),
        (1, 'XL',  'XL',  5),
        (1, 'XXL', 'XXL', 6),
        (1, '2XL', '2XL', 7),
        (1, '3XL', '3XL', 8);

    -- Colores (EjeID = 2)
    INSERT INTO Textil.VarianteOpciones (EjeID, Valor, Codigo, Orden) VALUES
        (2, 'Blanco',  'BL',  1),
        (2, 'Negro',   'NG',  2),
        (2, 'Gris',    'GR',  3),
        (2, 'Azul',    'AZ',  4),
        (2, 'Rojo',    'RJ',  5),
        (2, 'Verde',   'VD',  6),
        (2, 'Amarillo','AM',  7),
        (2, 'Rosado',  'RS',  8),
        (2, 'Naranja', 'NR',  9),
        (2, 'Morado',  'MR', 10),
        (2, 'Cafe',    'CF', 11),
        (2, 'Beige',   'BG', 12);

    PRINT '[OK] Tabla Textil.VarianteOpciones creada.';
END
ELSE
    PRINT '[SKIP] Textil.VarianteOpciones ya existe.';
GO

-- ════════════════════════════════════════════════════════════
-- PARTE 2 — MÓDULO MARKETPLACE
-- ════════════════════════════════════════════════════════════

-- 2.1 Schema Comercio
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'Comercio')
BEGIN
    EXEC('CREATE SCHEMA Comercio');
    PRINT '[OK] Schema Comercio creado.';
END
ELSE
    PRINT '[SKIP] Schema Comercio ya existe.';
GO

-- 2.2 Columna VisibleTienda en Catalogo.Tarjetas
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Catalogo.Tarjetas') AND name = 'VisibleTienda'
)
BEGIN
    ALTER TABLE Catalogo.Tarjetas ADD VisibleTienda bit NOT NULL DEFAULT 0;
    PRINT '[OK] Columna VisibleTienda agregada a Catalogo.Tarjetas.';
END
ELSE
    PRINT '[SKIP] Columna VisibleTienda ya existe.';
GO

-- 2.3 Comercio.ConfiguracionTienda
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
        BodegaID        int           NULL,
        MostrarStock    bit           NOT NULL DEFAULT 1,
        PermiteRetiro   bit           NOT NULL DEFAULT 0,
        Activo          bit           NOT NULL DEFAULT 0,
        FechaCreacion   datetime2     NOT NULL DEFAULT SYSUTCDATETIME()
    );
    PRINT '[OK] Tabla Comercio.ConfiguracionTienda creada.';
END
ELSE
    PRINT '[SKIP] Comercio.ConfiguracionTienda ya existe.';
GO

-- 2.4 Comercio.Pedidos
IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = 'Comercio' AND t.name = 'Pedidos'
)
BEGIN
    CREATE TABLE Comercio.Pedidos (
        PedidoID           int            IDENTITY(1,1) PRIMARY KEY,
        CentroCostoID      int            NOT NULL
                                          REFERENCES Organizacion.CentrosCosto(CentroCostoID),
        Fecha              datetime2      NOT NULL DEFAULT SYSUTCDATETIME(),
        Estado             nvarchar(30)   NOT NULL DEFAULT 'Pendiente'
            CONSTRAINT CHK_Pedidos_Estado
            CHECK (Estado IN ('Pendiente','Pagado','Confirmado','Facturado','Despachado','Cancelado')),

        -- Snapshot del cliente al momento del pedido
        ClienteNombre      nvarchar(200)  NOT NULL,
        ClienteEmail       nvarchar(200)  NOT NULL,
        ClienteTelefono    nvarchar(50)   NULL,
        ClienteDireccion   nvarchar(500)  NULL,
        ClienteNIT         nvarchar(20)   NULL,   -- NULL = consumidor final

        -- Totales
        Subtotal           decimal(18,2)  NOT NULL,
        Total              decimal(18,2)  NOT NULL,

        -- Pago Wompi
        WompiReferencia    nvarchar(100)  NULL,
        WompiTransaccionID nvarchar(100)  NULL,
        MetodoPago         nvarchar(50)   NULL,   -- TARJETA / PSE / NEQUI / etc.

        -- Vinculación con factura NEXO (sin FK cross-schema)
        FacturaID          int            NULL,

        -- Despacho
        NumeroGuia         nvarchar(100)  NULL,
        FechaDespacho      datetime2      NULL,
        TipoEntrega        nvarchar(20)   NOT NULL DEFAULT 'Domicilio'
            CONSTRAINT CHK_Pedidos_TipoEntrega CHECK (TipoEntrega IN ('Domicilio','Retiro')),

        Notas              nvarchar(1000) NULL,
        FechaModificacion  datetime2      NULL
    );

    CREATE INDEX IX_Pedidos_CentroCosto ON Comercio.Pedidos(CentroCostoID);
    CREATE INDEX IX_Pedidos_Estado      ON Comercio.Pedidos(Estado);
    CREATE INDEX IX_Pedidos_Fecha       ON Comercio.Pedidos(Fecha DESC);

    -- Idempotencia del webhook: Wompi puede disparar dos veces el mismo evento
    CREATE UNIQUE INDEX UIX_Pedidos_WompiRef
        ON Comercio.Pedidos(WompiReferencia)
        WHERE WompiReferencia IS NOT NULL;

    PRINT '[OK] Tabla Comercio.Pedidos creada.';
END
ELSE
    PRINT '[SKIP] Comercio.Pedidos ya existe.';
GO

-- 2.5 Comercio.PedidoLineas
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
        NombreArticulo nvarchar(300)  NOT NULL,  -- snapshot
        Referencia     nvarchar(100)  NULL,
        Cantidad       decimal(18,4)  NOT NULL,
        PrecioUnitario decimal(18,2)  NOT NULL,
        Total          decimal(18,2)  NOT NULL
    );

    CREATE INDEX IX_PedidoLineas_Pedido ON Comercio.PedidoLineas(PedidoID);
    PRINT '[OK] Tabla Comercio.PedidoLineas creada.';
END
ELSE
    PRINT '[SKIP] Comercio.PedidoLineas ya existe.';
GO

-- 2.6 Seeds en Seguridad.Modulos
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

PRINT '[OK] Seeds de Seguridad.Modulos para Marketplace aplicados.';
GO

-- ════════════════════════════════════════════════════════════
PRINT '================================================';
PRINT 'patch_textil_comercio_v1.sql completado.';
PRINT 'Verificar mensajes [OK] / [SKIP] arriba.';
PRINT '================================================';
GO
