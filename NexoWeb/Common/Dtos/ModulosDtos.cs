namespace NexoWeb.Common.Dtos;

public record ModuloItem(
    int ModuloID, string Codigo, string Nombre, string? Ruta,
    int? ModuloPadreID, string? Icono, int Orden, bool EsGrupo);

public record ModuloVisibilidadItem(int ModuloID, string Codigo, string Nombre, bool? Visible, bool EsOverride = false);

public record ActualizarVisibilidadRolRequest(List<ItemVisibilidad> Items);
public record ActualizarVisibilidadUsuarioRequest(List<ItemVisibilidad> Items);
public record ItemVisibilidad(int ModuloID, bool? Visible);

public record RolDetalleItem(
    int RolID, string Nombre, string? Descripcion, bool Estado,
    int CantidadUsuarios, DateTime FechaCreacion);

public record CargoVinculadoItem(int CargoID, string Nombre, string? Departamento);

public record CrearRolRequest(string Nombre, string? Descripcion);
public record ActualizarRolRequest(string Nombre, string? Descripcion, bool Estado);

// ── Permisos de acción ────────────────────────────────────────────────────────

public class ModuloAccionesItem
{
    public int    ModuloID        { get; set; }
    public string Codigo          { get; set; } = "";
    public string Nombre          { get; set; } = "";
    public bool   Leer            { get; set; }
    public bool   Crear           { get; set; }
    public bool   Editar          { get; set; }
    public bool   Eliminar        { get; set; }
    public bool   Aprobar         { get; set; }
    public bool   EstaConfigurado { get; set; }
}

public record ModuloAccionesInput(int ModuloID, List<string> AccionesPermitidas);
public record ActualizarAccionesRolRequest(List<ModuloAccionesInput> Items);

// ── Auditoria de permisos ─────────────────────────────────────────────────────

public class AuditoriaPermisoItem
{
    public int      AuditoriaID   { get; set; }
    public int?     UsuarioID     { get; set; }
    public string?  NombreUsuario { get; set; }
    public string   Accion        { get; set; } = "";
    public string   EntidadTipo   { get; set; } = "";
    public int?     EntidadID     { get; set; }
    public string?  Detalle       { get; set; }
    public string?  IP            { get; set; }
    public DateTime FechaHora     { get; set; }
}

// ── Permisos efectivos por usuario ───────────────────────────────────────────

public class PermisoEfectivoItem
{
    public int    ModuloID             { get; set; }
    public string Codigo               { get; set; } = "";
    public string Nombre               { get; set; } = "";
    public bool   Visible              { get; set; }
    public string FuenteVis            { get; set; } = "default";
    public bool   Leer                 { get; set; }
    public bool   Crear                { get; set; }
    public bool   Editar               { get; set; }
    public bool   Eliminar             { get; set; }
    public bool   Aprobar              { get; set; }
    public bool   AccionesConfiguradas { get; set; }
    public string FuenteAcc            { get; set; } = "default";
}

// ── Plantillas de rol ─────────────────────────────────────────────────────────

public record PlantillaRolItem(string Id, string Nombre, string Descripcion);
public record AplicarPlantillaRequest(string PlantillaId);
