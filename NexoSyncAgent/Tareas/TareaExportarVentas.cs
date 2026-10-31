using Dapper;
using NexoSyncAgent.NexoApiClient;
using NexoSyncAgent.NexoApiClient.Dtos;
using NexoSyncAgent.VisionsData;

namespace NexoSyncAgent.Tareas;

public class TareaExportarVentas
{
    // DetalleTarjeta/CostoTarjeta/PPublicoTarjeta: lo que ya tiene Visions para
    // esa REFERENCIA en dbo.TARJETA -- viajan como sugerencia por si NEXO no
    // tiene mapeo para este articulo todavia.
    // PVenta/DsVenta: precio y descuento reales del renglón en MOVDETALLES.
    // NIT/Cliente: datos del comprador para que NEXO cree el cliente si no existe.
    // El orden de parámetros debe coincidir exactamente con el orden de columnas del SELECT.
    // Dapper mapea records por posición, no por nombre.
    private record VentaPendiente(
        short CENTROCOSTO, string TIPDOC, string NRODOC, int ORDEN, string REFERENCIA, decimal CANTIDAD, DateTime FECDOC,
        string? DetalleTarjeta, decimal? CostoTarjeta, decimal? PPublicoTarjeta,
        string? MarcaCodigo, string? IvaSiNo, decimal? IvaValor, string? IvaDescripcion,
        decimal? Iva2, string? IvaDescripcion2,
        string? GrupoMenorCodigo, string? PresentacionCodigo, string? TipoProductoCodigo,
        decimal? PBodega, decimal? PCredito, decimal? UPublico, decimal? UBodega, decimal? UCredito,
        decimal? ExistenciasActuales, decimal? ExistenciasMinimas,
        string? NIT, string? CLIENTE,
        string? ClienteTipoTercero,
        string? ClienteNombre1, string? ClienteNombre2,
        string? ClienteApellido1, string? ClienteApellido2,
        string? ClienteEmpresa,
        string? ClienteTelefono, string? ClienteDireccion,
        string? ClienteCiudad, string? ClienteDepartamento,
        string? ClienteCodigoMuni, string? ClienteCodigoDept,
        // CAJA.HORASISTEMA: hora de grabación real (FECDOC solo guarda la fecha)
        string? HoraSistema,
        // Precio y descuento reales del renglón (MOVDETALLES), no del catálogo
        decimal? PVenta, decimal? DsVenta,
        // Subtotal de línea (antes de IVA): recupera precio real cuando PRECIO=0 pero la venta sí tuvo valor
        decimal SubTotal);

    private readonly INexoApiClient _apiClient;
    private readonly IVisionsConnectionFactory _visionsDb;
    private readonly ILogger<TareaExportarVentas> _logger;

    public TareaExportarVentas(
        INexoApiClient apiClient, IVisionsConnectionFactory visionsDb, ILogger<TareaExportarVentas> logger)
    {
        _apiClient = apiClient;
        _visionsDb = visionsDb;
        _logger = logger;
    }

