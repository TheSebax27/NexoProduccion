namespace NexoWeb.Common.Dtos;

public record ConfiguracionEmpresaResponse(
    string NombreEmpresa, string? NombrePropietario,
    string? LogoBase64, string? LogoContentType,
    bool UsaVisions,
    bool ManejarVencimientos, int DiasAlertaVencimiento, string ModoLotes,
    string ModoNroDoc, long UltimoNroDocSecuencial,
    bool VentaDesdeReceta,
    bool SistemaMedidas,
    bool VenderSinStock = false,
    bool PreciosPorSede = false,
    bool SistemaTextil = false);

public record ActualizarNombreEmpresaRequest(string NombreEmpresa, string? NombrePropietario);
public record ActualizarLogoEmpresaRequest(string Base64, string ContentType);
public record ActualizarUsaVisionsRequest(bool UsaVisions);
public record ActualizarConfigInventarioRequest(bool ManejarVencimientos, int DiasAlertaVencimiento, string ModoLotes);
public record ConfigNroDocResponse(string ModoNroDoc, long UltimoNroDocSecuencial);
public record ActualizarConfigNroDocRequest(string ModoNroDoc, long UltimoNroDocSecuencial);
public record ActualizarVentaDesdeRecetaRequest(bool VentaDesdeReceta);
public record ActualizarSistemaMedidasRequest(bool SistemaMedidas);
public record ActualizarVenderSinStockRequest(bool VenderSinStock);
public record ActualizarPreciosPorSedeRequest(bool PreciosPorSede);
public record ActualizarSistemaTextilRequest(bool SistemaTextil);

// Dimensiones físicas por artículo (módulo Sistema de Medidas)
public record MedidaArticuloResponse(
    int ArticuloID,
    decimal? Largo, decimal? Ancho, decimal? Espesor, decimal? Diametro,
    string UnidadMedida, string? Notas);

public record ActualizarMedidaRequest(
    decimal? Largo, decimal? Ancho, decimal? Espesor, decimal? Diametro,
    string UnidadMedida, string? Notas);
