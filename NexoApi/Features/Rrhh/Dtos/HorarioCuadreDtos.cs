namespace NexoApi.Features.Rrhh.Dtos;

// ---- Plantillas ----

public record PlantillaHorarioItem(
    int PlantillaID,
    string Nombre,
    int? EmpleadoID,
    string? EmpleadoNombre,
    int? HorarioBaseID,
    string? HorarioBaseNombre,
    string Descripcion,
    List<RestriccionHorarioItem> Restricciones
);

public record RestriccionHorarioItem(
    int RestriccionID,
    string TipoRestriccion,
    string Parametros,
    string Descripcion,
    bool Activo
);

public record CrearPlantillaRequest(
    string Nombre,
    int? EmpleadoID,
    int? HorarioBaseID,
    string Descripcion
);

public record AgregarRestriccionRequest(
    string TipoRestriccion,
    string Parametros,
    string Descripcion
);

// ---- Generados ----

public record GenerarHorarioRequest(
    string Nombre,
    string Modo,       // PERMANENTE | MES | ANO | TEMPORAL
    DateTime FechaDesde,
    DateTime? FechaHasta,
    int? EmpleadoID = null   // override plantilla.EmpleadoID para plantillas genéricas
);

public record HorarioGeneradoResumen(
    int HorarioGenID,
    string Nombre,
    int? EmpleadoID,
    string? EmpleadoNombre,
    DateTime FechaDesde,
    DateTime? FechaHasta,
    string Modo,
    string Estado,
    int TotalDias,
    int DiasLibres,
    decimal HorasTotales,
    DateTime CreadoEn
);

public record HorarioGeneradoDiaItem(
    int DiaID,
    DateTime Fecha,
    int DiaSemana,
    string NombreDia,
    string? HoraEntrada,
    string? HoraSalida,
    bool EsLibre,
    bool EsExtra,
    string Nota,
    decimal HorasTrabajadas
);

public record HorarioGeneradoDetalle(
    HorarioGeneradoResumen Cabecera,
    List<HorarioGeneradoDiaItem> Dias
);

public record CambiarEstadoHorarioRequest(string Estado);

// ---- Generación masiva ----

public record GenerarMasivoRequest(
    string NombreBase,   // se sufija con " — Empleado" por cada empleado
    string Modo,
    DateTime FechaDesde,
    DateTime? FechaHasta
);

public record GenerarMasivoResultado(int EmpleadoID, string Empleado, bool Exito, string? Error, int? HorarioGenID);

public record GenerarMasivoResponse(int Total, int Exitosos, int Fallidos, List<GenerarMasivoResultado> Resultados);

// ---- Validación y preview ----

public record AdvertenciaHorario(string Tipo, string Mensaje);

public record ValidacionHorarioResult(bool TieneConflictos, List<AdvertenciaHorario> Advertencias);

public record PreviewHorarioResult(HorarioGeneradoDetalle Detalle, List<AdvertenciaHorario> Advertencias);