    // centroCostoVisions: el codigo CENTROCOSTO que le corresponde a ESTE agente
    // (ver TareaSincronizarConfiguracion). Se filtra explicito por el, aunque la
    // base de Visions sea compartida entre varias sucursales -- asi cada agente
    // (cada API Key) solo procesa y reporta las ventas de SU propia sucursal, sin
    // cruzarse con las de otras que compartan la misma base de datos de Visions.
    public async Task EjecutarAsync(int centroCostoVisions, CancellationToken ct, DateTime? fechaInicioSyncVentas = null)
    {
        using var connection = _visionsDb.CreateConnection();

        const string sqlVentasNuevas = @"
            SELECT m.CENTROCOSTO, m.TIPDOC, m.NRODOC, CAST(m.ORDEN AS INT) AS ORDEN, m.REFERENCIA,
                   -- Visions separa unidades sueltas (CANTIDAD) y cajas (CANTIDADCAJA).
                   -- Para ventas por caja, CANTIDAD=0 y CANTIDADCAJA=1; hay que sumarlas.
                   CAST(m.CANTIDAD + (m.CANTIDADCAJA * ISNULL(NULLIF(t.FRACCIONES, 0), 1)) AS DECIMAL(18,4)) AS CANTIDAD,
                   m.FECDOC,
                   t.DETALLE                                               AS DetalleTarjeta,
                   t.COSTO                                                 AS CostoTarjeta,
                   t.PPUBLICO                                              AS PPublicoTarjeta,
                   t.MARCA                                                 AS MarcaCodigo,
                   ISNULL(t.IVASINO, 'SI')                                AS IvaSiNo,
                   CAST(ISNULL(t.IVAVALOR, 19) AS DECIMAL(18,4))         AS IvaValor,
                   ISNULL(t.IVADESCRIPCION, 'IVA 19%')                   AS IvaDescripcion,
                   CAST(t.VF4 AS DECIMAL(18,4))                           AS Iva2,
                   t.UBICA4                                                AS IvaDescripcion2,
                   t.GRUPOMENOR                                            AS GrupoMenorCodigo,
                   t.PRESENTACION                                          AS PresentacionCodigo,
                   tp.Codigo                                               AS TipoProductoCodigo,
                   NULLIF(t.PBODEGA,  0)                                  AS PBodega,
                   NULLIF(t.PCREDITO, 0)                                  AS PCredito,
                   NULLIF(t.UPUBLICO, 0)                                  AS UPublico,
                   NULLIF(t.UBODEGA,  0)                                  AS UBodega,
                   NULLIF(t.UCREDITO, 0)                                  AS UCredito,
                   t.EXISTENCIAS                                           AS ExistenciasActuales,
                   t.EXISTENCIASMINIMAS                                    AS ExistenciasMinimas,
                   m.NIT,
                   CASE
                     WHEN NULLIF(LTRIM(RTRIM(ISNULL(u.NOMBRE1,'') + ' ' + ISNULL(u.APELLIDO1,''))), '') IS NOT NULL
                     THEN LTRIM(RTRIM(
                            ISNULL(u.NOMBRE1,'') + ' ' +
                            ISNULL(u.NOMBRE2+' ','') +
                            ISNULL(u.APELLIDO1,'') + ' ' +
                            ISNULL(u.APELLIDO2,'')
                          ))
                     ELSE ISNULL(NULLIF(m.CLIENTE,''), m.NIT)
                   END AS CLIENTE,
                   u.TIPOTERCERO                                           AS ClienteTipoTercero,
                   u.NOMBRE1                                               AS ClienteNombre1,
                   u.NOMBRE2                                               AS ClienteNombre2,
                   u.APELLIDO1                                             AS ClienteApellido1,
                   u.APELLIDO2                                             AS ClienteApellido2,
                   u.EMPRESA                                               AS ClienteEmpresa,
                   ISNULL(NULLIF(u.TELEFONOVIVE,''), u.TELEFONOEMPRESA)   AS ClienteTelefono,
                   ISNULL(NULLIF(u.DIRECCIONVIVE,''), u.DIRECCIONEMPRESA) AS ClienteDireccion,
                   u.CIUDAD                                                AS ClienteCiudad,
                   u.DEPARTAMENTO                                          AS ClienteDepartamento,
                   u.CIUDADCODIGO                                          AS ClienteCodigoMuni,
                   u.DEPARTAMENTOCODIGO                                    AS ClienteCodigoDept,
                   -- Hora real del POS: CAJA.HORASISTEMA (FECDOC en MOVDETALLES solo tiene fecha)
                   ISNULL(c.HORASISTEMA, '')                               AS HoraSistema,
                   -- Precio y descuento reales del renglón (para PrecioArticuloVisions exacto)
                   NULLIF(m.PRECIO, 0)                                     AS PVenta,
                   ISNULL(m.DCTO, 0)                                       AS DsVenta,
                   -- Subtotal de línea (antes de IVA): recupera precio real cuando PRECIO=0 pero sí hubo valor
                   ISNULL(m.SUBTOTAL, 0)                                   AS SubTotal
            FROM dbo.MOVDETALLES m
            JOIN dbo.NEXO_ConfiguracionSync cfg ON cfg.CENTROCOSTO = m.CENTROCOSTO
            LEFT JOIN dbo.TARJETA t ON t.CENTROCOSTO = m.CENTROCOSTO AND t.REFERENCIA = m.REFERENCIA
            LEFT JOIN dbo.TIPOPRODUCTO_TIPOS tp ON tp.TipoID = t.VV3
            LEFT JOIN dbo.USUARIOS u ON u.NIT = m.NIT
            LEFT JOIN dbo.CAJA c ON c.CENTROCOSTO = m.CENTROCOSTO AND c.TIPDOC = m.TIPDOC AND c.NRODOC = m.NRODOC
            WHERE cfg.Activo = 1
              AND m.CENTROCOSTO = @CentroCostoVisions
              AND (@FechaInicio IS NULL OR m.FECDOC >= @FechaInicio)
              -- Solo documentos de salida reales. COTIZACION, SEPARADOS, ORDEN COMPRA y ORDEN SERVICIO
              -- no representan movimiento definitivo de inventario y se excluyen en origen.
              AND m.TIPDOC IN ('FACTURA','TIQUETE','REMISION','ENTREGA','NOTA DEVOLUCION',
                               'NOTA DEBITO','COTIZACION','DEVOLUCION PROVEEDOR')
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.NEXO_VentasExportadas v
                  WHERE v.CENTROCOSTO = m.CENTROCOSTO AND v.TIPDOC = m.TIPDOC
                    AND v.NRODOC = m.NRODOC AND v.ORDEN = m.ORDEN AND v.REFERENCIA = m.REFERENCIA
              )";

