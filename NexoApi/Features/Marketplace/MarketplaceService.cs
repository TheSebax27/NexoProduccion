using System.Data;
using System.Text;
using Dapper;
using Microsoft.Extensions.Caching.Memory;
using NexoApi.Common.Data;
using NexoApi.Features.Email;
using NexoApi.Features.Marketplace.Dtos;

namespace NexoApi.Features.Marketplace;

public interface IMarketplaceService
{
    // Config
    Task<ConfiguracionTiendaRow?> ObtenerConfigAsync(int centroCostoId);
    Task GuardarConfigAsync(int centroCostoId, GuardarConfiguracionTiendaRequest req);

    // Dashboard
    Task<DashboardMarketplaceRow> ObtenerDashboardAsync(int centroCostoId);

    // Productos tienda (admin)
    Task<IEnumerable<ProductoTiendaRow>> ListarProductosTiendaAsync(
        int centroCostoId, bool? soloVisibles, bool? soloConStock, string? busqueda, int? grupoMayorId);
    Task ToggleVisibilidadAsync(int articuloId, int centroCostoId, bool visible);
    Task ToggleVisibilidadMasivoAsync(int[] articuloIds, int centroCostoId, bool visible);

    // Pedidos (admin)
    Task<IEnumerable<PedidoRow>> ListarPedidosAsync(int centroCostoId, string? estado);
    Task<(PedidoRow? Pedido, IEnumerable<PedidoLineaRow> Lineas)> ObtenerPedidoAsync(int pedidoId, int centroCostoId);
    Task ConfirmarPedidoAsync(int pedidoId, int centroCostoId, int usuarioId);
    Task DespacharPedidoAsync(int pedidoId, int centroCostoId, DespacharPedidoRequest req);
    Task CancelarPedidoAsync(int pedidoId, int centroCostoId);

    // Cupones (admin)
    Task<IEnumerable<CuponRow>> ListarCuponesAsync(int centroCostoId);
    Task<int> CrearCuponAsync(int centroCostoId, CrearCuponRequest req);
    Task ToggleCuponAsync(int cuponId, int centroCostoId, bool activo);
    Task EliminarCuponAsync(int cuponId, int centroCostoId);

    // Catálogo público
    Task<TiendaInfoRow?> ObtenerInfoPublicaAsync(int centroCostoId);
    Task<IEnumerable<ProductoPublicoRow>> ListarCatalogoPublicoAsync(int centroCostoId, string? busqueda, string? grupo);
    Task<(ProductoPublicoRow? Producto, IEnumerable<VariantePublicaRow> Variantes)> ObtenerProductoPublicoAsync(int articuloId, int centroCostoId);

    // Checkout
    Task<ValidarCuponResponse> ValidarCuponPublicoAsync(int centroCostoId, string codigo, decimal subtotal);
    Task<CrearPedidoResponse> CrearPedidoAsync(int centroCostoId, CrearPedidoRequest req);
    Task<bool> ConfirmarPagoWompiAsync(string wompiReferencia, string transaccionId, string metodoPago);
}

