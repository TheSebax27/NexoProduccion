using Dapper;
using NexoApi.Common.Data;
using NexoApi.Features.Conocimiento.Dtos;

namespace NexoApi.Features.Conocimiento;

public interface IConocimientoService
{
    Task<IEnumerable<ArticuloResumenItem>> ListarAsync(string? categoria, string? busqueda, int? grupoId);
    Task<ArticuloItem?> ObtenerAsync(int id);
    Task<int> CrearAsync(CrearArticuloRequest req, int autorId);
    Task ActualizarAsync(int id, ActualizarArticuloRequest req);
    Task EliminarAsync(int id);
    Task RegistrarVistaAsync(int id);
    Task<IEnumerable<string>> ListarCategoriasAsync();
    Task<IEnumerable<GrupoItem>> ListarGruposAsync();
    Task<int> CrearGrupoAsync(CrearGrupoRequest req);
    Task ActualizarGrupoAsync(int id, ActualizarGrupoRequest req);
    Task EliminarGrupoAsync(int id);
}

public class ConocimientoService : IConocimientoService
{
    private readonly IDbConnectionFactory _db;
    public ConocimientoService(IDbConnectionFactory db) => _db = db;

    public async Task<IEnumerable<ArticuloResumenItem>> ListarAsync(string? categoria, string? busqueda, int? grupoId)
    {
        using var con = _db.CreateConnection();
        const string sql = @"
            SELECT a.ArticuloID, a.Titulo, a.Categoria, a.Tags,
                   a.GrupoID, g.Nombre AS GrupoNombre,
                   ISNULL(u.Nombres + ' ' + u.Apellidos, '') AS AutorNombre,
                   a.FechaActualizacion, a.Activo, a.Vistas,
                   a.Contenido
            FROM Conocimiento.Articulos a
            JOIN Seguridad.Usuarios u ON u.UsuarioID = a.AutorID
            LEFT JOIN Conocimiento.Grupos g ON g.GrupoID = a.GrupoID AND g.Activo = 1
            WHERE a.Activo = 1
              AND (@Categoria IS NULL OR a.Categoria = @Categoria)
              AND (@GrupoID   IS NULL OR a.GrupoID   = @GrupoID)
              AND (@Busqueda  IS NULL OR a.Titulo    LIKE '%' + @Busqueda + '%'
                                     OR a.Tags       LIKE '%' + @Busqueda + '%'
                                     OR a.Contenido  LIKE '%' + @Busqueda + '%')
            ORDER BY a.FechaActualizacion DESC";
        return await con.QueryAsync<ArticuloResumenItem>(sql,
            new { Categoria = categoria, Busqueda = busqueda, GrupoID = grupoId });
    }

    public async Task<ArticuloItem?> ObtenerAsync(int id)
    {
        using var con = _db.CreateConnection();
        const string sql = @"
            SELECT a.ArticuloID, a.Titulo, a.Contenido, a.Categoria, a.Tags,
                   a.GrupoID, g.Nombre AS GrupoNombre,
                   a.AutorID, ISNULL(u.Nombres + ' ' + u.Apellidos, '') AS AutorNombre,
                   a.FechaCreacion, a.FechaActualizacion, a.Activo, a.Vistas
            FROM Conocimiento.Articulos a
            JOIN Seguridad.Usuarios u ON u.UsuarioID = a.AutorID
            LEFT JOIN Conocimiento.Grupos g ON g.GrupoID = a.GrupoID AND g.Activo = 1
            WHERE a.ArticuloID = @Id";
        return await con.QueryFirstOrDefaultAsync<ArticuloItem>(sql, new { Id = id });
    }

    public async Task<int> CrearAsync(CrearArticuloRequest req, int autorId)
    {
        using var con = _db.CreateConnection();
        const string sql = @"
            INSERT INTO Conocimiento.Articulos (Titulo, Contenido, Categoria, Tags, AutorID, GrupoID)
            OUTPUT INSERTED.ArticuloID
            VALUES (@Titulo, @Contenido, @Categoria, @Tags, @AutorID, @GrupoID)";
        return await con.ExecuteScalarAsync<int>(sql,
            new { req.Titulo, req.Contenido, req.Categoria, req.Tags, AutorID = autorId, req.GrupoID });
    }

    public async Task ActualizarAsync(int id, ActualizarArticuloRequest req)
    {
        using var con = _db.CreateConnection();
        const string sql = @"
            UPDATE Conocimiento.Articulos
            SET Titulo = @Titulo, Contenido = @Contenido, Categoria = @Categoria,
                Tags = @Tags, Activo = @Activo, GrupoID = @GrupoID,
                FechaActualizacion = GETDATE()
            WHERE ArticuloID = @Id";
        await con.ExecuteAsync(sql,
            new { req.Titulo, req.Contenido, req.Categoria, req.Tags, req.Activo, req.GrupoID, Id = id });
    }

    public async Task EliminarAsync(int id)
    {
        using var con = _db.CreateConnection();
        await con.ExecuteAsync(
            "UPDATE Conocimiento.Articulos SET Activo = 0 WHERE ArticuloID = @Id", new { Id = id });
    }

    public async Task RegistrarVistaAsync(int id)
    {
        using var con = _db.CreateConnection();
        await con.ExecuteAsync(
            "UPDATE Conocimiento.Articulos SET Vistas = Vistas + 1 WHERE ArticuloID = @Id", new { Id = id });
    }

    public async Task<IEnumerable<string>> ListarCategoriasAsync()
    {
        using var con = _db.CreateConnection();
        return await con.QueryAsync<string>(
            "SELECT DISTINCT Categoria FROM Conocimiento.Articulos WHERE Activo = 1 ORDER BY Categoria");
    }

    public async Task<IEnumerable<GrupoItem>> ListarGruposAsync()
    {
        using var con = _db.CreateConnection();
        return await con.QueryAsync<GrupoItem>(
            "SELECT GrupoID, Nombre, Descripcion, Orden, Activo FROM Conocimiento.Grupos WHERE Activo = 1 ORDER BY Orden, Nombre");
    }

    public async Task<int> CrearGrupoAsync(CrearGrupoRequest req)
    {
        using var con = _db.CreateConnection();
        return await con.ExecuteScalarAsync<int>(
            "INSERT INTO Conocimiento.Grupos (Nombre, Descripcion, Orden) OUTPUT INSERTED.GrupoID VALUES (@Nombre, @Descripcion, @Orden)",
            new { req.Nombre, req.Descripcion, req.Orden });
    }

    public async Task ActualizarGrupoAsync(int id, ActualizarGrupoRequest req)
    {
        using var con = _db.CreateConnection();
        await con.ExecuteAsync(
            "UPDATE Conocimiento.Grupos SET Nombre = @Nombre, Descripcion = @Descripcion, Orden = @Orden, Activo = @Activo WHERE GrupoID = @Id",
            new { req.Nombre, req.Descripcion, req.Orden, req.Activo, Id = id });
    }

    public async Task EliminarGrupoAsync(int id)
    {
        using var con = _db.CreateConnection();
        await con.ExecuteAsync(
            "UPDATE Conocimiento.Grupos SET Activo = 0 WHERE GrupoID = @Id", new { Id = id });
    }
}
