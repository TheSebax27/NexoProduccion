using System.Security.Claims;
using NexoApi.Common.Security;

namespace NexoApi.Common.Middleware;

public class TokenVersionMiddleware : IMiddleware
{
    private readonly ITokenVersionService _tvSvc;

    public TokenVersionMiddleware(ITokenVersionService tvSvc) => _tvSvc = tvSvc;

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var tvClaim = context.User.FindFirstValue("tv");
            if (tvClaim is not null && int.TryParse(tvClaim, out var tokenVersion))
            {
                var userIdStr = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(userIdStr, out var usuarioId))
                {
                    var currentVersion = await _tvSvc.GetVersionAsync(usuarioId);
                    if (tokenVersion != currentVersion)
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsJsonAsync(
                            new { error = "Sesion invalidada. Vuelva a iniciar sesion." });
                        return;
                    }
                }
            }
        }
        await next(context);
    }
}
