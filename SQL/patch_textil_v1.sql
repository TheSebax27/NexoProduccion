-- patch_textil_v1.sql
-- Ejecutar una sola vez en cada BD de cliente (nexoVisions, etc.)

-- 1. SistemaTextil en ConfiguracionEmpresa
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Organizacion.ConfiguracionEmpresa')
      AND name = 'SistemaTextil'
)
BEGIN
    ALTER TABLE Organizacion.ConfiguracionEmpresa
        ADD SistemaTextil bit NOT NULL DEFAULT 0;
    PRINT 'Columna SistemaTextil agregada.';
END
ELSE
    PRINT 'Columna SistemaTextil ya existe.';
GO

-- 2. Schema Textil
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'Textil')
BEGIN
    EXEC('CREATE SCHEMA Textil');
    PRINT 'Schema Textil creado.';
END
GO

-- 3. Ejes de variantes (Talla, Color, etc.)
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

    PRINT 'Tabla Textil.VarianteEjes creada con datos semilla.';
END
GO

-- 4. Opciones por eje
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

    PRINT 'Tabla Textil.VarianteOpciones creada con datos semilla.';
END
GO
