namespace NexoApi.Features.Recetas.Dtos;

public record MaquinariaRecetaInput(int MaquinariaID, decimal? HorasEstimadasPorLote, string? Notas);

public record DetalleRecetaRequest(
    int InsumoID,
    decimal CantidadRequerida,
    decimal PorcentajeMermaEstandar,
    int? CentroTrabajoID,
    int Orden
);

public record CrearRecetaRequest(
    int ProductoTerminadoID,
    string NombreReceta,
    decimal CantidadRendimientoBase,
    List<DetalleRecetaRequest> Detalle,
    List<MaquinariaRecetaInput>? Maquinas = null
);

public record CrearNuevaVersionRequest(
    string NombreReceta,
    decimal CantidadRendimientoBase,
    List<DetalleRecetaRequest> Detalle,
    List<MaquinariaRecetaInput>? Maquinas = null
);

public record RecetaResumen(
    int RecetaID,
    int ProductoTerminadoID,
    string ProductoTerminado,
    string NombreReceta,
    int Version,
    decimal CantidadRendimientoBase,
    string UnidadRendimiento,
    bool Estado,
    decimal CostoEstimado       // costo por unidad de PT basado en CostoPromedio de insumos × merma
);

public record RecetasPageResponse(List<RecetaResumen> Items, int Total);

public record ImportarRecetasResult(int Creadas, int Omitidas, List<string> Errores);

public record RecetaDetalleItem(
    int RecetaDetalleID,
    int InsumoID,
    string Insumo,
    decimal CantidadRequerida,
    string Unidad,
    decimal PorcentajeMermaEstandar,
    int? CentroTrabajoID,
    int Orden
);

public record RecetaExportItem(
    int RecetaID,
    string ProductoTerminado,
    string NombreReceta,
    int Version,
    decimal CantidadRendimientoBase,
    string UnidadRendimiento,
    bool Estado,
    decimal CostoEstimado,
    List<RecetaDetalleItem> Insumos
);
