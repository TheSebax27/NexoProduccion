using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Features.Marketplace.Dtos;

namespace NexoApi.Features.Marketplace;

[ApiController]
[Route("api/marketplace")]
public class MarketplaceController(IMarketplaceService service) : ControllerBase
{
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private int CentroCostoId => int.Parse(User.FindFirstValue("CentroCostoID") ?? "0");

    // ── Configuración (admin) ─────────────────────────────────

    [HttpGet("config")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> ObtenerConfig() =>
        Ok(await service.ObtenerConfigAsync(CentroCostoId));

    [HttpPost("config")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> GuardarConfig(GuardarConfiguracionTiendaRequest req)
    {
        await service.GuardarConfigAsync(CentroCostoId, req);
        return Ok(new { mensaje = "Configuración guardada." });
    }

    // ── Productos tienda (admin) ──────────────────────────────

    [HttpGet("productos")]
    [Authorize(Roles = "Administracion,Inventario,Catalogo")]
    public async Task<ActionResult> ListarProductosTienda(
        [FromQuery] bool? soloVisibles, [FromQuery] bool? soloConStock,
        [FromQuery] string? busqueda, [FromQuery] int? grupoMayorId) =>
        Ok(await service.ListarProductosTiendaAsync(CentroCostoId, soloVisibles, soloConStock, busqueda, grupoMayorId));

    [HttpPut("productos/{id:int}/visibilidad")]
    [Authorize(Roles = "Administracion,Inventario,Catalogo")]
    public async Task<ActionResult> ToggleVisibilidad(int id, ToggleVisibilidadRequest req)
    {
        await service.ToggleVisibilidadAsync(id, CentroCostoId, req.VisibleTienda);
        return Ok();
    }

    [HttpPut("productos/visibilidad-masiva")]
    [Authorize(Roles = "Administracion,Inventario")]
    public async Task<ActionResult> ToggleVisibilidadMasivo(ToggleVisibilidadMasivoRequest req)
    {
        await service.ToggleVisibilidadMasivoAsync(req.ArticuloIds, CentroCostoId, req.VisibleTienda);
        return Ok(new { mensaje = $"{req.ArticuloIds.Length} productos actualizados." });
    }

    // ── Pedidos (admin) ───────────────────────────────────────

    [HttpGet("pedidos")]
    [Authorize(Roles = "Administracion,Ventas,Inventario")]
    public async Task<ActionResult> ListarPedidos([FromQuery] string? estado) =>
        Ok(await service.ListarPedidosAsync(CentroCostoId, estado));

    [HttpGet("pedidos/{id:int}")]
    [Authorize(Roles = "Administracion,Ventas,Inventario")]
    public async Task<ActionResult> ObtenerPedido(int id)
    {
        var (pedido, lineas) = await service.ObtenerPedidoAsync(id, CentroCostoId);
        if (pedido is null) return NotFound();
        return Ok(new { pedido, lineas });
    }

    [HttpPost("pedidos/{id:int}/confirmar")]
    [Authorize(Roles = "Administracion,Ventas")]
    public async Task<ActionResult> ConfirmarPedido(int id)
    {
        await service.ConfirmarPedidoAsync(id, CentroCostoId, UsuarioId);
        return Ok(new { mensaje = "Pedido confirmado y factura generada." });
    }

    [HttpPost("pedidos/{id:int}/despachar")]
    [Authorize(Roles = "Administracion,Ventas,Inventario")]
    public async Task<ActionResult> DespacharPedido(int id, DespacharPedidoRequest req)
    {
        await service.DespacharPedidoAsync(id, CentroCostoId, req);
        return Ok(new { mensaje = "Pedido marcado como despachado." });
    }

    [HttpPost("pedidos/{id:int}/cancelar")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> CancelarPedido(int id)
    {
        await service.CancelarPedidoAsync(id, CentroCostoId);
        return Ok(new { mensaje = "Pedido cancelado." });
    }

    // ── Dashboard ────────────────────────────────────────────

    [HttpGet("dashboard")]
    [Authorize(Roles = "Administracion,Ventas")]
    public async Task<ActionResult> Dashboard() =>
        Ok(await service.ObtenerDashboardAsync(CentroCostoId));

    // ── Cupones (admin) ───────────────────────────────────────

    [HttpGet("cupones")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> ListarCupones() =>
        Ok(await service.ListarCuponesAsync(CentroCostoId));

    [HttpPost("cupones")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> CrearCupon(CrearCuponRequest req)
    {
        var id = await service.CrearCuponAsync(CentroCostoId, req);
        return Ok(new { CuponID = id });
    }

    [HttpPut("cupones/{id:int}/toggle")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> ToggleCupon(int id, [FromBody] bool activo)
    {
        await service.ToggleCuponAsync(id, CentroCostoId, activo);
        return Ok();
    }

    [HttpDelete("cupones/{id:int}")]
    [Authorize(Roles = "Administracion")]
    public async Task<ActionResult> EliminarCupon(int id)
    {
        await service.EliminarCuponAsync(id, CentroCostoId);
        return Ok();
    }

    // ── Catálogo público (sin auth) ───────────────────────────

    [HttpGet("publico/info")]
    [AllowAnonymous]
    public async Task<ActionResult> InfoPublica()
    {
        var info = await service.ObtenerInfoPublicaAsync(CentroCostoId);
        if (info is null) return NotFound(new { mensaje = "Tienda no disponible." });
        return Ok(info);
    }

    [HttpGet("publico/catalogo")]
    [AllowAnonymous]
    public async Task<ActionResult> CatalogoPublico(
        [FromQuery] string? busqueda, [FromQuery] string? grupo) =>
        Ok(await service.ListarCatalogoPublicoAsync(CentroCostoId, busqueda, grupo));

    [HttpGet("publico/productos/{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult> ProductoPublico(int id)
    {
        var (producto, variantes) = await service.ObtenerProductoPublicoAsync(id, CentroCostoId);
        if (producto is null) return NotFound();
        return Ok(new { producto, variantes });
    }

    // ── Validar cupón (sin auth) ──────────────────────────────

    [HttpPost("publico/cupones/validar")]
    [AllowAnonymous]
    public async Task<ActionResult> ValidarCupon([FromBody] ValidarCuponBody body) =>
        Ok(await service.ValidarCuponPublicoAsync(CentroCostoId, body.Codigo, body.Subtotal));

    // ── Checkout (sin auth) ───────────────────────────────────

    [HttpPost("publico/checkout")]
    [AllowAnonymous]
    public async Task<ActionResult> CrearPedido(CrearPedidoRequest req)
    {
        var resultado = await service.CrearPedidoAsync(CentroCostoId, req);
        return Ok(resultado);
    }

    public record ValidarCuponBody(string Codigo, decimal Subtotal);

    // ── Webhook Wompi ─────────────────────────────────────────

    [HttpPost("webhook/wompi")]
    [AllowAnonymous]
    public async Task<ActionResult> WompiWebhook(
        [FromBody] WompiWebhookPayload payload,
        [FromHeader(Name = "X-Event-Signature")] string? firma)
    {
        if (string.IsNullOrWhiteSpace(firma))
            return Unauthorized();

        var tx = payload.Data.Transaction;

        // Extraer CentroCostoID de la referencia: NEXO-{ccId}-...
        var partes = tx.Reference?.Split('-');
        if (partes is null || partes.Length < 2 || !int.TryParse(partes[1], out var ccId))
            return BadRequest();

        var config = await service.ObtenerConfigAsync(ccId);
        if (string.IsNullOrWhiteSpace(config?.WompiPrivateKey))
            return Unauthorized();

        var bodyBytes = Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(payload));
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(config.WompiPrivateKey));
        var expected = Convert.ToHexString(hmac.ComputeHash(bodyBytes)).ToLower();
        if (!string.Equals(firma, expected, StringComparison.OrdinalIgnoreCase))
            return Unauthorized();

        if (tx.Status == "APPROVED")
            await service.ConfirmarPagoWompiAsync(tx.Reference, tx.Id, tx.PaymentMethodType);

        return Ok();
    }
}
