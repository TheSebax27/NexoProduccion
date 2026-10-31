namespace NexoApi.Features.Conocimiento.Dtos;

public record GrupoItem(int GrupoID, string Nombre, string? Descripcion, int Orden, bool Activo);
public record CrearGrupoRequest(string Nombre, string? Descripcion, int Orden);
public record ActualizarGrupoRequest(string Nombre, string? Descripcion, int Orden, bool Activo);

public record ArticuloItem(
    int ArticuloID, string Titulo, string Contenido, string Categoria,
    string? Tags, int? GrupoID, string? GrupoNombre, int AutorID, string? AutorNombre,
    DateTime FechaCreacion, DateTime FechaActualizacion, bool Activo, int Vistas
);

public record ArticuloResumenItem(
    int ArticuloID, string Titulo, string Categoria, string? Tags,
    int? GrupoID, string? GrupoNombre,
    string? AutorNombre, DateTime FechaActualizacion, bool Activo, int Vistas,
    string? Contenido
);

public record CrearArticuloRequest(string Titulo, string Contenido, string Categoria, string? Tags, int? GrupoID);
public record ActualizarArticuloRequest(string Titulo, string Contenido, string Categoria, string? Tags, bool Activo, int? GrupoID);
