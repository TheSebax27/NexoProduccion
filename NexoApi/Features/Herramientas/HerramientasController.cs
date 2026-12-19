using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NexoApi.Features.Herramientas;

[ApiController]
[Route("api/herramientas")]
[Authorize]
public class HerramientasController : ControllerBase
{
    private readonly HerramientasService _svc;

    public HerramientasController(HerramientasService svc) => _svc = svc;

    // ─── CSV → Excel ──────────────────────────────────────────────────────────

    [HttpPost("convertir/csv-excel")]
    public ActionResult<ConversionResponse> CsvToExcel([FromBody] CsvConversionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Base64)) return BadRequest(new { error = "Base64 requerido." });

        byte[] bytes;
        try { bytes = Convert.FromBase64String(req.Base64); }
        catch { return BadRequest(new { error = "Base64 inválido." }); }

        var csvText   = System.Text.Encoding.UTF8.GetString(bytes);
        var sep       = (req.Delimitador ?? ",") switch { ";" => ';', "\t" => '\t', _ => ',' };
        var nombre    = string.IsNullOrWhiteSpace(req.Nombre) ? "archivo" : req.Nombre;

        var (nombreSalida, excelBytes) = _svc.CsvToExcel(csvText, nombre, sep);
        return Ok(new ConversionResponse(nombreSalida, Convert.ToBase64String(excelBytes)));
    }

    // ─── Excel → CSV ──────────────────────────────────────────────────────────

    [HttpPost("convertir/excel-csv")]
    public ActionResult<ConversionResponse> ExcelToCsv([FromBody] Base64Request req)
    {
        if (string.IsNullOrWhiteSpace(req.Base64)) return BadRequest(new { error = "Base64 requerido." });

        byte[] bytes;
        try { bytes = Convert.FromBase64String(req.Base64); }
        catch { return BadRequest(new { error = "Base64 inválido." }); }

        var nombre = string.IsNullOrWhiteSpace(req.Nombre) ? "archivo" : req.Nombre;
        using var ms = new MemoryStream(bytes);
        var (nombreSalida, csv) = _svc.ExcelToCsv(ms, nombre);
        var csvBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(csv));
        return Ok(new ConversionResponse(nombreSalida, csvBase64));
    }

    // ─── Transcripción de audio (Whisper local) ───────────────────────────────

    [HttpPost("transcribir")]
    public async Task<ActionResult<TranscripcionResponse>> Transcribir([FromBody] TranscripcionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Base64)) return BadRequest(new { error = "Base64 requerido." });

        byte[] audioBytes;
        try { audioBytes = Convert.FromBase64String(req.Base64); }
        catch { return BadRequest(new { error = "Base64 inválido." }); }

        var formato = req.Formato?.ToLower() ?? "wav";
        var idioma  = req.Idioma ?? "es";

        var resultado = await _svc.TranscribirAsync(audioBytes, formato, idioma);
        return Ok(new TranscripcionResponse(resultado.Texto, resultado.ModeloListo, resultado.Mensaje));
    }
}

// ─── DTOs ─────────────────────────────────────────────────────────────────────

public record CsvConversionRequest(string Base64, string? Nombre, string? Delimitador);
public record Base64Request(string Base64, string? Nombre);
public record ConversionResponse(string Nombre, string Base64);
public record TranscripcionRequest(string Base64, string? Formato, string? Idioma);
public record TranscripcionResponse(string Texto, bool ModeloListo, string? Mensaje);
