namespace NexoApi.Features.Marketplace.Dtos;

// ── Configuración ─────────────────────────────────────────────
public record ConfiguracionTiendaRow(
    int TiendaID, int CentroCostoID, string NombreTienda,
    string? LogoUrl, string? BannerUrl, string ColorPrimario,
    string? WompiPublicKey, string? WompiPrivateKey, int? BodegaID,
    bool MostrarStock, bool PermiteRetiro, bool Activo,
    string? WhatsApp
);

public record GuardarConfiguracionTiendaRequest(
    string NombreTienda, string? LogoUrl, string? BannerUrl,
    string ColorPrimario, string? WompiPublicKey, string? WompiPrivateKey, int? BodegaID,
    bool MostrarStock, bool PermiteRetiro, bool Activo,
    string? WhatsApp
);

// ── Dashboard ─────────────────────────────────────────────────
public record DashboardMarketplaceRow(
    int PedidosHoy, decimal IngresosMes,
    int PendientesConfirmar, int ProductosAgotados,
    int PedidosMes
);

// ── Productos tienda ─────────────────────────────────────────
public record ProductoTiendaRow(
    int ArticuloID, string Nombre, string Referencia,
    string? ImagenUrl, decimal PPublico, decimal Stock,
    bool VisibleTienda, string? GrupoMayor, int VariantesCount
);

public record ToggleVisibilidadRequest(bool VisibleTienda);
public record ToggleVisibilidadMasivoRequest(int[] ArticuloIds, bool VisibleTienda);

// ── Pedidos ───────────────────────────────────────────────────
public record PedidoRow(
    int PedidoID, DateTime Fecha, string Estado,
    string ClienteNombre, string ClienteEmail,
    string? ClienteTelefono, string? ClienteNIT,
    decimal Subtotal, decimal Descuento, decimal Total,
    string? MetodoPago, string TipoEntrega,
    int? FacturaID, string? NumeroGuia, string? Notas,
    string? ClienteDireccion
);

public record PedidoLineaRow(
    int LineaID, int PedidoID, int ArticuloID,
    string NombreArticulo, string? Referencia,
    decimal Cantidad, decimal PrecioUnitario, decimal Total
);

public record DespacharPedidoRequest(string? NumeroGuia);

// ── Catálogo público ─────────────────────────────────────────
public record ProductoPublicoRow(
    int ArticuloID, string Nombre, string Referencia,
    string? ImagenUrl, decimal PPublico, decimal Stock,
    string? GrupoMayor, int VariantesCount, string? Descripcion
);

public record VariantePublicaRow(
    int ArticuloID, string? NombreVariante, string? Referencia,
    decimal PPublico, decimal Stock, string? Talla, string? Color
);

public record TiendaInfoRow(
    string NombreTienda, string? LogoUrl, string? BannerUrl,
    string ColorPrimario, string? WompiPublicKey,
    bool MostrarStock, bool PermiteRetiro, string? WhatsApp
);

// ── Cupones ───────────────────────────────────────────────────
public record CuponRow(
    int CuponID, string Codigo, string? Descripcion,
    string Tipo, decimal Valor, decimal MontoMinimo,
    int? UsosMaximos, int UsosActuales,
    DateOnly? FechaDesde, DateOnly? FechaHasta, bool Activo,
    bool EsAutomatico
);

public record CrearCuponRequest(
    string Codigo, string? Descripcion,
    string Tipo, decimal Valor, decimal MontoMinimo,
    int? UsosMaximos, DateOnly? FechaDesde, DateOnly? FechaHasta,
    bool EsAutomatico = false
);

public record ValidarCuponResponse(
    bool Valido, string? Error, string? Descripcion,
    string? Tipo, decimal Descuento
);

// ── Checkout ─────────────────────────────────────────────────
public record CrearPedidoRequest(
    string ClienteNombre, string ClienteEmail,
    string? ClienteTelefono, string? ClienteDireccion,
    string? ClienteNIT, string TipoEntrega, string? Notas,
    List<LineaCheckoutItem> Lineas,
    string? CodigoCupon = null
);

public record LineaCheckoutItem(int ArticuloID, decimal Cantidad);

public record CrearPedidoResponse(
    int PedidoID, string WompiReferencia,
    decimal Subtotal, decimal Descuento, decimal Total,
    long TotalCentavos
);

// ── Webhook Wompi ─────────────────────────────────────────────
public record WompiWebhookPayload(WompiWebhookData Data);
public record WompiWebhookData(WompiTransaction Transaction);
public record WompiTransaction(
    string Id, string Reference, string Status,
    decimal AmountInCents, string Currency,
    string PaymentMethodType
);
