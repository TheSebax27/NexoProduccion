-- ============================================================
-- Migración: Cuadre de Horario (PlantillaHorario + HorarioGenerado)
-- Ejecutar en NEXO_ERP local antes de usar Gestión de Tiempo > Cuadrar Horario
-- sqlcmd -S DESKTOP-V83PQ7M\JONATHAN -d NEXO_ERP -i C:\Produccion\sql\migration_cuadre_horario_v1.sql
-- ============================================================
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

-- ── 1. Rrhh.PlantillaHorario ──────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name='PlantillaHorario' AND schema_id=SCHEMA_ID('Rrhh'))
BEGIN
    CREATE TABLE Rrhh.PlantillaHorario (
        PlantillaID     INT IDENTITY(1,1) PRIMARY KEY,
        Nombre          NVARCHAR(100) NOT NULL,
        EmpleadoID      INT NULL REFERENCES Rrhh.Empleados(EmpleadoID),
        HorarioBaseID   INT NULL REFERENCES Rrhh.Horarios(HorarioID),
        Descripcion     NVARCHAR(500) NOT NULL DEFAULT ''
    );
    PRINT '✓ Tabla Rrhh.PlantillaHorario creada.';
END
ELSE
    PRINT '! Rrhh.PlantillaHorario ya existe.';

-- ── 2. Rrhh.RestriccionHorario ────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name='RestriccionHorario' AND schema_id=SCHEMA_ID('Rrhh'))
BEGIN
    CREATE TABLE Rrhh.RestriccionHorario (
        RestriccionID    INT IDENTITY(1,1) PRIMARY KEY,
        PlantillaID      INT NOT NULL REFERENCES Rrhh.PlantillaHorario(PlantillaID) ON DELETE CASCADE,
        TipoRestriccion  NVARCHAR(50)  NOT NULL,
        Parametros       NVARCHAR(MAX) NOT NULL DEFAULT '{}',
        Descripcion      NVARCHAR(300) NOT NULL DEFAULT '',
        Activo           BIT NOT NULL DEFAULT 1
    );
    PRINT '✓ Tabla Rrhh.RestriccionHorario creada.';
END
ELSE
    PRINT '! Rrhh.RestriccionHorario ya existe.';

-- ── 3. Rrhh.HorarioGenerado ───────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name='HorarioGenerado' AND schema_id=SCHEMA_ID('Rrhh'))
BEGIN
    CREATE TABLE Rrhh.HorarioGenerado (
        HorarioGenID    INT IDENTITY(1,1) PRIMARY KEY,
        PlantillaID     INT NULL REFERENCES Rrhh.PlantillaHorario(PlantillaID),
        Nombre          NVARCHAR(150) NOT NULL,
        EmpleadoID      INT NULL REFERENCES Rrhh.Empleados(EmpleadoID),
        FechaDesde      DATE NOT NULL,
        FechaHasta      DATE NULL,
        Modo            NVARCHAR(20) NOT NULL DEFAULT 'NORMAL',
        Estado          NVARCHAR(20) NOT NULL DEFAULT 'GENERADO',
        TotalDias       INT NOT NULL DEFAULT 0,
        DiasLibres      INT NOT NULL DEFAULT 0,
        HorasTotales    DECIMAL(8,2) NOT NULL DEFAULT 0,
        CreadoEn        DATETIME NOT NULL DEFAULT GETDATE()
    );
    PRINT '✓ Tabla Rrhh.HorarioGenerado creada.';
END
ELSE
    PRINT '! Rrhh.HorarioGenerado ya existe.';

-- ── 4. Rrhh.HorarioGeneradoDia ────────────────────────────
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name='HorarioGeneradoDia' AND schema_id=SCHEMA_ID('Rrhh'))
BEGIN
    CREATE TABLE Rrhh.HorarioGeneradoDia (
        DiaID           INT IDENTITY(1,1) PRIMARY KEY,
        HorarioGenID    INT NOT NULL REFERENCES Rrhh.HorarioGenerado(HorarioGenID) ON DELETE CASCADE,
        Fecha           DATE NOT NULL,
        HoraEntrada     TIME NULL,
        HoraSalida      TIME NULL,
        EsLibre         BIT NOT NULL DEFAULT 0,
        EsExtra         BIT NOT NULL DEFAULT 0,
        Nota            NVARCHAR(200) NULL
    );
    CREATE INDEX IX_HorarioGeneradoDia_HorarioGenID ON Rrhh.HorarioGeneradoDia(HorarioGenID, Fecha);
    PRINT '✓ Tabla Rrhh.HorarioGeneradoDia creada.';
END
ELSE
    PRINT '! Rrhh.HorarioGeneradoDia ya existe.';

GO
PRINT '✓ Migration cuadre_horario_v1 completada.';
