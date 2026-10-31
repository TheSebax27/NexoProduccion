using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexoApi.Features.Compras.Dtos;

namespace NexoApi.Features.Compras;

[ApiController]
[Route("api/compras")]
[Authorize]
public class ImportarXmlController : ControllerBase
{
    private readonly IXmlComprasService _xmlService;
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    public ImportarXmlController(IXmlComprasService xmlService)
    {
        _xmlService = xmlService;
    }

    /// <summary>
    /// Parsea un XML (o ZIP con un XML) de factura electrónica DIAN UBL 2.1
    /// y devuelve un borrador de OC con líneas resueltas y sin resolver.
    /// </summary>
    [HttpPost("importar-xml")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<OrdenCompraXmlDraft>> ImportarXml(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest("Debe adjuntar un archivo .xml o .zip.");

        if (file.Length > MaxFileSizeBytes)
            return BadRequest("El archivo supera el límite de 5 MB.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not ".xml" and not ".zip")
            return BadRequest("Solo se aceptan archivos .xml o .zip.");

        try
        {
            await using var stream = file.OpenReadStream();
            var draft = await _xmlService.ParsearXmlAsync(stream, file.FileName);
            return Ok(draft);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Error al procesar el archivo: {ex.Message}" });
        }
    }
}
