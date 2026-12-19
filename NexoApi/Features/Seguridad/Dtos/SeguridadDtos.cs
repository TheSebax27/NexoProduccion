namespace NexoApi.Features.Seguridad.Dtos;

// ── Modulos ──────────────────────────────────────────────────────────────────

public record ModuloItem(
    int ModuloID, string Codigo, string Nombre, string? Ruta,
    int? ModuloPadreID, string? Icono, int Orden, bool EsGrupo);

public class ModuloVisibilidadItem
{
    public int ModuloID { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public bool? Visible { get; set; }
    public bool EsOverride { get; set; }
}

public record ActualizarVisibilidadRolRequest(List<ItemVisibilidad> Items);
public record ActualizarVisibilidadUsuarioRequest(List<ItemVisibilidad> Items);
public record ItemVisibilidad(int ModuloID, bool? Visible); // null = eliminar override

// ── Roles ────────────────────────────────────────────────────────────────────

public class RolDetalleItem
{
    public int RolID { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public bool Estado { get; set; }
    public int CantidadUsuarios { get; set; }
    public DateTime FechaCreacion { get; set; }
    public List<CargoVinculadoItem> Cargos { get; set; } = [];
}

public record CargoVinculadoItem(int CargoID, string Nombre, string? Departamento);

public record CrearRolRequest(string Nombre, string? Descripcion);
public record ActualizarRolRequest(string Nombre, string? Descripcion, bool Estado);

// ── Permisos de acción ────────────────────────────────────────────────────────

public static class Acciones
{
    public const string Leer     = "Leer";
    public const string Crear    = "Crear";
    public const string Editar   = "Editar";
    public const string Eliminar = "Eliminar";
    public const string Aprobar  = "Aprobar";

    public static readonly string[] Todos = [Leer, Crear, Editar, Eliminar, Aprobar];
}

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
    // true cuando hay al menos una fila en PermisosAccion para este modulo+rol
    public bool   EstaConfigurado { get; set; }
}

// AccionesPermitidas vacío = eliminar toda restricción del módulo (default allow)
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
    public string FuenteVis            { get; set; } = "default"; // "usuario","rol","default"
    public bool   Leer                 { get; set; }
    public bool   Crear                { get; set; }
    public bool   Editar               { get; set; }
    public bool   Eliminar             { get; set; }
    public bool   Aprobar              { get; set; }
    public bool   AccionesConfiguradas { get; set; }
    public string FuenteAcc            { get; set; } = "default"; // "rol","default"
}

// ── Plantillas de rol ─────────────────────────────────────────────────────────

public record PlantillaRolItem(string Id, string Nombre, string Descripcion);
public record AplicarPlantillaRequest(string PlantillaId);
