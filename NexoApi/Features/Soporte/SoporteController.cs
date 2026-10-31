using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Common.Data;
using NexoApi.Features.Soporte.Dtos;
using System.Security.Claims;

namespace NexoApi.Features.Soporte;

[Authorize]
[ApiController]
[Route("api/soporte")]
public class SoporteController : ControllerBase
{
    private readonly ISoporteService _svc;
    private readonly IDbConnectionFactory _db;

    public SoporteController(ISoporteService svc, IDbConnectionFactory db)
    {
        _svc = svc;
        _db = db;
    }

    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("tickets")]
    public async Task<IActionResult> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? prioridad,
        [FromQuery] int? asignadoA,
        [FromQuery] int? reportadoPor,
        [FromQuery] int? clienteId)
    {
        var lista = await _svc.ListarTicketsAsync(estado, prioridad, asignadoA, reportadoPor, clienteId);
        return Ok(lista);
    }

    [HttpGet("tickets/{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        var ticket = await _svc.ObtenerTicketAsync(id);
        return ticket is null ? NotFound() : Ok(ticket);
    }

    [HttpPost("tickets")]
    public async Task<IActionResult> Crear([FromBody] CrearTicketRequest request)
    {
        var id = await _svc.CrearTicketAsync(request, UsuarioId);
        return Ok(new { TicketID = id });
    }

    [HttpPut("tickets/{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarTicketRequest request)
    {
        try { await _svc.ActualizarTicketAsync(id, request); return Ok(); }
        catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
    }

    [HttpPatch("tickets/{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambiarEstadoTicketRequest request)
    {
        await _svc.CambiarEstadoAsync(id, request.Estado, UsuarioId);
        return Ok();
    }

    [HttpGet("tickets/{id:int}/comentarios")]
    public async Task<IActionResult> ListarComentarios(int id)
    {
        var comentarios = await _svc.ListarComentariosAsync(id);
        return Ok(comentarios);
    }

    [HttpPost("tickets/{id:int}/comentarios")]
    public async Task<IActionResult> AgregarComentario(int id, [FromBody] CrearTicketComentarioRequest request)
    {
        await _svc.AgregarComentarioAsync(id, request, UsuarioId);
        return Ok();
    }

    // NPS
    [HttpGet("tickets/{id:int}/nps")]
    public async Task<IActionResult> ObtenerNps(int id)
        => Ok(await _svc.ObtenerNpsAsync(id));

    [HttpPost("tickets/{id:int}/nps")]
    public async Task<IActionResult> RegistrarNps(int id, [FromBody] RegistrarNpsRequest request)
    {
        await _svc.RegistrarNpsAsync(id, request);
        return Ok();
    }

    [HttpGet("nps/resumen")]
    public async Task<IActionResult> ResumenNps(
        [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta)
    {
        var h = hasta ?? NexoApi.Common.ColombiaClock.Today;
        var d = desde ?? h.AddMonths(-3);
        return Ok(await _svc.ObtenerResumenNpsAsync(d, h));
    }

    [HttpPost("imagenes")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> SubirImagen(IFormFile file)
    {
        if (file is null || file.Length == 0) return BadRequest(new { error = "Archivo vacío." });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".gif" or ".webp"))
            return BadRequest(new { error = "Solo imágenes JPG, PNG, GIF o WebP." });

        var contentType = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png"            => "image/png",
            ".gif"            => "image/gif",
            ".webp"           => "image/webp",
            _                 => "application/octet-stream"
        };

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        var bytes = ms.ToArray();

        var nombre = $"{Guid.NewGuid()}{ext}";
        using var con = _db.CreateConnection();
        await con.ExecuteAsync(
            "INSERT INTO Soporte.Imagenes (Nombre, Contenido, ContentType) VALUES (@Nombre, @Contenido, @ContentType)",
            new { Nombre = nombre, Contenido = bytes, ContentType = contentType });

        return Ok(new { Url = $"api/soporte/imagenes/{nombre}" });
    }

    [HttpGet("imagenes/{nombre}")]
    [AllowAnonymous]
    public async Task<IActionResult> ServirImagen(string nombre)
    {
        using var con = _db.CreateConnection();
        var row = await con.QueryFirstOrDefaultAsync(
            "SELECT Contenido, ContentType FROM Soporte.Imagenes WHERE Nombre = @Nombre",
            new { Nombre = nombre });

        if (row is null) return NotFound();
        return File((byte[])row.Contenido, (string)row.ContentType);
    }
}
