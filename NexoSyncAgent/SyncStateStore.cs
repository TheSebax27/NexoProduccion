using System.Text.Json;

namespace NexoSyncAgent;

// Estado de sync que debe sobrevivir a reinicios del servicio (sync-state.json junto al exe).
// Sin este archivo el agente no sabe que ya envio a Visions y trataria cada arranque como
// primera vez; por eso "sin estado" significa solo-insertar: Visions conserva sus datos.
public class SyncStateStore
{
    private readonly string _ruta = Path.Combine(AppContext.BaseDirectory, "sync-state.json");
    private readonly ILogger<SyncStateStore> _logger;
    private readonly object _lock = new();
    private Estado _estado = new();

    public SyncStateStore(ILogger<SyncStateStore> logger)
    {
        _logger = logger;
        try
        {
            if (File.Exists(_ruta))
            {
                _estado = JsonSerializer.Deserialize<Estado>(File.ReadAllText(_ruta)) ?? new Estado();
                _estado.HuellasProveedores = new(_estado.HuellasProveedores ?? new(), StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "sync-state.json ilegible; se trata como primera sincronizacion (solo-insertar en Visions)");
            _estado = new Estado();
        }
    }

    public DateTime? UltimaSyncClientes
    {
        get { lock (_lock) return _estado.UltimaSyncClientes; }
        set { lock (_lock) { _estado.UltimaSyncClientes = value; Guardar(); } }
    }

    public string? HuellaProveedor(string nit)
    {
        lock (_lock) return _estado.HuellasProveedores.TryGetValue(nit, out var h) ? h : null;
    }

    public void RegistrarHuellasProveedores(IReadOnlyDictionary<string, string> huellas)
    {
        if (huellas.Count == 0) return;
        lock (_lock)
        {
            foreach (var (nit, huella) in huellas)
                _estado.HuellasProveedores[nit] = huella;
            Guardar();
        }
    }

    private void Guardar()
    {
        try
        {
            var tmp = _ruta + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_estado));
            File.Move(tmp, _ruta, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo guardar sync-state.json; el estado se mantiene solo en memoria");
        }
    }

    private class Estado
    {
        public DateTime? UltimaSyncClientes { get; set; }
        public Dictionary<string, string> HuellasProveedores { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
