using Dapper;
using Microsoft.Extensions.Caching.Memory;
using NexoApi.Common.Data;

namespace NexoApi.Common.Security;

public interface ITokenVersionService
{
    Task<int> GetVersionAsync(int usuarioId);
    Task IncrementarAsync(int usuarioId);
    Task IncrementarPorRolAsync(int rolId);
}

public class TokenVersionService : ITokenVersionService
{
    private readonly IDbConnectionFactory _db;
    private readonly IMemoryCache _cache;

    private static string CacheKey(int id) => $"tv:{id}";

    public TokenVersionService(IDbConnectionFactory db, IMemoryCache cache)
    {
        _db    = db;
        _cache = cache;
    }

    public async Task<int> GetVersionAsync(int usuarioId)
    {
        if (_cache.TryGetValue(CacheKey(usuarioId), out int cached)) return cached;

        using var conn = _db.CreateConnection();
        var version = await conn.ExecuteScalarAsync<int?>(
            "SELECT Version FROM Seguridad.TokenVersiones WHERE UsuarioID = @UsuarioId",
            new { UsuarioId = usuarioId }) ?? 1;

        _cache.Set(CacheKey(usuarioId), version, TimeSpan.FromSeconds(30));
        return version;
    }

    public async Task IncrementarAsync(int usuarioId)
    {
        using var conn = _db.CreateConnection();
        await conn.ExecuteAsync(@"
            MERGE Seguridad.TokenVersiones AS t
            USING (VALUES (@UsuarioId)) AS s(UsuarioID) ON t.UsuarioID = s.UsuarioID
            WHEN MATCHED     THEN UPDATE SET Version = Version + 1, FechaActualizacion = GETDATE()
            WHEN NOT MATCHED THEN INSERT (UsuarioID, Version) VALUES (s.UsuarioID, 1);",
            new { UsuarioId = usuarioId });

        _cache.Remove(CacheKey(usuarioId));
    }

    public async Task IncrementarPorRolAsync(int rolId)
    {
        using var conn = _db.CreateConnection();

        var userIdsBefore = (await conn.QueryAsync<int>(
            "SELECT UsuarioID FROM Seguridad.Usuarios WHERE RolID = @RolId",
            new { RolId = rolId })).ToList();

        if (userIdsBefore.Count == 0) return;

        await conn.ExecuteAsync(@"
            UPDATE Seguridad.TokenVersiones
            SET Version = Version + 1, FechaActualizacion = GETDATE()
            WHERE UsuarioID IN (SELECT UsuarioID FROM Seguridad.Usuarios WHERE RolID = @RolId);

            INSERT INTO Seguridad.TokenVersiones (UsuarioID, Version)
            SELECT u.UsuarioID, 1
            FROM Seguridad.Usuarios u
            WHERE u.RolID = @RolId
              AND NOT EXISTS (SELECT 1 FROM Seguridad.TokenVersiones tv WHERE tv.UsuarioID = u.UsuarioID);",
            new { RolId = rolId });

        // Re-query after update to capture users assigned between snapshot and DB write
        var userIdsAfter = (await conn.QueryAsync<int>(
            "SELECT UsuarioID FROM Seguridad.Usuarios WHERE RolID = @RolId",
            new { RolId = rolId })).ToList();

        foreach (var uid in userIdsBefore.Union(userIdsAfter))
            _cache.Remove(CacheKey(uid));
    }
}