public class MarketplaceService(
    IDbConnectionFactory _dbf,
    IEmailService email,
    IMemoryCache cache
) : IMarketplaceService
{
    private static readonly TimeSpan CatalogoTtl = TimeSpan.FromMinutes(2);

    private void InvalidarCachesCatalogo(int centroCostoId)
    {
        cache.Remove($"catalogo_token_{centroCostoId}");
    }

    // ── Configuración ────────────────────────────────────────

    public async Task<ConfiguracionTiendaRow?> ObtenerConfigAsync(int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryFirstOrDefaultAsync<ConfiguracionTiendaRow>(
            "SELECT * FROM Comercio.ConfiguracionTienda WHERE CentroCostoID = @CcId",
            new { CcId = centroCostoId });
    }

    public async Task GuardarConfigAsync(int centroCostoId, GuardarConfiguracionTiendaRequest req)
    {
        using var c = _dbf.CreateConnection();
        var existe = await c.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Comercio.ConfiguracionTienda WHERE CentroCostoID = @CcId",
            new { CcId = centroCostoId });

        if (existe == 0)
        {
            await c.ExecuteAsync(@"
                INSERT INTO Comercio.ConfiguracionTienda
                    (CentroCostoID, NombreTienda, LogoUrl, BannerUrl, ColorPrimario,
                     WompiPublicKey, WompiPrivateKey, BodegaID, MostrarStock, PermiteRetiro, Activo, WhatsApp)
                VALUES
                    (@CcId, @NombreTienda, @LogoUrl, @BannerUrl, @ColorPrimario,
                     @WompiPublicKey, @WompiPrivateKey, @BodegaID, @MostrarStock, @PermiteRetiro, @Activo, @WhatsApp)",
                new { CcId = centroCostoId, req.NombreTienda, req.LogoUrl, req.BannerUrl,
                      req.ColorPrimario, req.WompiPublicKey, req.WompiPrivateKey, req.BodegaID,
                      req.MostrarStock, req.PermiteRetiro, req.Activo, req.WhatsApp });
        }
        else
        {
            await c.ExecuteAsync(@"
                UPDATE Comercio.ConfiguracionTienda SET
                    NombreTienda    = @NombreTienda,    LogoUrl         = @LogoUrl,
                    BannerUrl       = @BannerUrl,       ColorPrimario   = @ColorPrimario,
                    WompiPublicKey  = @WompiPublicKey,  WompiPrivateKey = @WompiPrivateKey,
                    BodegaID        = @BodegaID,        MostrarStock    = @MostrarStock,
                    PermiteRetiro   = @PermiteRetiro,   Activo          = @Activo,
                    WhatsApp        = @WhatsApp
                WHERE CentroCostoID = @CcId",
                new { CcId = centroCostoId, req.NombreTienda, req.LogoUrl, req.BannerUrl,
                      req.ColorPrimario, req.WompiPublicKey, req.WompiPrivateKey, req.BodegaID,
                      req.MostrarStock, req.PermiteRetiro, req.Activo, req.WhatsApp });
        }

        InvalidarCachesCatalogo(centroCostoId);
    }

    // ── Dashboard ────────────────────────────────────────────

    public async Task<DashboardMarketplaceRow> ObtenerDashboardAsync(int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryFirstAsync<DashboardMarketplaceRow>(@"
            SELECT
                (SELECT COUNT(*) FROM Comercio.Pedidos
                 WHERE CentroCostoID = @CcId
                   AND CAST(Fecha AS date) = CAST(SYSUTCDATETIME() AS date)
                   AND Estado <> 'Cancelado') AS PedidosHoy,

                ISNULL((SELECT SUM(Total) FROM Comercio.Pedidos
                 WHERE CentroCostoID = @CcId
                   AND MONTH(Fecha) = MONTH(SYSUTCDATETIME())
                   AND YEAR(Fecha)  = YEAR(SYSUTCDATETIME())
                   AND Estado NOT IN ('Cancelado', 'Pendiente')), 0) AS IngresosMes,

                (SELECT COUNT(*) FROM Comercio.Pedidos
                 WHERE CentroCostoID = @CcId
                   AND Estado = 'Pagado') AS PendientesConfirmar,

                (SELECT COUNT(*) FROM Catalogo.Tarjetas t
                 WHERE t.VisibleTienda = 1 AND t.Activo = 1 AND t.ArticuloPadreID IS NULL
                   AND ISNULL((SELECT SUM(s.CantidadActual) FROM Inventario.InventarioStock s
                               WHERE s.ArticuloID = t.ArticuloID), 0)
                     - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                               JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                               WHERE pl.ArticuloID = t.ArticuloID
                                 AND p.Estado IN ('Pendiente','Pagado')), 0) <= 0
                ) AS ProductosAgotados,

                (SELECT COUNT(*) FROM Comercio.Pedidos
                 WHERE CentroCostoID = @CcId
                   AND MONTH(Fecha) = MONTH(SYSUTCDATETIME())
                   AND YEAR(Fecha)  = YEAR(SYSUTCDATETIME())
                   AND Estado <> 'Cancelado') AS PedidosMes",
            new { CcId = centroCostoId });
    }

    // ── Productos tienda (admin) ─────────────────────────────

    public async Task<IEnumerable<ProductoTiendaRow>> ListarProductosTiendaAsync(
        int centroCostoId, bool? soloVisibles, bool? soloConStock, string? busqueda, int? grupoMayorId)
    {
        using var c = _dbf.CreateConnection();
        var rows = await c.QueryAsync<ProductoTiendaRow>(@"
            SELECT
                t.ArticuloID, t.Nombre, t.Referencia, t.ImagenUrl, t.PPublico,
                ISNULL((SELECT SUM(s.CantidadActual) FROM Inventario.InventarioStock s
                        WHERE s.ArticuloID = t.ArticuloID), 0)
                - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                          JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                          WHERE pl.ArticuloID = t.ArticuloID
                            AND p.Estado IN ('Pendiente','Pagado')), 0) AS Stock,
                ISNULL(t.VisibleTienda, 0) AS VisibleTienda,
                gm.Nombre AS GrupoMayor,
                (SELECT COUNT(*) FROM Catalogo.Tarjetas v WHERE v.ArticuloPadreID = t.ArticuloID) AS VariantesCount
            FROM Catalogo.Tarjetas t
            LEFT JOIN Catalogo.GruposMayor gm ON gm.GrupoMayorID = t.GrupoMayorID
            WHERE t.Activo = 1
              AND t.ArticuloPadreID IS NULL
              AND (@Busqueda IS NULL OR t.Nombre LIKE '%' + @Busqueda + '%'
                                    OR t.Referencia LIKE '%' + @Busqueda + '%')
              AND (@GrupoMayorId IS NULL OR t.GrupoMayorID = @GrupoMayorId)
              AND (@SoloVisibles IS NULL OR t.VisibleTienda = @SoloVisibles)
            ORDER BY t.Nombre",
            new { Busqueda = busqueda, GrupoMayorId = grupoMayorId, SoloVisibles = soloVisibles });

        if (soloConStock == true) rows = rows.Where(r => r.Stock > 0);
        return rows;
    }

    public async Task ToggleVisibilidadAsync(int articuloId, int centroCostoId, bool visible)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(
            "UPDATE Catalogo.Tarjetas SET VisibleTienda = @Visible WHERE ArticuloID = @Id AND CentroCostoID = @CcId",
            new { Visible = visible, Id = articuloId, CcId = centroCostoId });
    }

    public async Task ToggleVisibilidadMasivoAsync(int[] articuloIds, int centroCostoId, bool visible)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(
            "UPDATE Catalogo.Tarjetas SET VisibleTienda = @Visible WHERE ArticuloID IN @Ids AND CentroCostoID = @CcId",
            new { Visible = visible, Ids = articuloIds, CcId = centroCostoId });
    }

    // ── Pedidos (admin) ──────────────────────────────────────

    public async Task<IEnumerable<PedidoRow>> ListarPedidosAsync(int centroCostoId, string? estado)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryAsync<PedidoRow>(@"
            SELECT PedidoID, Fecha, Estado, ClienteNombre, ClienteEmail,
                   ClienteTelefono, ClienteNIT, ClienteDireccion,
                   ISNULL(Subtotal, Total) AS Subtotal,
                   ISNULL(Descuento, 0) AS Descuento,
                   Total, MetodoPago, TipoEntrega, FacturaID, NumeroGuia, Notas
            FROM Comercio.Pedidos
            WHERE CentroCostoID = @CcId
              AND (@Estado IS NULL OR Estado = @Estado)
            ORDER BY Fecha DESC",
            new { CcId = centroCostoId, Estado = estado });
    }

    public async Task<(PedidoRow? Pedido, IEnumerable<PedidoLineaRow> Lineas)>
        ObtenerPedidoAsync(int pedidoId, int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        var pedido = await c.QueryFirstOrDefaultAsync<PedidoRow>(@"
            SELECT PedidoID, Fecha, Estado, ClienteNombre, ClienteEmail,
                   ClienteTelefono, ClienteNIT, ClienteDireccion,
                   ISNULL(Subtotal, Total) AS Subtotal,
                   ISNULL(Descuento, 0) AS Descuento,
                   Total, MetodoPago, TipoEntrega, FacturaID, NumeroGuia, Notas
            FROM Comercio.Pedidos
            WHERE PedidoID = @Id AND CentroCostoID = @CcId",
            new { Id = pedidoId, CcId = centroCostoId });

        var lineas = pedido is null
            ? Enumerable.Empty<PedidoLineaRow>()
            : await c.QueryAsync<PedidoLineaRow>(@"
                SELECT LineaID, PedidoID, ArticuloID, NombreArticulo,
                       Referencia, Cantidad, PrecioUnitario, Total
                FROM Comercio.PedidoLineas WHERE PedidoID = @Id",
                new { Id = pedidoId });

        return (pedido, lineas);
    }

    public async Task ConfirmarPedidoAsync(int pedidoId, int centroCostoId, int usuarioId)
    {
        using var c = _dbf.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        try
        {
            var pedido = await c.QueryFirstOrDefaultAsync<dynamic>(@"
                SELECT PedidoID, ClienteNombre, ClienteEmail, ClienteTelefono,
                       ClienteNIT, Total, TipoEntrega
                FROM Comercio.Pedidos
                WHERE PedidoID = @Id AND CentroCostoID = @CcId AND Estado = 'Pagado'",
                new { Id = pedidoId, CcId = centroCostoId }, tx);

            if (pedido is null) throw new InvalidOperationException("Pedido no encontrado o no está en estado Pagado.");

            var clienteId = await c.ExecuteScalarAsync<int?>(@"
                SELECT ClienteID FROM Crm.Clientes WHERE Email = @Email",
                new { Email = (string)pedido.ClienteEmail }, tx);

            if (clienteId is null)
            {
                clienteId = await c.ExecuteScalarAsync<int>(@"
                    INSERT INTO Crm.Clientes (Nombre, NIT, Email, Telefono, FechaCreacion, CentroCostoID)
                    OUTPUT INSERTED.ClienteID
                    VALUES (@Nombre, @NIT, @Email, @Telefono, SYSUTCDATETIME(), @CcId)",
                    new { Nombre = (string)pedido.ClienteNombre,
                          NIT    = pedido.ClienteNIT is null ? (object)DBNull.Value : (string)pedido.ClienteNIT,
                          Email  = (string)pedido.ClienteEmail,
                          Telefono = pedido.ClienteTelefono is null ? (object)DBNull.Value : (string)pedido.ClienteTelefono,
                          CcId = centroCostoId }, tx);
            }

            var facturaId = await c.ExecuteScalarAsync<int>(@"
                INSERT INTO Facturacion.Facturas
                    (ClienteID, Fecha, TipDoc, CentroCostoID, UsuarioID, StockDescontado)
                    OUTPUT INSERTED.FacturaID
                VALUES (@ClienteID, CAST(SYSUTCDATETIME() AS date), 'FACTURA', @CcId, @UsuarioId, 1)",
                new { ClienteID = clienteId!.Value, CcId = centroCostoId, UsuarioId = usuarioId }, tx);

            await c.ExecuteAsync(@"
                INSERT INTO Facturacion.FacturaLineas (FacturaID, ArticuloID, Cantidad, PrecioUnitario)
                SELECT @FacturaID, pl.ArticuloID, pl.Cantidad, pl.PrecioUnitario
                FROM Comercio.PedidoLineas pl WHERE pl.PedidoID = @PedidoId",
                new { FacturaID = facturaId, PedidoId = pedidoId }, tx);

            await c.ExecuteAsync(@"
                INSERT INTO Kardex.Movimientos
                    (ArticuloID, Tipo, Cantidad, Referencia, Fecha, UsuarioID, CentroCostoID)
                SELECT pl.ArticuloID, 'VENTA_ONLINE', -pl.Cantidad,
                       'PED-' + CAST(@PedidoId AS nvarchar), SYSUTCDATETIME(), @UsuarioId, @CcId
                FROM Comercio.PedidoLineas pl WHERE pl.PedidoID = @PedidoId",
                new { PedidoId = pedidoId, UsuarioId = usuarioId, CcId = centroCostoId }, tx);

            var bodegaId = await c.ExecuteScalarAsync<int?>(
                "SELECT BodegaID FROM Comercio.ConfiguracionTienda WHERE CentroCostoID = @CcId",
                new { CcId = centroCostoId }, tx);

            if (bodegaId.HasValue)
            {
                await c.ExecuteAsync(@"
                    UPDATE s SET s.CantidadActual = s.CantidadActual - pl.Cantidad,
                                 s.FechaUltimaActualizacion = SYSUTCDATETIME()
                    FROM Inventario.InventarioStock s
                    JOIN Comercio.PedidoLineas pl ON pl.ArticuloID = s.ArticuloID
                    WHERE pl.PedidoID = @PedidoId AND s.BodegaID = @BodegaId",
                    new { PedidoId = pedidoId, BodegaId = bodegaId.Value }, tx);
            }
            else
            {
                await c.ExecuteAsync(@"
                    UPDATE s SET s.CantidadActual = s.CantidadActual - pl.Cantidad,
                                 s.FechaUltimaActualizacion = SYSUTCDATETIME()
                    FROM Inventario.InventarioStock s
                    JOIN Comercio.PedidoLineas pl ON pl.ArticuloID = s.ArticuloID
                    WHERE pl.PedidoID = @PedidoId
                      AND s.StockID = (SELECT TOP 1 StockID FROM Inventario.InventarioStock
                                       WHERE ArticuloID = pl.ArticuloID
                                       ORDER BY CantidadActual DESC)",
                    new { PedidoId = pedidoId }, tx);
            }

            await c.ExecuteAsync(@"
                UPDATE Comercio.Pedidos
                SET Estado = 'Confirmado', FacturaID = @FacturaId, FechaModificacion = SYSUTCDATETIME()
                WHERE PedidoID = @PedidoId",
                new { FacturaId = facturaId, PedidoId = pedidoId }, tx);

            tx.Commit();

            // Email de confirmación de pedido (best effort)
            await SendEmailConfirmacionPedidoAsync(pedidoId);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public async Task DespacharPedidoAsync(int pedidoId, int centroCostoId, DespacharPedidoRequest req)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(@"
            UPDATE Comercio.Pedidos
            SET Estado = 'Despachado', NumeroGuia = @Guia,
                FechaDespacho = SYSUTCDATETIME(), FechaModificacion = SYSUTCDATETIME()
            WHERE PedidoID = @Id AND CentroCostoID = @CcId AND Estado = 'Confirmado'",
            new { Guia = req.NumeroGuia, Id = pedidoId, CcId = centroCostoId });

        // Pre-fetch datos del pedido mientras HttpContext está vivo para el email background
        var emailData = await c.QueryFirstOrDefaultAsync<(string ClienteNombre, string ClienteEmail, string? ClienteDireccion)>(
            "SELECT ClienteNombre, ClienteEmail, ClienteDireccion FROM Comercio.Pedidos WHERE PedidoID = @Id",
            new { Id = pedidoId });

        if (emailData != default)
            _ = Task.Run(() => SendEmailDespachoPedidoAsync(pedidoId, emailData.ClienteNombre,
                emailData.ClienteEmail, emailData.ClienteDireccion, req.NumeroGuia));
    }

    public async Task CancelarPedidoAsync(int pedidoId, int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(@"
            UPDATE Comercio.Pedidos
            SET Estado = 'Cancelado', FechaModificacion = SYSUTCDATETIME()
            WHERE PedidoID = @Id AND CentroCostoID = @CcId
              AND Estado IN ('Pagado', 'Pendiente')",
            new { Id = pedidoId, CcId = centroCostoId });
    }

    // ── Cupones (admin) ──────────────────────────────────────

    public async Task<IEnumerable<CuponRow>> ListarCuponesAsync(int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryAsync<CuponRow>(@"
            SELECT CuponID, Codigo, Descripcion, Tipo, Valor, MontoMinimo,
                   UsosMaximos, UsosActuales, FechaDesde, FechaHasta, Activo,
                   CAST(ISNULL(EsAutomatico, 0) AS BIT) AS EsAutomatico
            FROM Comercio.Cupones WHERE CentroCostoID = @CcId
            ORDER BY FechaCreacion DESC",
            new { CcId = centroCostoId });
    }

    public async Task<int> CrearCuponAsync(int centroCostoId, CrearCuponRequest req)
    {
        using var c = _dbf.CreateConnection();
        return await c.ExecuteScalarAsync<int>(@"
            INSERT INTO Comercio.Cupones
                (CentroCostoID, Codigo, Descripcion, Tipo, Valor, MontoMinimo,
                 UsosMaximos, FechaDesde, FechaHasta, EsAutomatico)
                OUTPUT INSERTED.CuponID
            VALUES
                (@CcId, UPPER(@Codigo), @Descripcion, @Tipo, @Valor, @MontoMinimo,
                 @UsosMaximos, @FechaDesde, @FechaHasta, @EsAutomatico)",
            new { CcId = centroCostoId, Codigo = req.Codigo, req.Descripcion, req.Tipo,
                  req.Valor, req.MontoMinimo, req.UsosMaximos, req.FechaDesde, req.FechaHasta,
                  req.EsAutomatico });
    }

    public async Task ToggleCuponAsync(int cuponId, int centroCostoId, bool activo)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(
            "UPDATE Comercio.Cupones SET Activo = @Activo WHERE CuponID = @Id AND CentroCostoID = @CcId",
            new { Activo = activo, Id = cuponId, CcId = centroCostoId });
    }

    public async Task EliminarCuponAsync(int cuponId, int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        await c.ExecuteAsync(
            "DELETE FROM Comercio.Cupones WHERE CuponID = @Id AND CentroCostoID = @CcId AND UsosActuales = 0",
            new { Id = cuponId, CcId = centroCostoId });
    }

    // ── Catálogo público ─────────────────────────────────────

    public async Task<TiendaInfoRow?> ObtenerInfoPublicaAsync(int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryFirstOrDefaultAsync<TiendaInfoRow>(@"
            SELECT NombreTienda, LogoUrl, BannerUrl, ColorPrimario,
                   WompiPublicKey, MostrarStock, PermiteRetiro, WhatsApp
            FROM Comercio.ConfiguracionTienda
            WHERE CentroCostoID = @CcId AND Activo = 1",
            new { CcId = centroCostoId });
    }

    public async Task<IEnumerable<ProductoPublicoRow>> ListarCatalogoPublicoAsync(
        int centroCostoId, string? busqueda, string? grupo)
    {
        // Caché de 2 minutos para búsquedas vacías (homepage)
        if (string.IsNullOrEmpty(busqueda) && string.IsNullOrEmpty(grupo))
        {
            var key = $"catalogo_{centroCostoId}";
            if (cache.TryGetValue(key, out IEnumerable<ProductoPublicoRow>? cached) && cached is not null)
                return cached;

            var result = await QueryCatalogoPublicoAsync(centroCostoId, null, null);
            cache.Set(key, result, CatalogoTtl);
            return result;
        }

        return await QueryCatalogoPublicoAsync(centroCostoId, busqueda, grupo);
    }

    private async Task<IEnumerable<ProductoPublicoRow>> QueryCatalogoPublicoAsync(
        int centroCostoId, string? busqueda, string? grupo)
    {
        using var c = _dbf.CreateConnection();
        return await c.QueryAsync<ProductoPublicoRow>(@"
            SELECT
                t.ArticuloID, t.Nombre, t.Referencia, t.ImagenUrl, t.PPublico,
                ISNULL((SELECT SUM(s.CantidadActual) FROM Inventario.InventarioStock s
                        WHERE s.ArticuloID = t.ArticuloID), 0)
                - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                          JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                          WHERE pl.ArticuloID = t.ArticuloID
                            AND p.Estado IN ('Pendiente','Pagado')), 0) AS Stock,
                gm.Nombre AS GrupoMayor,
                (SELECT COUNT(*) FROM Catalogo.Tarjetas v WHERE v.ArticuloPadreID = t.ArticuloID) AS VariantesCount,
                t.Descripcion
            FROM Catalogo.Tarjetas t
            LEFT JOIN Catalogo.GruposMayor gm ON gm.GrupoMayorID = t.GrupoMayorID
            WHERE t.Activo = 1
              AND t.VisibleTienda = 1
              AND t.ArticuloPadreID IS NULL
              AND (@Busqueda IS NULL OR t.Nombre LIKE '%' + @Busqueda + '%')
              AND (@Grupo IS NULL OR gm.Nombre = @Grupo)
            ORDER BY t.Nombre",
            new { Busqueda = busqueda, Grupo = grupo });
    }

    public async Task<(ProductoPublicoRow? Producto, IEnumerable<VariantePublicaRow> Variantes)>
        ObtenerProductoPublicoAsync(int articuloId, int centroCostoId)
    {
        using var c = _dbf.CreateConnection();
        var producto = await c.QueryFirstOrDefaultAsync<ProductoPublicoRow>(@"
            SELECT t.ArticuloID, t.Nombre, t.Referencia, t.ImagenUrl, t.PPublico,
                   ISNULL((SELECT SUM(s.CantidadActual) FROM Inventario.InventarioStock s
                           WHERE s.ArticuloID = t.ArticuloID), 0)
                   - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                             JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                             WHERE pl.ArticuloID = t.ArticuloID
                               AND p.Estado IN ('Pendiente','Pagado')), 0) AS Stock,
                   gm.Nombre AS GrupoMayor,
                   (SELECT COUNT(*) FROM Catalogo.Tarjetas v WHERE v.ArticuloPadreID = t.ArticuloID) AS VariantesCount,
                   t.Descripcion
            FROM Catalogo.Tarjetas t
            LEFT JOIN Catalogo.GruposMayor gm ON gm.GrupoMayorID = t.GrupoMayorID
            WHERE t.ArticuloID = @Id AND t.Activo = 1 AND t.VisibleTienda = 1",
            new { Id = articuloId });

        var variantes = producto is null
            ? Enumerable.Empty<VariantePublicaRow>()
            : await c.QueryAsync<VariantePublicaRow>(@"
                SELECT v.ArticuloID,
                       v.NombreVariante,
                       v.Referencia,
                       v.PPublico,
                       ISNULL((SELECT SUM(s.CantidadActual) FROM Inventario.InventarioStock s
                               WHERE s.ArticuloID = v.ArticuloID), 0)
                       - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                                 JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                                 WHERE pl.ArticuloID = v.ArticuloID
                                   AND p.Estado IN ('Pendiente','Pagado')), 0) AS Stock,
                       vo_t.Valor AS Talla,
                       vo_c.Valor AS Color
                FROM Catalogo.Tarjetas v
                LEFT JOIN Textil.VarianteOpciones vo_t
                    ON vo_t.OpcionID = v.TallaOpcionID    -- columna que debe existir si textil activo
                LEFT JOIN Textil.VarianteOpciones vo_c
                    ON vo_c.OpcionID = v.ColorOpcionID
                WHERE v.ArticuloPadreID = @Id AND v.Activo = 1
                ORDER BY v.NombreVariante",
                new { Id = articuloId });

        return (producto, variantes);
    }

    // ── Cupones públicos ─────────────────────────────────────

    public async Task<ValidarCuponResponse> ValidarCuponPublicoAsync(
        int centroCostoId, string codigo, decimal subtotal)
    {
        using var c = _dbf.CreateConnection();
        var cupon = await c.QueryFirstOrDefaultAsync<CuponRow>(@"
            SELECT CuponID, Codigo, Descripcion, Tipo, Valor, MontoMinimo,
                   UsosMaximos, UsosActuales, FechaDesde, FechaHasta, Activo,
                   CAST(ISNULL(EsAutomatico, 0) AS BIT) AS EsAutomatico
            FROM Comercio.Cupones
            WHERE CentroCostoID = @CcId AND Codigo = UPPER(@Codigo) AND Activo = 1",
            new { CcId = centroCostoId, Codigo = codigo });

        if (cupon is null)
            return new(false, "Cupón no válido.", null, null, 0);

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        if (cupon.FechaDesde.HasValue && hoy < cupon.FechaDesde.Value)
            return new(false, "El cupón no está vigente aún.", null, null, 0);
        if (cupon.FechaHasta.HasValue && hoy > cupon.FechaHasta.Value)
            return new(false, "El cupón expiró.", null, null, 0);
        if (cupon.UsosMaximos.HasValue && cupon.UsosActuales >= cupon.UsosMaximos.Value)
            return new(false, "El cupón ya alcanzó su límite de usos.", null, null, 0);
        if (subtotal < cupon.MontoMinimo)
            return new(false, $"El pedido mínimo para este cupón es ${cupon.MontoMinimo:N0}.", null, null, 0);

        var descuento = cupon.Tipo == "PORCENTAJE"
            ? Math.Round(subtotal * cupon.Valor / 100, 2)
            : Math.Min(cupon.Valor, subtotal);

        return new(true, null, cupon.Descripcion, cupon.Tipo, descuento);
    }

    // ── Checkout ─────────────────────────────────────────────

    public async Task<CrearPedidoResponse> CrearPedidoAsync(int centroCostoId, CrearPedidoRequest req)
    {
        var articuloIds = req.Lineas.Select(l => l.ArticuloID).Distinct().ToArray();

        using var c = _dbf.CreateConnection();
        c.Open();
        // Leer precios y verificar disponibilidad (no confiar en datos del cliente)
        var precios = (await c.QueryAsync<(int ArticuloID, decimal PPublico, string Nombre, string? Referencia)>(@"
            SELECT ArticuloID, PPublico, Nombre, Referencia
            FROM Catalogo.Tarjetas
            WHERE ArticuloID IN @Ids AND Activo = 1 AND VisibleTienda = 1",
            new { Ids = articuloIds }))
            .ToDictionary(p => p.ArticuloID);

        if (precios.Count != articuloIds.Length)
            throw new InvalidOperationException("Uno o más artículos no están disponibles.");

        decimal subtotal = req.Lineas.Sum(l => precios[l.ArticuloID].PPublico * l.Cantidad);

        // Aplicar cupón explícito
        int? cuponId = null;
        decimal descuento = 0;
        if (!string.IsNullOrWhiteSpace(req.CodigoCupon))
        {
            var validacion = await ValidarCuponPublicoAsync(centroCostoId, req.CodigoCupon, subtotal);
            if (!validacion.Valido)
                throw new InvalidOperationException(validacion.Error ?? "Cupón inválido.");
            descuento = validacion.Descuento;
            cuponId = await c.ExecuteScalarAsync<int?>(
                "SELECT CuponID FROM Comercio.Cupones WHERE CentroCostoID = @CcId AND Codigo = UPPER(@Codigo)",
                new { CcId = centroCostoId, Codigo = req.CodigoCupon });
        }

        // Aplicar mejor descuento automático si no se usó cupón explícito
        if (cuponId is null)
        {
            var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
            var automaticos = await c.QueryAsync<CuponRow>(@"
                SELECT CuponID, Codigo, Descripcion, Tipo, Valor, MontoMinimo,
                       UsosMaximos, UsosActuales, FechaDesde, FechaHasta, Activo,
                       CAST(ISNULL(EsAutomatico,0) AS BIT) AS EsAutomatico
                FROM Comercio.Cupones
                WHERE CentroCostoID = @CcId AND Activo = 1 AND EsAutomatico = 1
                  AND MontoMinimo <= @Sub
                  AND (FechaDesde IS NULL OR FechaDesde <= @Hoy)
                  AND (FechaHasta IS NULL OR FechaHasta >= @Hoy)
                  AND (UsosMaximos IS NULL OR UsosActuales < UsosMaximos)",
                new { CcId = centroCostoId, Sub = subtotal, Hoy = hoy });

            foreach (var cup in automaticos)
            {
                var d = cup.Tipo == "PORCENTAJE"
                    ? Math.Round(subtotal * cup.Valor / 100, 2)
                    : (cup.Tipo == "ENVIO_GRATIS" ? 0 : Math.Min(cup.Valor, subtotal));
                if (d > descuento) { descuento = d; cuponId = cup.CuponID; }
            }
        }

        decimal total = subtotal - descuento;
        var referencia = $"NEXO-{centroCostoId}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString()[..6].ToUpper()}";

        using var tx = c.BeginTransaction();
        try
        {
            // Verificar stock con bloqueo para evitar race condition entre checkouts simultáneos
            foreach (var l in req.Lineas)
            {
                var stockDisponible = await c.ExecuteScalarAsync<decimal>(@"
                    SELECT ISNULL((SELECT SUM(s.CantidadActual)
                                   FROM Inventario.InventarioStock s WITH (UPDLOCK, HOLDLOCK)
                                   WHERE s.ArticuloID = @Id), 0)
                         - ISNULL((SELECT SUM(pl.Cantidad) FROM Comercio.PedidoLineas pl
                                   JOIN Comercio.Pedidos p ON p.PedidoID = pl.PedidoID
                                   WHERE pl.ArticuloID = @Id AND p.Estado IN ('Pendiente','Pagado')), 0)",
                    new { Id = l.ArticuloID }, tx);
                if (stockDisponible < l.Cantidad)
                    throw new InvalidOperationException($"Stock insuficiente para '{precios[l.ArticuloID].Nombre}'.");
            }

            var pedidoId = await c.ExecuteScalarAsync<int>(@"
                INSERT INTO Comercio.Pedidos
                    (CentroCostoID, Estado, ClienteNombre, ClienteEmail, ClienteTelefono,
                     ClienteDireccion, ClienteNIT, Subtotal, Descuento, Total,
                     WompiReferencia, TipoEntrega, Notas, CuponID)
                    OUTPUT INSERTED.PedidoID
                VALUES
                    (@CcId, 'Pendiente', @Nombre, @Email, @Telefono,
                     @Direccion, @NIT, @Subtotal, @Descuento, @Total,
                     @Ref, @TipoEntrega, @Notas, @CuponId)",
                new { CcId = centroCostoId, Nombre = req.ClienteNombre, Email = req.ClienteEmail,
                      Telefono = req.ClienteTelefono, Direccion = req.ClienteDireccion,
                      NIT = req.ClienteNIT, Subtotal = subtotal, Descuento = descuento, Total = total,
                      Ref = referencia, TipoEntrega = req.TipoEntrega, Notas = req.Notas,
                      CuponId = (object?)cuponId ?? DBNull.Value }, tx);

            foreach (var l in req.Lineas)
            {
                var info = precios[l.ArticuloID];
                await c.ExecuteAsync(@"
                    INSERT INTO Comercio.PedidoLineas
                        (PedidoID, ArticuloID, NombreArticulo, Referencia, Cantidad, PrecioUnitario, Total)
                    VALUES (@PedidoId, @ArtId, @Nombre, @Ref, @Cant, @Precio, @Total)",
                    new { PedidoId = pedidoId, ArtId = l.ArticuloID, Nombre = info.Nombre,
                          Ref = info.Referencia, Cant = l.Cantidad,
                          Precio = info.PPublico, Total = info.PPublico * l.Cantidad }, tx);
            }

            // Incrementar uso del cupón
            if (cuponId.HasValue)
                await c.ExecuteAsync(
                    "UPDATE Comercio.Cupones SET UsosActuales = UsosActuales + 1 WHERE CuponID = @Id",
                    new { Id = cuponId.Value }, tx);

            tx.Commit();

            // Email de confirmación de pedido (best effort — fuera de la tx)
            _ = Task.Run(() => SendEmailConfirmacionPedidoAsync(pedidoId));

            long totalCentavos = (long)(total * 100);
            return new CrearPedidoResponse(pedidoId, referencia, subtotal, descuento, total, totalCentavos);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public async Task<bool> ConfirmarPagoWompiAsync(string wompiReferencia, string transaccionId, string metodoPago)
    {
        using var c = _dbf.CreateConnection();
        var rows = await c.ExecuteAsync(@"
            UPDATE Comercio.Pedidos
            SET Estado = 'Pagado', WompiTransaccionID = @TxId,
                MetodoPago = @Metodo, FechaModificacion = SYSUTCDATETIME()
            WHERE WompiReferencia = @Ref AND Estado = 'Pendiente'",
            new { TxId = transaccionId, Metodo = metodoPago, Ref = wompiReferencia });
        return rows > 0;
    }

    // ── Emails ───────────────────────────────────────────────

    private async Task SendEmailConfirmacionPedidoAsync(int pedidoId)
    {
        try
        {
            using var c = _dbf.CreateConnection();
            var pedido = await c.QueryFirstOrDefaultAsync<PedidoRow>(@"
                SELECT PedidoID, Fecha, ClienteNombre, ClienteEmail, Total, TipoEntrega, ClienteDireccion, Notas,
                       ISNULL(Subtotal, Total) AS Subtotal, ISNULL(Descuento, 0) AS Descuento,
                       Estado, ClienteTelefono, ClienteNIT, MetodoPago, FacturaID, NumeroGuia
                FROM Comercio.Pedidos WHERE PedidoID = @Id",
                new { Id = pedidoId });

            if (pedido is null) return;

            var lineas = await c.QueryAsync<PedidoLineaRow>(@"
                SELECT LineaID, PedidoID, ArticuloID, NombreArticulo,
                       Referencia, Cantidad, PrecioUnitario, Total
                FROM Comercio.PedidoLineas WHERE PedidoID = @Id",
                new { Id = pedidoId });

            var sb = new StringBuilder();
            sb.Append($@"
<div style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto'>
  <div style='background:#2563EB;color:#fff;padding:24px;border-radius:8px 8px 0 0'>
    <h1 style='margin:0;font-size:1.3rem'>✅ Pedido recibido #{pedido.PedidoID}</h1>
  </div>
  <div style='padding:24px;background:#f8fafc;border:1px solid #e2e8f0;border-top:none;border-radius:0 0 8px 8px'>
    <p>Hola <strong>{pedido.ClienteNombre}</strong>,</p>
    <p>Tu pedido ha sido recibido y está siendo procesado. Te notificaremos cuando sea despachado.</p>
    <table style='width:100%;border-collapse:collapse;margin:16px 0'>
      <thead><tr style='background:#e2e8f0'>
        <th style='padding:8px;text-align:left'>Producto</th>
        <th style='padding:8px;text-align:right'>Cant</th>
        <th style='padding:8px;text-align:right'>Total</th>
      </tr></thead>
      <tbody>");

            foreach (var l in lineas)
                sb.Append($"<tr><td style='padding:8px;border-bottom:1px solid #e2e8f0'>{l.NombreArticulo}</td><td style='padding:8px;text-align:right;border-bottom:1px solid #e2e8f0'>{l.Cantidad:N0}</td><td style='padding:8px;text-align:right;border-bottom:1px solid #e2e8f0'>${l.Total:N0}</td></tr>");

            if (pedido.Descuento > 0)
                sb.Append($"<tr><td colspan='2' style='padding:8px;text-align:right;color:#16a34a'><strong>Descuento</strong></td><td style='padding:8px;text-align:right;color:#16a34a'>-${pedido.Descuento:N0}</td></tr>");

            sb.Append($@"
        <tr style='background:#f1f5f9'><td colspan='2' style='padding:8px;text-align:right'><strong>Total</strong></td><td style='padding:8px;text-align:right'><strong>${pedido.Total:N0}</strong></td></tr>
      </tbody></table>
      <p><strong>Entrega:</strong> {pedido.TipoEntrega}{(pedido.ClienteDireccion is not null ? $" — {pedido.ClienteDireccion}" : "")}</p>
      <p style='color:#64748b;font-size:.85rem'>Número de pedido: #{pedido.PedidoID} | Fecha: {pedido.Fecha.ToLocalTime():dd/MM/yyyy HH:mm}</p>
    </div>
  </div>
</div>");

            await email.SendAsync(new EmailMessage(
                pedido.ClienteEmail,
                $"✅ Pedido #{pedido.PedidoID} recibido",
                sb.ToString(),
                pedido.ClienteNombre));
        }
        catch (Exception ex)
        {
            // Email es best effort — no falla el flujo principal
            Console.Error.WriteLine($"[Marketplace] Error enviando email confirmación pedido {pedidoId}: {ex.Message}");
        }
    }

    private async Task SendEmailDespachoPedidoAsync(
        int pedidoId, string clienteNombre, string clienteEmail, string? clienteDireccion, string? numeroGuia)
    {
        try
        {
            var trackingLink = GetTrackingLink(numeroGuia);
            var guiaHtml = numeroGuia is null
                ? "<p>Tu pedido está en camino. Pronto recibirás la guía de rastreo.</p>"
                : string.IsNullOrEmpty(trackingLink)
                    ? $"<p><strong>Número de guía:</strong> {numeroGuia}</p>"
                    : $"<p><strong>Número de guía:</strong> {numeroGuia} — <a href='{trackingLink}' style='color:#2563EB'>Rastrear envío</a></p>";

            var html = $@"
<div style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto'>
  <div style='background:#16a34a;color:#fff;padding:24px;border-radius:8px 8px 0 0'>
    <h1 style='margin:0;font-size:1.3rem'>🚚 Tu pedido #{pedidoId} fue despachado</h1>
  </div>
  <div style='padding:24px;background:#f8fafc;border:1px solid #e2e8f0;border-top:none;border-radius:0 0 8px 8px'>
    <p>Hola <strong>{clienteNombre}</strong>,</p>
    <p>Tu pedido ha sido despachado y está en camino.</p>
    {guiaHtml}
    {(clienteDireccion is not null ? $"<p><strong>Dirección de entrega:</strong> {clienteDireccion}</p>" : "")}
    <p style='color:#64748b;font-size:.85rem'>Pedido #{pedidoId}</p>
  </div>
</div>";

            await email.SendAsync(new EmailMessage(clienteEmail,
                $"🚚 Tu pedido #{pedidoId} fue despachado", html, clienteNombre));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Marketplace] Error enviando email despacho pedido {pedidoId}: {ex.Message}");
        }
    }

    // Detecta transportadora por prefijo/patrón y devuelve URL de tracking
    private static string? GetTrackingLink(string? guia)
    {
        if (string.IsNullOrWhiteSpace(guia)) return null;
        var g = guia.Trim().ToUpper();

        if (g.StartsWith("TCC")) return $"https://envios.tcc.com.co/rastreo?numero={Uri.EscapeDataString(guia)}";
        if (g.StartsWith("SE") || g.Contains("SERVIENTREGA")) return $"https://www.servientrega.com/wps/portal/Colombia/rastreo-envios?guia={Uri.EscapeDataString(guia)}";
        if (g.StartsWith("CO") || g.Contains("COORDINADORA")) return $"https://www.coordinadora.com/portafolio-de-servicios/envios-nacionales/rastrear-guias/?guia={Uri.EscapeDataString(guia)}";
        if (g.Contains("ENVIA")) return $"https://www.envia.co/tracking?trackingNumber={Uri.EscapeDataString(guia)}";
        if (g.StartsWith("7") || g.StartsWith("4E")) return $"https://inter-rapidisimo.com/rastreo/?guia={Uri.EscapeDataString(guia)}";

        return null;
    }
}
