using System.Net.Http.Json;
using NexoSyncAgent.NexoApiClient.Dtos;

namespace NexoSyncAgent.NexoApiClient;

public class NexoApiClient : INexoApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<NexoApiClient> _logger;

    public NexoApiClient(HttpClient http, ILogger<NexoApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<List<EventoPendienteItem>> ObtenerEventosPendientesAsync(CancellationToken ct)
    {
        var respuesta = await _http.GetAsync("api/integracion/eventos-pendientes", ct);
        respuesta.EnsureSuccessStatusCode();

        var eventos = await respuesta.Content.ReadFromJsonAsync<List<EventoPendienteItem>>(cancellationToken: ct);
        return eventos ?? new List<EventoPendienteItem>();
    }

    public async Task ConfirmarEventoSalienteAsync(long eventoId, CancellationToken ct)
    {
        var respuesta = await _http.PostAsync($"api/integracion/eventos-salientes/{eventoId}/confirmar", null, ct);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task RegistrarEventoEntranteAsync(RegistrarEventoEntranteRequest request, CancellationToken ct)
    {
        var respuesta = await _http.PostAsJsonAsync("api/integracion/eventos-entrantes", request, ct);

        if (respuesta.StatusCode == System.Net.HttpStatusCode.Conflict) return;

        if (!respuesta.IsSuccessStatusCode)
        {
            var cuerpo = await respuesta.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Error {(int)respuesta.StatusCode} al registrar evento entrante [{request.IdEventoExterno}]: {cuerpo}",
                null, respuesta.StatusCode);
        }
    }

    public async Task<ConfiguracionAgenteResponse> ObtenerConfiguracionAsync(CancellationToken ct)
    {
        var respuesta = await _http.GetAsync("api/integracion/configuracion", ct);
        respuesta.EnsureSuccessStatusCode();

        var configuracion = await respuesta.Content.ReadFromJsonAsync<ConfiguracionAgenteResponse>(cancellationToken: ct);
        return configuracion ?? throw new InvalidOperationException("La API no devolvio configuracion para este agente.");
    }

    public async Task<LatidoResponse> EnviarLatidoAsync(string version, CancellationToken ct)
    {
        var respuesta = await _http.PostAsJsonAsync("api/integracion/latido", new { Version = version }, ct);

        // 401 = key invalida/inactiva; es distinto de un error de red y no debe
        // tratarse como backoff de conectividad — por eso lanzamos excepcion propia.
        if (respuesta.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new ApiKeyInvalidaException(
                "La API Key es invalida o esta inactiva. " +
                "Ve a NEXO Web > Integracion Visions > Configurar agente y regenera la clave, " +
                "luego actualiza ApiKey en C:\\NexoSyncAgent\\appsettings.json y reinicia el servicio.");

        respuesta.EnsureSuccessStatusCode();

        var latido = await respuesta.Content.ReadFromJsonAsync<LatidoResponse>(cancellationToken: ct);
        return latido ?? throw new InvalidOperationException("La API no devolvio respuesta de latido.");
    }

    public async Task RegistrarFalloEventoAsync(long eventoId, string mensajeError, CancellationToken ct)
    {
        var respuesta = await _http.PostAsJsonAsync(
            $"api/integracion/eventos-salientes/{eventoId}/fallar",
            new { MensajeError = mensajeError },
            ct);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        respuesta.EnsureSuccessStatusCode();
    }

    // ──────────── Catalogos ────────────

    public async Task<List<MarcaSyncDto>> ListarMarcasSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/catalogo/marcas", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<MarcaSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task UpsertMarcaEnNexoAsync(MarcaSyncDto item, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/catalogo/marcas/upsert", item, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<GrupoMayorSyncDto>> ListarGruposMayorSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/catalogo/grupos-mayor", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<GrupoMayorSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task UpsertGrupoMayorEnNexoAsync(GrupoMayorSyncDto item, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/catalogo/grupos-mayor/upsert", item, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<GrupoMenorSyncDto>> ListarGruposMenorSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/catalogo/grupos-menor", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<GrupoMenorSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task UpsertGrupoMenorEnNexoAsync(GrupoMenorSyncDto item, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/catalogo/grupos-menor/upsert", item, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<IvaSyncDto>> ListarIvaSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/catalogo/iva", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<IvaSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task UpsertIvaEnNexoAsync(IvaSyncDto item, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/catalogo/iva/upsert", item, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<PresentacionSyncDto>> ListarPresentacionesSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/catalogo/presentaciones", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<PresentacionSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task UpsertPresentacionEnNexoAsync(PresentacionSyncDto item, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/catalogo/presentaciones/upsert", item, ct);
        r.EnsureSuccessStatusCode();
    }

    // ──────────── Facturas NEXO → Visions ────────────

    public async Task<List<FacturaParaVisionsDto>> ListarFacturasParaVisionsAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/facturas-para-visions", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<FacturaParaVisionsDto>>(cancellationToken: ct) ?? [];
    }

    public async Task MarcarFacturaExportadaVisionsAsync(int facturaId, CancellationToken ct)
    {
        var r = await _http.PostAsync($"api/integracion/facturas/{facturaId}/marcar-exportada-visions", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task SyncArticuloDesdeVisionsAsync(SyncArticuloDesdeVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/sync/articulo-desde-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task InactivarArticuloDesdeVisionsAsync(string referencia, string centroCostoVisions, CancellationToken ct)
    {
        var r = await _http.PostAsync($"api/integracion/sync/articulo-inactivar?referencia={Uri.EscapeDataString(referencia)}&centroCostoVisions={Uri.EscapeDataString(centroCostoVisions)}", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<IEnumerable<ArticuloImagenActualizadaDto>> ListarArticulosConImagenActualizadaAsync(DateTime? desde, CancellationToken ct)
    {
        var url = desde.HasValue
            ? $"api/integracion/sync/articulos-imagen-actualizados?desde={desde.Value:O}"
            : "api/integracion/sync/articulos-imagen-actualizados";
        var r = await _http.GetAsync(url, ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<ArticuloImagenActualizadaDto>>(cancellationToken: ct) ?? [];
    }

    public async Task<List<ClienteParaSyncDto>> ListarClientesParaSyncAsync(DateTime? desde, CancellationToken ct)
    {
        var url = desde.HasValue
            ? $"api/integracion/sync/clientes?desde={desde.Value:O}"
            : "api/integracion/sync/clientes";
        var r = await _http.GetAsync(url, ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<ClienteParaSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task SyncClienteDesdeVisionsAsync(SyncClienteDesdeVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/sync/cliente-desde-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<ProveedorParaSyncDto>> ListarProveedoresParaSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/sync/proveedores", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<ProveedorParaSyncDto>>(cancellationToken: ct) ?? [];
    }

    public async Task SyncProveedorDesdeVisionsAsync(SyncProveedorDesdeVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/sync/proveedor-desde-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task ActualizarNumeroVisionsAsync(int facturaId, ActualizarNumeroVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PutAsJsonAsync($"api/integracion/facturas/{facturaId}/numero-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    // ──────────── Pedidos NEXO → Visions (Entradas) ────────────

    public async Task<List<PedidoParaVisionsDto>> ListarPedidosParaVisionsAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/pedidos-para-visions", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<PedidoParaVisionsDto>>(cancellationToken: ct) ?? [];
    }

    public async Task MarcarPedidoExportadoVisionsAsync(int pedidoId, CancellationToken ct)
    {
        var r = await _http.PostAsync($"api/integracion/pedidos/{pedidoId}/marcar-exportado-visions", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task ActualizarNumeroPedidoVisionsAsync(int pedidoId, ActualizarNumeroPedidoVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PutAsJsonAsync($"api/integracion/pedidos/{pedidoId}/numero-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task AutoRecibirDesdeVisionsAsync(int pedidoId, string nroDoc, CancellationToken ct)
    {
        var url = $"api/integracion/pedidos/{pedidoId}/auto-recibir-visions?nroDoc={Uri.EscapeDataString(nroDoc)}";
        var r = await _http.PostAsync(url, null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<List<PendienteLimpiezaVisionsDto>> ListarPendientesLimpiezaVisionsAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/integracion/pendientes-limpieza-visions", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<PendienteLimpiezaVisionsDto>>(cancellationToken: ct) ?? [];
    }

    public async Task MarcarLimpiezaVisionsCompletadaAsync(int limpiezaId, CancellationToken ct)
    {
        var r = await _http.PostAsync($"api/integracion/pendientes-limpieza-visions/{limpiezaId}/completar", null, ct);
        r.EnsureSuccessStatusCode();
    }

    // ──────────── Combos bidireccional ────────────

    public async Task<List<ComboParaVisionsDto>> ListarCombosParaVisionsAsync(DateTime? desde, CancellationToken ct)
    {
        var url = desde.HasValue
            ? $"api/integracion/sync/combos?desde={Uri.EscapeDataString(desde.Value.ToString("o"))}"
            : "api/integracion/sync/combos";
        var r = await _http.GetAsync(url, ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<List<ComboParaVisionsDto>>(cancellationToken: ct) ?? [];
    }

    public async Task MarcarComboExportadoVisionsAsync(int comboId, MarcarComboExportadoRequest request, CancellationToken ct)
    {
        var r = await _http.PutAsJsonAsync($"api/integracion/sync/combos/{comboId}/exportado", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task SyncComboDesdeVisionsAsync(SyncComboDesdeVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/sync/combo-desde-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task EliminarComboVisionsAsync(int codigoVisions, CancellationToken ct)
    {
        var r = await _http.PostAsync($"api/integracion/sync/combo-eliminar-visions?codigoVisions={codigoVisions}", null, ct);
        if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        r.EnsureSuccessStatusCode();
    }

    // ──────────── Adicionales NEXO → Visions ────────────

    public async Task<AdicionalesSyncResponse> ListarAdicionalesSyncAsync(CancellationToken ct)
    {
        var r = await _http.GetAsync("api/catalogo/articulos/adicionales/sync", ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<AdicionalesSyncResponse>(cancellationToken: ct)
               ?? new AdicionalesSyncResponse([], []);
    }

    public async Task SincronizarAdicionalesDesdeVisionsAsync(AdicionalesSyncDesdeVisionsRequest request, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/catalogo/articulos/adicionales/sync-desde-visions", request, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task SolicitarCatalogoCompletoAsync(CancellationToken ct)
    {
        var r = await _http.PostAsync("api/integracion/sync/solicitar-catalogo-completo", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task ResetPurgaVisionsAsync(CancellationToken ct)
    {
        var r = await _http.PostAsync("api/integracion/reset-purga-visions", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task ActualizarProgresoReprocesoAsync(int procesados, int totalEstimado, string estado, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/reproceso/actualizar-progreso",
            new { Procesados = procesados, TotalEstimado = totalEstimado, Estado = estado }, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task ResetBanderasReprocesoAsync(CancellationToken ct)
    {
        var r = await _http.PostAsync("api/integracion/reset-banderas-reproceso", null, ct);
        r.EnsureSuccessStatusCode();
    }

    public async Task<int> SincronizarStockDesdeVisionsAsync(IReadOnlyList<StockArticuloVisions> items, CancellationToken ct)
    {
        var r = await _http.PostAsJsonAsync("api/integracion/stock/sincronizar-visions",
            new SincronizarStockDesdeVisionsRequest(items), ct);
        r.EnsureSuccessStatusCode();
        var resp = await r.Content.ReadFromJsonAsync<SincronizarStockDesdeVisionsResponse>(cancellationToken: ct);
        return resp?.Actualizados ?? 0;
    }
}