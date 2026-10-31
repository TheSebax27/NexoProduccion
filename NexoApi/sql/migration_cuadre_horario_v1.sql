-- ============================================================
-- NEXO ERP: Módulo Cuadrar Horario v1
-- Ejecutar conectado a NEXO_ERP
-- ============================================================

-- Plantillas de optimización de horario
CREATE TABLE Rrhh.PlantillaHorario (
    PlantillaID   INT           IDENTITY PRIMARY KEY,
    Nombre        NVARCHAR(100) NOT NULL,
    EmpleadoID    INT           NULL REFERENCES Rrhh.Empleados(EmpleadoID),
    HorarioBaseID INT           NULL REFERENCES Rrhh.Horarios(HorarioID),
    Descripcion   NVARCHAR(500) NOT NULL DEFAULT '',
    CreadoEn      DATETIME2     NOT NULL DEFAULT GETDATE()
);

-- Restricciones / reglas de cada plantilla
CREATE TABLE Rrhh.RestriccionHorario (
    RestriccionID   INT           IDENTITY PRIMARY KEY,
    PlantillaID     INT           NOT NULL REFERENCES Rrhh.PlantillaHorario(PlantillaID) ON DELETE CASCADE,
    TipoRestriccion NVARCHAR(50)  NOT NULL,
    -- Tipos:
    -- SIEMPRE_LIBRE          {"DiaSemana":6}                           Siempre libre ese día de semana
    -- SIEMPRE_TRABAJA        {"DiaSemana":6}                           Siempre trabaja ese día de semana
    -- PRIMER_DIA_SEMANA_MES  {"DiaSemana":6}                           Trabaja el primer [día] de cada mes
    -- ULTIMO_DIA_SEMANA_MES  {"DiaSemana":6}                           Trabaja el último [día] de cada mes
    -- TURNO_DIA_SEMANA       {"DiaSemana":6,"Entrada":"08:00","Salida":"14:00"} Turno diferente ese día
    -- FECHA_TRABAJA          {"Fecha":"2026-12-25"}                    Trabaja en fecha específica
    -- FECHA_LIBRE            {"Fecha":"2026-12-25"}                    Libre en fecha específica
    -- MAX_DIAS_CONSECUTIVOS  {"Max":5}                                 Fuerza descanso al exceder racha
    -- MIN_HORAS_SEMANA       {"Horas":40}                              Alerta si semana queda bajo este mínimo
    -- MAX_HORAS_SEMANA       {"Horas":48}                              Alerta si semana excede este máximo
    Parametros    NVARCHAR(1000) NOT NULL DEFAULT '',
    Descripcion   NVARCHAR(200)  NOT NULL DEFAULT '',
    Activo        BIT            NOT NULL DEFAULT 1
);

-- Horarios generados
CREATE TABLE Rrhh.HorarioGenerado (
    HorarioGenID  INT           IDENTITY PRIMARY KEY,
    PlantillaID   INT           NULL REFERENCES Rrhh.PlantillaHorario(PlantillaID),
    Nombre        NVARCHAR(100) NOT NULL,
    EmpleadoID    INT           NULL REFERENCES Rrhh.Empleados(EmpleadoID),
    FechaDesde    DATE          NOT NULL,
    FechaHasta    DATE          NULL,
    Modo          NVARCHAR(20)  NOT NULL DEFAULT 'TEMPORAL', -- PERMANENTE/MES/ANO/TEMPORAL
    Estado        NVARCHAR(20)  NOT NULL DEFAULT 'GENERADO', -- GENERADO/APROBADO/ARCHIVADO
    TotalDias     INT           NOT NULL DEFAULT 0,
    DiasLibres    INT           NOT NULL DEFAULT 0,
    HorasTotales  DECIMAL(8,2)  NOT NULL DEFAULT 0,
    CreadoEn      DATETIME2     NOT NULL DEFAULT GETDATE()
);

-- Días individuales del horario generado
CREATE TABLE Rrhh.HorarioGeneradoDia (
    DiaID        INT           IDENTITY PRIMARY KEY,
    HorarioGenID INT           NOT NULL REFERENCES Rrhh.HorarioGenerado(HorarioGenID) ON DELETE CASCADE,
    Fecha        DATE          NOT NULL,
    HoraEntrada  TIME          NULL,
    HoraSalida   TIME          NULL,
    EsLibre      BIT           NOT NULL DEFAULT 0,
    EsExtra      BIT           NOT NULL DEFAULT 0,
    Nota         NVARCHAR(200) NOT NULL DEFAULT ''
);

CREATE INDEX IX_HorarioGenDia_HorarioGenID ON Rrhh.HorarioGeneradoDia (HorarioGenID);
CREATE INDEX IX_HorarioGenDia_Fecha        ON Rrhh.HorarioGeneradoDia (HorarioGenID, Fecha);
