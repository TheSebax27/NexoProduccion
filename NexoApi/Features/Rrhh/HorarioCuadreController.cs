using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Features.Rrhh.Dtos;

namespace NexoApi.Features.Rrhh;

[ApiController]
[Route("api/rrhh/cuadre")]
[Authorize]
public class HorarioCuadreController(
    IHorarioCuadreService service,
    HorarioCuadrePdfService pdfService) : ControllerBase
{
    // ---- Plantillas ----

    [HttpGet("plantillas")]
    public async Task<ActionResult<IEnumerable<PlantillaHorarioItem>>> ListarPlantillas()
        => Ok(await service.ListarPlantillasAsync());

    [HttpGet("plantillas/{id:int}")]
    public async Task<ActionResult<PlantillaHorarioItem>> ObtenerPlantilla(int id)
    {
        var p = await service.ObtenerPlantillaAsync(id);
        return p is null ? NotFound() : Ok(p);
    }

    [HttpPost("plantillas")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<ActionResult<int>> CrearPlantilla([FromBody] CrearPlantillaRequest req)
        => Ok(await service.CrearPlantillaAsync(req));

    [HttpPut("plantillas/{id:int}")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> ActualizarPlantilla(int id, [FromBody] CrearPlantillaRequest req)
    {
        await service.ActualizarPlantillaAsync(id, req);
        return NoContent();
    }

    [HttpDelete("plantillas/{id:int}")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> EliminarPlantilla(int id)
    {
        await service.EliminarPlantillaAsync(id);
        return NoContent();
    }

    // ---- Restricciones ----

    [HttpPost("plantillas/{id:int}/restricciones")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<ActionResult<int>> AgregarRestriccion(int id, [FromBody] AgregarRestriccionRequest req)
        => Ok(await service.AgregarRestriccionAsync(id, req));

    [HttpDelete("restricciones/{id:int}")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> EliminarRestriccion(int id)
    {
        await service.EliminarRestriccionAsync(id);
        return NoContent();
    }

    [HttpPatch("restricciones/{id:int}/toggle")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> ToggleRestriccion(int id)
    {
        await service.ToggleRestriccionAsync(id);
        return NoContent();
    }

    // ---- Validación y preview ----

    [HttpGet("plantillas/{id:int}/validar")]
    public async Task<ActionResult<ValidacionHorarioResult>> Validar(int id)
    {
        try { return Ok(await service.ValidarConflictosAsync(id)); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpPost("plantillas/{id:int}/preview")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<ActionResult<PreviewHorarioResult>> Preview(int id, [FromBody] GenerarHorarioRequest req)
    {
        try { return Ok(await service.PreviewHorarioAsync(id, req)); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    // ---- Generar y ver generados ----

    [HttpPost("plantillas/{id:int}/generar-masivo")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<ActionResult<GenerarMasivoResponse>> GenerarMasivo(int id, [FromBody] GenerarMasivoRequest req)
    {
        try { return Ok(await service.GenerarHorarioMasivoAsync(id, req)); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpPost("plantillas/{id:int}/generar")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<ActionResult<HorarioGeneradoDetalle>> Generar(int id, [FromBody] GenerarHorarioRequest req)
    {
        try { return Ok(await service.GenerarHorarioAsync(id, req)); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpGet("generados")]
    public async Task<ActionResult<IEnumerable<HorarioGeneradoResumen>>> ListarGenerados()
        => Ok(await service.ListarGeneradosAsync());

    [HttpGet("generados/{id:int}")]
    public async Task<ActionResult<HorarioGeneradoDetalle>> ObtenerGenerado(int id)
    {
        var g = await service.ObtenerGeneradoAsync(id);
        return g is null ? NotFound() : Ok(g);
    }

    [HttpPatch("generados/{id:int}/estado")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambiarEstadoHorarioRequest req)
    {
        await service.CambiarEstadoAsync(id, req.Estado);
        return NoContent();
    }

    [HttpPost("generados/{id:int}/activar")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> Activar(int id)
    {
        try
        {
            await service.ActivarHorarioAsync(id);
            return NoContent();
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpDelete("generados/{id:int}")]
    [Authorize(Roles = "Administracion,Jefes")]
    public async Task<IActionResult> EliminarGenerado(int id)
    {
        await service.EliminarGeneradoAsync(id);
        return NoContent();
    }

    // ---- Exportar ----

    [HttpGet("generados/{id:int}/exportar/pdf")]
    public async Task<IActionResult> ExportarPdf(int id)
    {
        var detalle = await service.ObtenerGeneradoAsync(id);
        if (detalle is null) return NotFound();
        var bytes = pdfService.Generar(detalle);
        return File(bytes, "application/pdf", $"horario_{id}.pdf");
    }

    [HttpGet("generados/{id:int}/exportar/excel")]
    public async Task<IActionResult> ExportarExcel(int id)
    {
        var detalle = await service.ObtenerGeneradoAsync(id);
        if (detalle is null) return NotFound();
        var bytes = Common.Export.ExportService.GenerarExcelHorario(detalle);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"horario_{id}.xlsx");
    }
}
