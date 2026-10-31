using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Features.Reportes.Dtos;

namespace NexoApi.Features.Reportes;

[ApiController]
[Route("api/reportes")]
[Authorize]
public class ReportesController : ControllerBase
{
    private readonly IReportesService _svc;
    public ReportesController(IReportesService svc) => _svc = svc;

    [HttpGet]
    public IActionResult ListarTipos() => Ok(_svc.ListarReportes());

    [HttpPost("ejecutar")]
    public async Task<IActionResult> Ejecutar([FromBody] ReporteRequest req)
    {
        var filas = await _svc.EjecutarAsync(req);
        return Ok(filas);
    }

    [HttpPost("exportar")]
    public async Task<IActionResult> Exportar([FromBody] ReporteRequest req)
    {
        var bytes    = await _svc.ExportarExcelAsync(req);
        var filename = $"reporte_{req.Tipo}_{DateTime.Today:yyyy-MM-dd}.xlsx";
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            filename);
    }

    [HttpPost("exportar-pdf")]
    public async Task<IActionResult> ExportarPdf([FromBody] ReporteRequest req)
    {
        var bytes    = await _svc.ExportarPdfAsync(req);
        var filename = $"reporte_{req.Tipo}_{DateTime.Today:yyyy-MM-dd}.pdf";
        return File(bytes, "application/pdf", filename);
    }

    [HttpGet("comparativo-sedes")]
    public async Task<IActionResult> ComparativoSedes(
        [FromQuery] DateTime? desde,
        [FromQuery] DateTime? hasta)
    {
        var hoy   = DateTime.Today;
        var d     = desde ?? new DateTime(hoy.Year, hoy.Month, 1);
        var h     = hasta ?? hoy;
        var items = await _svc.ComparativoSedesAsync(d, h);
        return Ok(items);
    }
}
