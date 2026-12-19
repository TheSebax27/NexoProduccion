using Dapper;
using Microsoft.AspNetCore.Http;
using NexoApi.Common.Data;
using NexoApi.Common.Security;
using NexoApi.Features.Seguridad.Dtos;
using System.Security.Claims;

namespace NexoApi.Features.Seguridad;

public interface ISeguridadService
{
    // Modulos
    Task<IEnumerable<string>> ObtenerModulosVisiblesUsuarioAsync(int usuarioId);
    Task<IEnumerable<ModuloItem>> ListarModulosAsync();
    Task<IEnumerable<ModuloVisibilidadItem>> ObtenerVisibilidadRolAsync(int rolId);
    Task ActualizarVisibilidadRolAsync(int rolId, List<ItemVisibilidad> items);
    Task<IEnumerable<ModuloVisibilidadItem>> ObtenerVisibilidadUsuarioAsync(int usuarioId);
    Task ActualizarVisibilidadUsuarioAsync(int usuarioId, List<ItemVisibilidad> items);
    Task LimpiarOverridesUsuarioAsync(int usuarioId);

    // Roles
    Task<IEnumerable<RolDetalleItem>> ListarRolesAsync();
    Task<int> CrearRolAsync(CrearRolRequest request);
    Task ActualizarRolAsync(int rolId, ActualizarRolRequest request);
    Task EliminarRolAsync(int rolId);

    // Acciones
    Task<IEnumerable<ModuloAccionesItem>> ListarAccionesRolAsync(int rolId);
    Task ActualizarAccionesRolAsync(int rolId, List<ModuloAccionesInput> items);
    Task<bool> TieneAccionAsync(int usuarioId, string moduloCodigo, string accion);

    // Auditoria
    Task<IEnumerable<AuditoriaPermisoItem>> ListarAuditoriaAsync(int? rolId, int? usuarioId, int top = 50);

    // Permisos efectivos
    Task<IEnumerable<PermisoEfectivoItem>> ObtenerPermisosEfectivosAsync(int usuarioId);

    // Plantillas
    IEnumerable<PlantillaRolItem> ListarPlantillas();
    Task AplicarPlantillaAsync(int rolId, string plantillaId);
}

public class SeguridadService : ISeguridadService
{
    private readonly IDbConnectionFactory _db;
    private readonly IHttpContextAccessor _httpCtx;
    private readonly ITokenVersionService _tvSvc;

    public SeguridadService(IDbConnectionFactory db, IHttpContextAccessor httpCtx, ITokenVersionService tvSvc)
    {
        _db      = db;
        _httpCtx = httpCtx;
        _tvSvc   = tvSvc;
    }

    private async Task LogAsync(string accion, string entidadTipo, int? entidadId, string? detalle = null)
    {
        var userIdStr = _httpCtx.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        int? usuarioId = int.TryParse(userIdStr, out var uid) ? uid : null;
        var ip = _httpCtx.HttpContext?.Connection?.RemoteIpAddress?.ToString();
        try
        {
            using var c = _db.CreateConnection();
            await c.ExecuteAsync(
                @"INSERT INTO Seguridad.AuditoriaPermisos (UsuarioID,Accion,EntidadTipo,EntidadID,Detalle,IP)
                  VALUES (@UsuarioId,@Accion,@EntidadTipo,@EntidadId,@Detalle,@IP)",
                new { UsuarioId = usuarioId, Accion = accion, EntidadTipo = entidadTipo,
                      EntidadId = entidadId, Detalle = detalle, IP = ip });
        }
        catch { /* logging falla silenciosamente */ }
    }

    // ── Modulos ──────────────────────────────────────────────────────────────

