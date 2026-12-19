using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace NexoApi.Common.Security;

/// <summary>
/// Verifica que el usuario tenga la accion indicada sobre el modulo.
/// Si el modulo no tiene acciones configuradas para el rol, se permite (default allow).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public class RequiereAccionAttribute : TypeFilterAttribute
{
    public RequiereAccionAttribute(string moduloCodigo, string accion)
        : base(typeof(AccionPermissionFilter))
    {
        Arguments = [moduloCodigo, accion];
    }
}

public class AccionPermissionFilter : IAsyncAuthorizationFilter
{
    private readonly IAccionesAuthService _acciones;
    private readonly string _moduloCodigo;
    private readonly string _accion;

    public AccionPermissionFilter(IAccionesAuthService acciones, string moduloCodigo, string accion)
    {
        _acciones     = acciones;
        _moduloCodigo = moduloCodigo;
        _accion       = accion;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.UnauthorizedResult();
            return;
        }
        if (!await _acciones.TieneAccionAsync(context.HttpContext.User, _moduloCodigo, _accion))
            context.Result = new ForbidResult();
    }
}
