using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Common.Data;
using NexoApi.Features.Conocimiento.Dtos;
using System.Security.Claims;

namespace NexoApi.Features.Conocimiento;

[ApiController]
[Route("api/conocimiento")]
[Authorize]
public class ConocimientoController : ControllerBase
{
    private readonly IConocimientoService _svc;
    private readonly IDbConnectionFactory _db;
    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public ConocimientoController(IConocimientoService svc, IDbConnectionFactory db)
    {
        _svc = svc;
        _db = db;
    }

    // ── Artículos ──────────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string? categoria,
        [FromQuery] string? q,
        [FromQuery] int? grupoId)
        => Ok(await _svc.ListarAsync(categoria, q, grupoId));

    [HttpGet("categorias")]
    public async Task<IActionResult> Categorias()
        => Ok(await _svc.ListarCategoriasAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        var art = await _svc.ObtenerAsync(id);
        if (art is null) return NotFound();
        await _svc.RegistrarVistaAsync(id);
        return Ok(art);
    }

    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearArticuloRequest req)
    {
        var id = await _svc.CrearAsync(req, UsuarioId);
        return CreatedAtAction(nameof(Obtener), new { id }, new { ArticuloID = id });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarArticuloRequest req)
    {
        await _svc.ActualizarAsync(id, req);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await _svc.EliminarAsync(id);
        return NoContent();
    }

    // ── Grupos ─────────────────────────────────────────────────────────────

    [HttpGet("grupos")]
    public async Task<IActionResult> ListarGrupos()
        => Ok(await _svc.ListarGruposAsync());

    [HttpPost("grupos")]
    public async Task<IActionResult> CrearGrupo([FromBody] CrearGrupoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { error = "Nombre es requerido." });
        var id = await _svc.CrearGrupoAsync(req);
        return Ok(new { GrupoID = id });
    }

    [HttpPut("grupos/{id:int}")]
    public async Task<IActionResult> ActualizarGrupo(int id, [FromBody] ActualizarGrupoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Nombre))
            return BadRequest(new { error = "Nombre es requerido." });
        await _svc.ActualizarGrupoAsync(id, req);
        return NoContent();
    }

    [HttpDelete("grupos/{id:int}")]
    public async Task<IActionResult> EliminarGrupo(int id)
    {
        await _svc.EliminarGrupoAsync(id);
        return NoContent();
    }

    // ── Imágenes ───────────────────────────────────────────────────────────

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
            "INSERT INTO Conocimiento.Imagenes (Nombre, Contenido, ContentType) VALUES (@Nombre, @Contenido, @ContentType)",
            new { Nombre = nombre, Contenido = bytes, ContentType = contentType });

        return Ok(new { Url = $"api/conocimiento/imagenes/{nombre}" });
    }

    [HttpGet("imagenes/{nombre}")]
    [AllowAnonymous]
    public async Task<IActionResult> ServirImagen(string nombre)
    {
        using var con = _db.CreateConnection();
        var row = await con.QueryFirstOrDefaultAsync(
            "SELECT Contenido, ContentType FROM Conocimiento.Imagenes WHERE Nombre = @Nombre",
            new { Nombre = nombre });

        if (row is null) return NotFound();
        return File((byte[])row.Contenido, (string)row.ContentType);
    }
}
