using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Common.Export;
using NexoApi.Features.Configuracion;
using NexoApi.Features.Recetas.Dtos;

namespace NexoApi.Features.Recetas;

[ApiController]
[Route("api/produccion/recetas")]
[Authorize]
public class RecetasController : ControllerBase
{
    private readonly IRecetasService _service;
    private readonly IConfiguracionService _config;

    public RecetasController(IRecetasService service, IConfiguracionService config)
    {
        _service = service;
        _config  = config;
    }

    [HttpGet]
    public async Task<ActionResult<RecetasPageResponse>> Listar(
        [FromQuery] int? productoTerminadoId, [FromQuery] bool soloActivas = true,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 25;
        return Ok(await _service.ListarAsync(productoTerminadoId, soloActivas, page, pageSize));
    }

    [HttpGet("{id:int}/detalle")]
    public async Task<ActionResult<IEnumerable<RecetaDetalleItem>>> ObtenerDetalle(int id)
    {
        return Ok(await _service.ObtenerDetalleAsync(id));
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult> Crear(CrearRecetaRequest request)
    {
        var id = await _service.CrearAsync(request);
        return CreatedAtAction(nameof(ObtenerDetalle), new { id }, new { RecetaID = id });
    }

    /// <summary>Crea una nueva version de la receta y desactiva la anterior. La anterior nunca se borra.</summary>
    [HttpPost("{id:int}/nueva-version")]
    [Authorize]
    public async Task<ActionResult> CrearNuevaVersion(int id, CrearNuevaVersionRequest request)
    {
        var nuevaId = await _service.CrearNuevaVersionAsync(id, request);
        return CreatedAtAction(nameof(ObtenerDetalle), new { id = nuevaId }, new { RecetaID = nuevaId });
    }

    /// <summary>Desactiva la receta (no se borra fisicamente: ordenes de produccion pasadas quedan enlazadas a ella).</summary>
    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<ActionResult> Desactivar(int id)
    {
        await _service.DesactivarAsync(id);
        return NoContent();
    }

    [HttpPost("importar-excel")]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<ImportarRecetasResult>> ImportarExcel(IFormFile archivo)
    {
        if (archivo is null || archivo.Length == 0)
            return BadRequest(new { error = "Archivo vacío o no enviado." });

        using var stream = archivo.OpenReadStream();
        var result = await _service.ImportarExcelAsync(stream);
        return Ok(result);
    }

    [HttpGet("exportar-excel")]
    public async Task<IActionResult> ExportarExcel(
        [FromQuery] int? productoTerminadoId, [FromQuery] bool soloActivas = true)
    {
        var datos = await _service.ListarParaExportarAsync(productoTerminadoId, soloActivas);
        var bytes = ExportService.GenerarExcelRecetas(datos);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Recetas_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("exportar-pdf")]
    public async Task<IActionResult> ExportarPdf(
        [FromQuery] int? productoTerminadoId, [FromQuery] bool soloActivas = true)
    {
        var datos   = await _service.ListarParaExportarAsync(productoTerminadoId, soloActivas);
        var empresa = await _config.ObtenerEmpresaAsync();
        var bytes   = ExportService.GenerarPdfRecetas(datos, empresa.NombreEmpresa);
        return File(bytes, "application/pdf", $"Recetas_{DateTime.Now:yyyyMMdd}.pdf");
    }
}