    public async Task<IEnumerable<string>> ObtenerModulosVisiblesUsuarioAsync(int usuarioId)
    {
        using var conn = _db.CreateConnection();
        // Prioridad: override usuario > config de rol > visible por defecto (sin fila)
        const string sql = @"
            SELECT m.Codigo
            FROM Seguridad.Modulos m
            WHERE ISNULL(
                (SELECT TOP 1 pmu.Visible
                 FROM Seguridad.PermisoModuloUsuario pmu
                 WHERE pmu.ModuloID = m.ModuloID AND pmu.UsuarioID = @UsuarioId),
                ISNULL(
                    (SELECT TOP 1 pmr.Visible
                     FROM Seguridad.PermisoModuloRol pmr
                     JOIN Seguridad.Usuarios u ON u.RolID = pmr.RolID
                     WHERE pmr.ModuloID = m.ModuloID AND u.UsuarioID = @UsuarioId),
                    1
                )
            ) = 1
            ORDER BY m.Orden, m.ModuloID";
        return await conn.QueryAsync<string>(sql, new { UsuarioId = usuarioId });
    }

    public async Task<IEnumerable<ModuloItem>> ListarModulosAsync()
    {
        using var conn = _db.CreateConnection();
        return await conn.QueryAsync<ModuloItem>(
            @"SELECT ModuloID, Codigo, Nombre, Ruta, ModuloPadreID, Icono, Orden, EsGrupo
              FROM Seguridad.Modulos
              ORDER BY Orden, ModuloID");
    }

    public async Task<IEnumerable<ModuloVisibilidadItem>> ObtenerVisibilidadRolAsync(int rolId)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
            SELECT m.ModuloID, m.Codigo, m.Nombre, pmr.Visible
            FROM Seguridad.Modulos m
            LEFT JOIN Seguridad.PermisoModuloRol pmr
                   ON pmr.ModuloID = m.ModuloID AND pmr.RolID = @RolId
            ORDER BY m.Orden, m.ModuloID";
        return await conn.QueryAsync<ModuloVisibilidadItem>(sql, new { RolId = rolId });
    }

    public async Task ActualizarVisibilidadRolAsync(int rolId, List<ItemVisibilidad> items)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        foreach (var item in items)
        {
            if (item.Visible is null)
            {
                await conn.ExecuteAsync(
                    "DELETE FROM Seguridad.PermisoModuloRol WHERE RolID=@RolId AND ModuloID=@ModuloID",
                    new { RolId = rolId, item.ModuloID }, tx);
            }
            else
            {
                await conn.ExecuteAsync(@"
                    MERGE Seguridad.PermisoModuloRol AS t
                    USING (VALUES (@RolId,@ModuloID,@Visible)) AS s(RolID,ModuloID,Visible)
                    ON t.RolID=s.RolID AND t.ModuloID=s.ModuloID
                    WHEN MATCHED THEN UPDATE SET Visible=s.Visible
                    WHEN NOT MATCHED THEN INSERT(RolID,ModuloID,Visible) VALUES(s.RolID,s.ModuloID,s.Visible);",
                    new { RolId = rolId, item.ModuloID, item.Visible }, tx);
            }
        }

