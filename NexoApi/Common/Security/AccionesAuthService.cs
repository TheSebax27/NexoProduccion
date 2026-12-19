using System.Security.Claims;
using NexoApi.Features.Seguridad;

namespace NexoApi.Common.Security;

public interface IAccionesAuthService
{
    /// <summary>
    /// Verifica si el usuario tiene una accion sobre el modulo indicado.
    /// Si el modulo no tiene acciones configuradas para el rol, devuelve true (default allow).
    /// </summary>
    Task<bool> TieneAccionAsync(ClaimsPrincipal user, string moduloCodigo, string accion);
}

public class AccionesAuthService : IAccionesAuthService
{
    private readonly ISeguridadService _svc;

    public AccionesAuthService(ISeguridadService svc) => _svc = svc;

    public async Task<bool> TieneAccionAsync(ClaimsPrincipal user, string moduloCodigo, string accion)
    {
        var userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdStr is null || !int.TryParse(userIdStr, out var usuarioId)) return false;
        return await _svc.TieneAccionAsync(usuarioId, moduloCodigo, accion);
    }
}
