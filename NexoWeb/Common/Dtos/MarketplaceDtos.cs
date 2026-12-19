namespace NexoWeb.Common.Dtos;

// ── Configuración de tienda ───────────────────────────────────
public record ConfiguracionTiendaItem(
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
public record DashboardMarketplaceItem(
    int PedidosHoy, decimal IngresosMes,
    int PendientesConfirmar, int ProductosAgotados, int PedidosMes
);

// ── Productos en tienda ───────────────────────────────────────
public record ProductoTiendaItem(
    int ArticuloID, string Nombre, string Referencia,
    string? ImagenUrl, decimal PPublico, decimal Stock,
    bool VisibleTienda, string? GrupoMayor, int VariantesCount
);

public record ToggleVisibilidadRequest(bool VisibleTienda);
public record ToggleVisibilidadMasivoRequest(int[] ArticuloIds, bool VisibleTienda);

// ── Pedidos ───────────────────────────────────────────────────
public record PedidoItem(
    int PedidoID, DateTime Fecha, string Estado,
    string ClienteNombre, string ClienteEmail,
    string? ClienteTelefono, string? ClienteNIT, string? ClienteDireccion,
    decimal Subtotal, decimal Descuento, decimal Total,
    string? MetodoPago, string TipoEntrega,
    int? FacturaID, string? NumeroGuia, string? Notas
);

public record PedidoLineaItem(
    int LineaID, int ArticuloID,
    string NombreArticulo, string? Referencia,
    decimal Cantidad, decimal PrecioUnitario, decimal Total
);

public record ConfirmarPedidoRequest(int CentroCostoID);
public record DespacharPedidoRequest(string? NumeroGuia);

// ── Cupones ───────────────────────────────────────────────────
public record CuponItem(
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

// ── Catálogo público (endpoints sin auth) ────────────────────
public record ProductoPublicoItem(
    int ArticuloID, string Nombre, string Referencia,
    string? ImagenUrl, decimal PPublico, decimal Stock,
    string? GrupoMayor, bool TieneVariantes,
    List<VariantePublicaItem>? Variantes
);

public record VariantePublicaItem(
    int ArticuloID, string? NombreVariante, string? Referencia,
    decimal PPublico, decimal Stock, string? Talla, string? Color
);

public record TiendaInfoPublica(
    string NombreTienda, string? LogoUrl, string? BannerUrl,
    string ColorPrimario, string? WompiPublicKey,
    bool MostrarStock, bool PermiteRetiro, string? WhatsApp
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