        tx.Commit();
        await LogAsync("ActualizarVisibilidadRol", "Rol", rolId, $"{items.Count} modulos");
        await _tvSvc.IncrementarPorRolAsync(rolId);
    }

    public async Task<IEnumerable<ModuloVisibilidadItem>> ObtenerVisibilidadUsuarioAsync(int usuarioId)
    {
        using var conn = _db.CreateConnection();
        // Devuelve visibilidad EFECTIVA: override usuario > config rol > defecto visible
        // EsOverride=1 cuando hay una fila explicita en PermisoModuloUsuario
        const string sql = @"
            SELECT m.ModuloID, m.Codigo, m.Nombre,
                CAST(ISNULL(
                    pmu.Visible,
                    ISNULL(
                        (SELECT TOP 1 pmr.Visible
                         FROM Seguridad.PermisoModuloRol pmr
                         JOIN Seguridad.Usuarios u ON u.RolID = pmr.RolID
                         WHERE pmr.ModuloID = m.ModuloID AND u.UsuarioID = @UsuarioId),
                        1
                    )
                ) AS BIT) AS Visible,
                CAST(CASE WHEN pmu.Visible IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS EsOverride
            FROM Seguridad.Modulos m
            LEFT JOIN Seguridad.PermisoModuloUsuario pmu
                   ON pmu.ModuloID = m.ModuloID AND pmu.UsuarioID = @UsuarioId
            ORDER BY m.Orden, m.ModuloID";
        return await conn.QueryAsync<ModuloVisibilidadItem>(sql, new { UsuarioId = usuarioId });
    }

    public async Task ActualizarVisibilidadUsuarioAsync(int usuarioId, List<ItemVisibilidad> items)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        foreach (var item in items)
        {
            if (item.Visible is null)
            {
                await conn.ExecuteAsync(
                    "DELETE FROM Seguridad.PermisoModuloUsuario WHERE UsuarioID=@UsuarioId AND ModuloID=@ModuloID",
                    new { UsuarioId = usuarioId, item.ModuloID }, tx);
            }
            else
            {
                await conn.ExecuteAsync(@"
                    MERGE Seguridad.PermisoModuloUsuario AS t
                    USING (VALUES (@UsuarioId,@ModuloID,@Visible)) AS s(UsuarioID,ModuloID,Visible)
                    ON t.UsuarioID=s.UsuarioID AND t.ModuloID=s.ModuloID
                    WHEN MATCHED THEN UPDATE SET Visible=s.Visible
                    WHEN NOT MATCHED THEN INSERT(UsuarioID,ModuloID,Visible) VALUES(s.UsuarioID,s.ModuloID,s.Visible);",
                    new { UsuarioId = usuarioId, item.ModuloID, item.Visible }, tx);
            }
        }

        tx.Commit();
        await LogAsync("ActualizarVisibilidadUsuario", "Usuario", usuarioId, $"{items.Count} modulos");
        await _tvSvc.IncrementarAsync(usuarioId);
    }

    public async Task LimpiarOverridesUsuarioAsync(int usuarioId)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(
            "DELETE FROM Seguridad.PermisoModuloUsuario WHERE UsuarioID = @UsuarioId",
            new { UsuarioId = usuarioId });
        await _tvSvc.IncrementarAsync(usuarioId);
    }

    // ── Roles ─────────────────────────────────────────────────────────────────

    public async Task<IEnumerable<RolDetalleItem>> ListarRolesAsync()
    {
        using var conn = _db.CreateConnection();

        var roles = (await conn.QueryAsync<RolDetalleItem>(@"
            SELECT r.RolID, r.Nombre, r.Descripcion, r.Estado, r.FechaCreacion,
                   (SELECT COUNT(*) FROM Seguridad.Usuarios u WHERE u.RolID = r.RolID) AS CantidadUsuarios
            FROM Seguridad.Roles r
            ORDER BY r.RolID")).ToList();

        if (roles.Count == 0) return roles;

        var cargos = (await conn.QueryAsync<(int RolID, int CargoID, string Nombre, string? Departamento)>(@"
            SELECT c.RolPredeterminadoID AS RolID, c.CargoID, c.Nombre,
                   d.Nombre AS Departamento
            FROM Rrhh.Cargos c
            LEFT JOIN Rrhh.Departamentos d ON d.DepartamentoID = c.DepartamentoID
            WHERE c.RolPredeterminadoID IS NOT NULL AND c.Estado = 1")).ToList();

        var rolDict = roles.ToDictionary(r => r.RolID);
        foreach (var c in cargos)
        {
            if (rolDict.TryGetValue(c.RolID, out var rol))
                rol.Cargos.Add(new CargoVinculadoItem(c.CargoID, c.Nombre, c.Departamento));
        }

        return roles;
    }

    public async Task<int> CrearRolAsync(CrearRolRequest request)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var rolId = await conn.ExecuteScalarAsync<int>(@"
            INSERT INTO Seguridad.Roles (Nombre, Descripcion, Estado, FechaCreacion)
            OUTPUT INSERTED.RolID
            VALUES (@Nombre, @Descripcion, 1, GETDATE())",
            new { request.Nombre, request.Descripcion }, tx);

        // Nuevos roles arrancan con todos los módulos ocultos.
        // El administrador activa explícitamente los que necesita.
        await conn.ExecuteAsync(@"
            INSERT INTO Seguridad.PermisoModuloRol (RolID, ModuloID, Visible)
            SELECT @RolId, ModuloID, 0
            FROM Seguridad.Modulos",
            new { RolId = rolId }, tx);

        tx.Commit();
        await LogAsync("CrearRol", "Rol", rolId, request.Nombre);
        return rolId;
    }

    public async Task ActualizarRolAsync(int rolId, ActualizarRolRequest request)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE Seguridad.Roles SET Nombre=@Nombre, Descripcion=@Descripcion, Estado=@Estado WHERE RolID=@RolId",
            new { request.Nombre, request.Descripcion, request.Estado, RolId = rolId });
        await LogAsync("ActualizarRol", "Rol", rolId, request.Nombre);
        await _tvSvc.IncrementarPorRolAsync(rolId);
    }

    // ── Acciones ──────────────────────────────────────────────────────────────

    public async Task<IEnumerable<ModuloAccionesItem>> ListarAccionesRolAsync(int rolId)
    {
        using var conn = _db.CreateConnection();
        // Devuelve todos los módulos hoja con qué acciones están configuradas.
        // EstaConfigurado = el módulo tiene al menos una fila en PermisosAccion para este rol.
        const string sql = @"
            SELECT
                m.ModuloID, m.Codigo, m.Nombre,
                CAST(MAX(CASE WHEN pa.Accion='Leer'     THEN 1 ELSE 0 END) AS BIT) AS Leer,
                CAST(MAX(CASE WHEN pa.Accion='Crear'    THEN 1 ELSE 0 END) AS BIT) AS Crear,
                CAST(MAX(CASE WHEN pa.Accion='Editar'   THEN 1 ELSE 0 END) AS BIT) AS Editar,
                CAST(MAX(CASE WHEN pa.Accion='Eliminar' THEN 1 ELSE 0 END) AS BIT) AS Eliminar,
                CAST(MAX(CASE WHEN pa.Accion='Aprobar'  THEN 1 ELSE 0 END) AS BIT) AS Aprobar,
                CAST(CASE WHEN COUNT(pa.PermisoAccionID) > 0 THEN 1 ELSE 0 END AS BIT) AS EstaConfigurado
            FROM Seguridad.Modulos m
            LEFT JOIN Seguridad.PermisosAccion pa
                   ON pa.ModuloID = m.ModuloID AND pa.RolID = @RolId
            WHERE m.EsGrupo = 0
            GROUP BY m.ModuloID, m.Codigo, m.Nombre, m.Orden
            ORDER BY m.Orden, m.ModuloID";
        return await conn.QueryAsync<ModuloAccionesItem>(sql, new { RolId = rolId });
    }

    public async Task ActualizarAccionesRolAsync(int rolId, List<ModuloAccionesInput> items)
    {
        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        foreach (var item in items)
        {
            await conn.ExecuteAsync(
                "DELETE FROM Seguridad.PermisosAccion WHERE RolID=@RolId AND ModuloID=@ModuloID",
                new { RolId = rolId, item.ModuloID }, tx);

            foreach (var accion in item.AccionesPermitidas.Distinct())
            {
                if (!Acciones.Todos.Contains(accion)) continue;
                await conn.ExecuteAsync(
                    "INSERT INTO Seguridad.PermisosAccion (ModuloID, RolID, Accion) VALUES (@ModuloID, @RolId, @Accion)",
                    new { item.ModuloID, RolId = rolId, Accion = accion }, tx);
            }
        }

        tx.Commit();
        await LogAsync("ActualizarAccionesRol", "Rol", rolId, $"{items.Count} modulos");
        await _tvSvc.IncrementarPorRolAsync(rolId);
    }

    public async Task<bool> TieneAccionAsync(int usuarioId, string moduloCodigo, string accion)
    {
        using var conn = _db.CreateConnection();
        // Prioridad: override usuario > config rol > default allow (sin filas configuradas)
        const string sql = @"
            DECLARE @ModuloID INT = (SELECT TOP 1 ModuloID FROM Seguridad.Modulos WHERE Codigo = @ModuloCodigo);
            IF @ModuloID IS NULL SELECT CAST(0 AS BIT) RETURN;

            -- Override explícito de usuario
            DECLARE @OverrideUsuario BIT = (
                SELECT TOP 1 pau.Permitido
                FROM Seguridad.PermisosAccionUsuario pau
                WHERE pau.UsuarioID = @UsuarioId AND pau.ModuloID = @ModuloID AND pau.Accion = @Accion
            );
            IF @OverrideUsuario IS NOT NULL BEGIN SELECT @OverrideUsuario RETURN; END

            -- Verificar si el módulo tiene acciones configuradas para el rol del usuario
            DECLARE @TieneConfig BIT = (
                SELECT CAST(CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END AS BIT)
                FROM Seguridad.PermisosAccion pa
                JOIN Seguridad.Usuarios u ON u.RolID = pa.RolID
                WHERE u.UsuarioID = @UsuarioId AND pa.ModuloID = @ModuloID
            );

            IF @TieneConfig = 1
                -- Módulo configurado: verificar que la acción concreta esté permitida
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM Seguridad.PermisosAccion pa
                    JOIN Seguridad.Usuarios u ON u.RolID = pa.RolID
                    WHERE u.UsuarioID = @UsuarioId AND pa.ModuloID = @ModuloID AND pa.Accion = @Accion
                ) THEN 1 ELSE 0 END AS BIT)
            ELSE
                -- Módulo sin configurar: default allow
                SELECT CAST(1 AS BIT)";
        return await conn.ExecuteScalarAsync<bool>(sql,
            new { UsuarioId = usuarioId, ModuloCodigo = moduloCodigo, Accion = accion });
    }

    public async Task EliminarRolAsync(int rolId)
    {
        using var conn = _db.CreateConnection();

        var usuarios = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Seguridad.Usuarios WHERE RolID = @RolId", new { RolId = rolId });
        if (usuarios > 0)
            throw new InvalidOperationException("No se puede eliminar un rol con usuarios asignados.");

        conn.Open();
        using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("DELETE FROM Seguridad.PermisoModuloRol WHERE RolID=@RolId", new { RolId = rolId }, tx);
        await conn.ExecuteAsync("UPDATE Rrhh.Cargos SET RolPredeterminadoID=NULL WHERE RolPredeterminadoID=@RolId", new { RolId = rolId }, tx);
        await conn.ExecuteAsync("DELETE FROM Seguridad.Roles WHERE RolID=@RolId", new { RolId = rolId }, tx);
        tx.Commit();
        await LogAsync("EliminarRol", "Rol", rolId);
    }

    // ── Auditoria ─────────────────────────────────────────────────────────────

    public async Task<IEnumerable<AuditoriaPermisoItem>> ListarAuditoriaAsync(
        int? rolId, int? usuarioId, int top = 50)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
            SELECT TOP (@Top)
                a.AuditoriaID, a.UsuarioID,
                CAST(ISNULL(u.Nombres + ' ' + u.Apellidos, a.UsuarioID) AS NVARCHAR(200)) AS NombreUsuario,
                a.Accion, a.EntidadTipo, a.EntidadID, a.Detalle, a.IP, a.FechaHora
            FROM Seguridad.AuditoriaPermisos a
            LEFT JOIN Seguridad.Usuarios u ON u.UsuarioID = a.UsuarioID
            WHERE (@RolId IS NULL OR (a.EntidadTipo='Rol' AND a.EntidadID=@RolId))
              AND (@UsuarioId IS NULL OR a.UsuarioID=@UsuarioId)
            ORDER BY a.FechaHora DESC";
        return await conn.QueryAsync<AuditoriaPermisoItem>(sql, new { Top = top, RolId = rolId, UsuarioId = usuarioId });
    }

    // ── Permisos efectivos ────────────────────────────────────────────────────

    public async Task<IEnumerable<PermisoEfectivoItem>> ObtenerPermisosEfectivosAsync(int usuarioId)
    {
        using var conn = _db.CreateConnection();
        const string sql = @"
            SELECT
                m.ModuloID, m.Codigo, m.Nombre,
                CAST(ISNULL(
                    (SELECT TOP 1 pmu.Visible FROM Seguridad.PermisoModuloUsuario pmu
                     WHERE pmu.ModuloID = m.ModuloID AND pmu.UsuarioID = @UsuarioId),
                    ISNULL(
                        (SELECT TOP 1 pmr.Visible FROM Seguridad.PermisoModuloRol pmr
                         WHERE pmr.ModuloID = m.ModuloID AND pmr.RolID = u.RolID),
                        1
                    )
                ) AS BIT) AS Visible,
                CASE
                    WHEN EXISTS(SELECT 1 FROM Seguridad.PermisoModuloUsuario
                                WHERE ModuloID=m.ModuloID AND UsuarioID=@UsuarioId) THEN 'usuario'
                    WHEN EXISTS(SELECT 1 FROM Seguridad.PermisoModuloRol
                                WHERE ModuloID=m.ModuloID AND RolID=u.RolID) THEN 'rol'
                    ELSE 'default'
                END AS FuenteVis,
                CAST(MAX(CASE WHEN pa.Accion='Leer'     THEN 1 ELSE 0 END) AS BIT) AS Leer,
                CAST(MAX(CASE WHEN pa.Accion='Crear'    THEN 1 ELSE 0 END) AS BIT) AS Crear,
                CAST(MAX(CASE WHEN pa.Accion='Editar'   THEN 1 ELSE 0 END) AS BIT) AS Editar,
                CAST(MAX(CASE WHEN pa.Accion='Eliminar' THEN 1 ELSE 0 END) AS BIT) AS Eliminar,
                CAST(MAX(CASE WHEN pa.Accion='Aprobar'  THEN 1 ELSE 0 END) AS BIT) AS Aprobar,
                CAST(CASE WHEN COUNT(pa.PermisoAccionID) > 0 THEN 1 ELSE 0 END AS BIT) AS AccionesConfiguradas,
                CASE WHEN COUNT(pa.PermisoAccionID) > 0 THEN 'rol' ELSE 'default' END AS FuenteAcc
            FROM Seguridad.Modulos m
            CROSS JOIN (SELECT TOP 1 RolID FROM Seguridad.Usuarios WHERE UsuarioID=@UsuarioId) u
            LEFT JOIN Seguridad.PermisosAccion pa
                   ON pa.ModuloID=m.ModuloID AND pa.RolID=u.RolID
            WHERE m.EsGrupo=0
            GROUP BY m.ModuloID, m.Codigo, m.Nombre, m.Orden, u.RolID
            ORDER BY m.Orden, m.ModuloID";
        return await conn.QueryAsync<PermisoEfectivoItem>(sql, new { UsuarioId = usuarioId });
    }

    // ── Plantillas ────────────────────────────────────────────────────────────

    private record PlantillaAccionDef(string Prefijo, string[] Acciones);
    private record PlantillaDef(
        string Nombre, string Descripcion,
        string[] PrefijosVisibles,
        PlantillaAccionDef[] AccionesDef);

    private static readonly Dictionary<string, PlantillaDef> _plantillaDefs = new()
    {
        ["comercial"] = new(
            "Comercial / Ventas",
            "Facturas, despachos, CRM y finanzas basicas",
            ["OPERACIONES.", "CRM.", "FINANZAS.GASTOS", "BI"],
            [
                new("OPERACIONES.", [Acciones.Leer, Acciones.Crear, Acciones.Editar]),
                new("CRM.",         [Acciones.Leer, Acciones.Crear, Acciones.Editar]),
                new("FINANZAS.",    [Acciones.Leer]),
                new("BI",           [Acciones.Leer]),
            ]),
        ["bodega"] = new(
            "Bodega / Inventario",
            "Inventario, compras, traspasos y catalogo de lectura",
            ["INVENTARIO.", "COMPRAS.", "CATALOGO.", "HERRAMIENTAS.", "BI"],
            [
                new("INVENTARIO.",   [Acciones.Leer, Acciones.Crear, Acciones.Editar, Acciones.Aprobar]),
                new("COMPRAS.",      [Acciones.Leer, Acciones.Crear, Acciones.Editar]),
                new("CATALOGO.",     [Acciones.Leer]),
                new("HERRAMIENTAS.", [Acciones.Leer]),
                new("BI",            [Acciones.Leer]),
            ]),
        ["produccion_op"] = new(
            "Produccion",
            "Ordenes, recetas, maquinaria y control de consumos",
            ["PRODUCCION.", "INVENTARIO.", "CATALOGO.", "PLANIFICACION.", "BI"],
            [
                new("PRODUCCION.",    [Acciones.Leer, Acciones.Crear, Acciones.Editar, Acciones.Aprobar]),
                new("INVENTARIO.",    [Acciones.Leer]),
                new("PLANIFICACION.", [Acciones.Leer]),
                new("CATALOGO.",      [Acciones.Leer]),
                new("BI",             [Acciones.Leer]),
            ]),
        ["solo_lectura"] = new(
            "Solo lectura",
            "Acceso de lectura a todos los modulos visibles",
            ["*"],
            [new("*", [Acciones.Leer])]),
    };

    public IEnumerable<PlantillaRolItem> ListarPlantillas() =>
        _plantillaDefs.Select(kv => new PlantillaRolItem(kv.Key, kv.Value.Nombre, kv.Value.Descripcion));

    public async Task AplicarPlantillaAsync(int rolId, string plantillaId)
    {
        if (!_plantillaDefs.TryGetValue(plantillaId, out var def))
            throw new InvalidOperationException($"Plantilla '{plantillaId}' no existe.");

        using var conn = _db.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        // Cargar todos los modulos hoja
        var modulos = (await conn.QueryAsync<(int ModuloID, string Codigo)>(
            "SELECT ModuloID, Codigo FROM Seguridad.Modulos WHERE EsGrupo=0", transaction: tx)).ToList();

        // 1. Visibilidad: DELETE + re-INSERT para todos los modulos hoja
        await conn.ExecuteAsync(
            "DELETE FROM Seguridad.PermisoModuloRol WHERE RolID=@RolId",
            new { RolId = rolId }, tx);

        bool todosVisibles = def.PrefijosVisibles.Contains("*");
        foreach (var (moduloId, codigo) in modulos)
        {
            bool visible = todosVisibles ||
                def.PrefijosVisibles.Any(p => codigo.StartsWith(p) || codigo == p.TrimEnd('.'));
            await conn.ExecuteAsync(
                "INSERT INTO Seguridad.PermisoModuloRol (RolID,ModuloID,Visible) VALUES (@RolId,@ModuloID,@Visible)",
                new { RolId = rolId, ModuloID = moduloId, Visible = visible }, tx);
        }

        // 2. Acciones: DELETE + re-INSERT
        await conn.ExecuteAsync(
            "DELETE FROM Seguridad.PermisosAccion WHERE RolID=@RolId",
            new { RolId = rolId }, tx);

        bool todasAcciones = def.AccionesDef.Length == 1 && def.AccionesDef[0].Prefijo == "*";
        foreach (var (moduloId, codigo) in modulos)
        {
            PlantillaAccionDef? match = todasAcciones
                ? def.AccionesDef[0]
                : def.AccionesDef.FirstOrDefault(a => codigo.StartsWith(a.Prefijo) || codigo == a.Prefijo.TrimEnd('.'));

            if (match is null) continue;
            foreach (var accion in match.Acciones)
            {
                await conn.ExecuteAsync(
                    "INSERT INTO Seguridad.PermisosAccion (ModuloID,RolID,Accion) VALUES (@ModuloID,@RolId,@Accion)",
                    new { ModuloID = moduloId, RolId = rolId, Accion = accion }, tx);
            }
        }

        tx.Commit();
        await LogAsync("AplicarPlantilla", "Rol", rolId, plantillaId);
        await _tvSvc.IncrementarPorRolAsync(rolId);
    }
}