        var ventas = (await connection.QueryAsync<VentaPendiente>(sqlVentasNuevas, new
        {
            CentroCostoVisions = centroCostoVisions,
            FechaInicio        = fechaInicioSyncVentas.HasValue ? (object)fechaInicioSyncVentas.Value.Date : DBNull.Value
        })).ToList();

        if (ventas.Count == 0)
            return;

        _logger.LogInformation("Encontradas {Cantidad} ventas nuevas para exportar", ventas.Count);

        foreach (var venta in ventas)
        {
            try
            {
                var idEventoExterno = $"{venta.CENTROCOSTO}-{venta.TIPDOC}-{venta.NRODOC}-{venta.ORDEN}-{venta.REFERENCIA}";

                // TipoEvento siempre "VENTA": el constraint CK_EventosEntrantes_TipoEvento en NEXO
                // solo acepta VENTA/AJUSTE_INVENTARIO/ENTRADA_COMPRA. El tipo real se discrimina
                // por TipDoc en el servicio para elegir el SP correcto (NOTA/TIQUETE DEVOLUCION).
                var tipoEvento = "VENTA";

                var esJuridica = (venta.ClienteTipoTercero ?? "").Contains("JURIDICA", StringComparison.OrdinalIgnoreCase)
                    || !string.IsNullOrWhiteSpace(venta.ClienteEmpresa);

                // Precio real de la venta: PVENTA con descuento aplicado.
                // Cuando PRECIO=0, deriva precio neto desde SUBTOTAL/CANTIDAD_efectiva.
                // Solo usa PPUBLICO del catálogo si ambos son 0 (ítem gratuito o sin datos).
                decimal? precioVentaReal;
                if (venta.PVenta.HasValue && venta.PVenta > 0)
                    precioVentaReal = venta.PVenta.Value * (1m - (venta.DsVenta ?? 0m) / 100m);
                else if (venta.SubTotal > 0 && venta.CANTIDAD != 0)
                    precioVentaReal = venta.SubTotal / venta.CANTIDAD;
                else
                    precioVentaReal = venta.PPublicoTarjeta;

                await _apiClient.RegistrarEventoEntranteAsync(new RegistrarEventoEntranteRequest(
                    idEventoExterno, tipoEvento, venta.REFERENCIA, venta.CANTIDAD, CombinarFechaHora(venta.FECDOC, venta.HoraSistema),
                    venta.DetalleTarjeta ?? "", venta.CostoTarjeta ?? 0m, precioVentaReal,
                    venta.NIT, venta.CLIENTE,
                    TipDoc:                  venta.TIPDOC,
                    NroDoc:                  venta.NRODOC,
                    ClienteTipoPersona:      esJuridica ? "Juridica" : (venta.NIT != null ? "Natural" : null),
                    ClientePrimerNombre:     esJuridica ? null : venta.ClienteNombre1,
                    ClienteSegundoNombre:    esJuridica ? null : venta.ClienteNombre2,
                    ClientePrimerApellido:   esJuridica ? null : venta.ClienteApellido1,
                    ClienteSegundoApellido:  esJuridica ? null : venta.ClienteApellido2,
                    ClienteEmpresa:          esJuridica ? venta.ClienteEmpresa : null,
                    ClienteTelefono:         venta.ClienteTelefono ?? "",
                    ClienteDireccion:        venta.ClienteDireccion ?? "",
                    ClienteCiudad:           venta.ClienteCiudad,
                    ClienteDepartamento:     venta.ClienteDepartamento,
                    ClienteCodigoMuni:       venta.ClienteCodigoMuni,
                    ClienteCodigoDept:       venta.ClienteCodigoDept,
                    MarcaCodigo:             venta.MarcaCodigo ?? "",
                    IvaValor:                venta.IvaValor,
                    IvaDescripcion:          venta.IvaDescripcion,
                    IvaSiNo:                 venta.IvaSiNo,
                    Iva2:                    venta.Iva2,
                    IvaDescripcion2:         venta.IvaDescripcion2,
                    GrupoMenorCodigo:        venta.GrupoMenorCodigo ?? "",
                    PresentacionCodigo:      venta.PresentacionCodigo ?? "",
                    TipoProductoCodigo:      venta.TipoProductoCodigo,
                    PBodega:                 venta.PBodega,
                    PCredito:                venta.PCredito,
                    UPublico:                venta.UPublico,
                    UBodega:                 venta.UBodega,
                    UCredito:                venta.UCredito,
                    ExistenciasActuales:     venta.ExistenciasActuales ?? 0m,
                    ExistenciasMinimas:      venta.ExistenciasMinimas ?? 0m), ct);

                await connection.ExecuteAsync(
                    @"IF NOT EXISTS (SELECT 1 FROM dbo.NEXO_VentasExportadas
                                    WHERE CENTROCOSTO=@CENTROCOSTO AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA)
                      INSERT INTO dbo.NEXO_VentasExportadas (CENTROCOSTO, TIPDOC, NRODOC, ORDEN, REFERENCIA, CANTIDAD)
                      VALUES (@CENTROCOSTO, @TIPDOC, @NRODOC, @ORDEN, @REFERENCIA, @CANTIDAD)",
                    venta);

                await connection.ExecuteAsync(
                    @"IF NOT EXISTS (SELECT 1 FROM dbo.NEXO_VentasExportadasPrecios
                                    WHERE CENTROCOSTO=@CC AND TIPDOC=@TIPDOC AND NRODOC=@NRODOC AND ORDEN=@ORDEN AND REFERENCIA=@REFERENCIA)
                      INSERT INTO dbo.NEXO_VentasExportadasPrecios (CENTROCOSTO, TIPDOC, NRODOC, ORDEN, REFERENCIA, PRECIOREAL)
                      VALUES (@CC, @TIPDOC, @NRODOC, @ORDEN, @REFERENCIA, @PRECIOREAL)",
                    new {
                        CC        = venta.CENTROCOSTO,
                        venta.TIPDOC, venta.NRODOC, venta.ORDEN, venta.REFERENCIA,
                        PRECIOREAL = precioVentaReal ?? 0m
                    });

                _logger.LogInformation("Venta {IdEventoExterno} exportada", idEventoExterno);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo exportar la venta {NRODOC}-{REFERENCIA}", venta.NRODOC, venta.REFERENCIA);
            }
        }
    }

    // VB.NET TimeOfDay en locale español puede producir "3:09:45 p. m." — normalizar antes de parsear.
    private static DateTime CombinarFechaHora(DateTime fecha, string? horaSistema)
    {
        if (string.IsNullOrWhiteSpace(horaSistema))
            return fecha;

        var horaStr = horaSistema.Trim()
            .Replace("p. m.", "PM", StringComparison.OrdinalIgnoreCase)
            .Replace("a. m.", "AM", StringComparison.OrdinalIgnoreCase)
            .Replace("p.m.",  "PM", StringComparison.OrdinalIgnoreCase)
            .Replace("a.m.",  "AM", StringComparison.OrdinalIgnoreCase);

        if (DateTime.TryParse(horaStr, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.NoCurrentDateDefault, out var parsed))
        {
            return fecha.Date + parsed.TimeOfDay;
        }

        return fecha;
    }
}