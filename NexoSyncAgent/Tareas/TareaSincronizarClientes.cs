using Dapper;
using NexoSyncAgent.NexoApiClient;
using NexoSyncAgent.NexoApiClient.Dtos;
using NexoSyncAgent.VisionsData;

namespace NexoSyncAgent.Tareas;

// NEXO → Visions: sincroniza clientes activos de NEXO hacia dbo.USUARIOS en Visions.
// Visions → NEXO: lee dbo.USUARIOS (CLIENTE=1) y los upsertea en NEXO via API.
public class TareaSincronizarClientes
{
    private readonly INexoApiClient _apiClient;
    private readonly IVisionsConnectionFactory _visionsDb;
    private readonly ILogger<TareaSincronizarClientes> _logger;

    public TareaSincronizarClientes(
        INexoApiClient apiClient, IVisionsConnectionFactory visionsDb, ILogger<TareaSincronizarClientes> logger)
    {
        _apiClient = apiClient;
        _visionsDb = visionsDb;
        _logger = logger;
    }

    // ultimaSync == null (primera vez o reproceso): Visions manda. Primero se lee Visions hacia NEXO
    // y el empuje NEXO → Visions solo inserta NITs que falten, sin tocar los existentes.
    // ultimaSync != null: solo viajan los clientes editados en NEXO desde esa fecha, y esos si actualizan Visions.
    // Va antes de la lectura de Visions para que el full-scan horario no pise la edicion antes de enviarla.
    public async Task EjecutarAsync(DateTime? ultimaSync, CancellationToken ct, bool incluirVisionsANexo = true)
    {
        if (ultimaSync is null)
        {
            if (incluirVisionsANexo)
                await SincronizarVisionsANexoAsync(ct);
            await SincronizarNexoAVisionsAsync(null, soloInsertar: true, ct);
            return;
        }

        await SincronizarNexoAVisionsAsync(ultimaSync, soloInsertar: false, ct);
        if (incluirVisionsANexo)
            await SincronizarVisionsANexoAsync(ct);
    }

    // NEXO → dbo.USUARIOS
    private async Task SincronizarNexoAVisionsAsync(DateTime? ultimaSync, bool soloInsertar, CancellationToken ct)
    {
        var clientes = await _apiClient.ListarClientesParaSyncAsync(ultimaSync, ct);
        if (clientes.Count == 0) return;

        _logger.LogInformation("Sincronizando {N} clientes NEXO → Visions USUARIOS ({Modo})",
            clientes.Count, soloInsertar ? "solo insertar faltantes" : "editados en NEXO");

        using var connection = _visionsDb.CreateConnection();
        var fallosSeguidos = 0;

        foreach (var c in clientes)
        {
            if (string.IsNullOrWhiteSpace(c.NIT)) continue;

            // Si el cliente fue inactivado en NEXO, solo propagar el de-rol en Visions
            if (!c.Estado)
            {
                try
                {
                    await connection.ExecuteAsync(
                        "UPDATE dbo.USUARIOS SET CLIENTE = 0 WHERE NIT = @NIT",
                        new { NIT = c.NIT });
                    _logger.LogDebug("Cliente NIT {NIT} inactivado en NEXO → CLIENTE=0 en Visions", c.NIT);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al propagar inactivacion del cliente NIT {NIT} a Visions", c.NIT);
                }
                continue;
            }

            var esJuridica = c.TipoPersona == "Juridica";
            var tipotercero = esJuridica ? "JURIDICA" : "NATURAL";
            // Valores "reales" de NEXO actualizan Visions; los calculados/por defecto solo se usan
            // al insertar o para llenar un campo que Visions tiene vacio (nunca pisan un dato de Visions).
            // Visions guarda TIPOID en mayusculas ('CEDULA DE CIUDADANIA'); el catalogo de NEXO usa otra capitalizacion.
            var tipoidReal = string.IsNullOrWhiteSpace(c.TipoIdentificacionDetalle) ? null : c.TipoIdentificacionDetalle.Trim().ToUpperInvariant();
            var tipoidDefault = esJuridica ? "NIT" : "CEDULA DE CIUDADANIA";
            var empresa = esJuridica ? c.Nombre : null;
            // NITVERIFICA es char(1): un DV fuera de 0-9 es dato malo y se trata como ausente.
            var dvReal = c.DigitoVerificacion is >= 0 and <= 9 ? c.DigitoVerificacion.Value.ToString() : null;
            var dvCalc = ColombiaUtils.CalcularDigitoVerificacion(c.NIT)?.ToString();
            var telefono  = string.IsNullOrWhiteSpace(c.Telefono)  ? "3000000000"      : c.Telefono;
            var email     = string.IsNullOrWhiteSpace(c.Email)     ? "default@gmail.com"  : c.Email;
            var direccion = string.IsNullOrWhiteSpace(c.Direccion) ? "default"           : c.Direccion;
            // Usar nombres resueltos de Municipios; fallback a los textos libres de Departamento/Ciudad
            var departamento = c.NombreDept ?? c.Departamento;
            var ciudad = c.NombreMuni ?? c.Ciudad;

            // Validar campos obligatorios antes de escribir en Visions
            // (SegundoNombre, SegundoApellido, Telefono, Email y Direccion son opcionales — se usan defaults)
            // Para naturales: si falta apellido, intentar partir el nombre (ej. "Juan Perez" → apellido "Perez").
            // Si tampoco hay espacios, usar "." como placeholder mínimo válido para Visions.
            string? primerApellido = c.PrimerApellido;
            if (!esJuridica && string.IsNullOrWhiteSpace(primerApellido))
            {
                var partes = (c.PrimerNombre ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                primerApellido = partes.Length > 1 ? partes[^1] : ".";
            }

            // Jurídica sin nombre: omitir. Natural sin nombre: usar "." como placeholder mínimo aceptado por Visions.
            if (esJuridica && string.IsNullOrWhiteSpace(empresa))
            {
                _logger.LogWarning("Cliente NIT {NIT} omitido del sync a Visions: empresa/razón social vacía", c.NIT);
                continue;
            }
            var primerNombre = !esJuridica && string.IsNullOrWhiteSpace(c.PrimerNombre) ? "." : c.PrimerNombre;
            if (string.IsNullOrWhiteSpace(ciudad))       ciudad       = "SIN DATOS";
            if (string.IsNullOrWhiteSpace(departamento)) departamento = "SIN DATOS";

            try
            {
                // Asignar telefono y direccion segun tipo para evitar CASE WHEN con ambas ramas NULL
                var telNatural  = esJuridica ? null : telefono;
                var telEmpresa  = esJuridica ? telefono : null;
                var dirNatural  = esJuridica ? null : direccion;
                var dirEmpresa  = esJuridica ? direccion : null;

                await connection.ExecuteAsync(@"
                    MERGE dbo.USUARIOS AS dest
                    USING (SELECT @NIT AS NIT) AS src ON dest.NIT = src.NIT
                    WHEN MATCHED AND @SoloInsertar = 0 THEN UPDATE SET
                        -- Solo sobreescribir si NEXO tiene un valor real; si esta vacio conservar lo que Visions ya tenia
                        NOMBRE1    = CASE WHEN ISNULL(@Nombre1,'') NOT IN ('','.')    THEN @Nombre1    ELSE dest.NOMBRE1    END,
                        NOMBRE2    = CASE WHEN ISNULL(@Nombre2,'') NOT IN ('','.')    THEN @Nombre2    ELSE dest.NOMBRE2    END,
                        APELLIDO1  = CASE WHEN ISNULL(@Apellido1,'') NOT IN ('','.')  THEN @Apellido1  ELSE dest.APELLIDO1  END,
                        APELLIDO2  = CASE WHEN ISNULL(@Apellido2,'') NOT IN ('','.')  THEN @Apellido2  ELSE dest.APELLIDO2  END,
                        EMPRESA    = CASE WHEN ISNULL(@Empresa,'') <> ''    THEN @Empresa    ELSE dest.EMPRESA    END,
                        TIPOTERCERO= CASE WHEN ISNULL(@Tipotercero,'') <> '' THEN @Tipotercero ELSE dest.TIPOTERCERO END,
                        -- El TIPOID por defecto solo aplica si Visions lo tiene vacio o si cambio el tipo de persona
                        TIPOID     = CASE WHEN ISNULL(@Tipoid,'') <> '' AND RTRIM(ISNULL(dest.TIPOID,'')) = @Tipoid THEN dest.TIPOID
                                          WHEN ISNULL(@Tipoid,'') <> '' THEN @Tipoid
                                          WHEN RTRIM(ISNULL(dest.TIPOID,'')) = '' OR RTRIM(ISNULL(dest.TIPOTERCERO,'')) <> @Tipotercero THEN @TipoidDefault
                                          ELSE dest.TIPOID END,
                        NITVERIFICA= CASE WHEN ISNULL(@DvReal,'') <> '' THEN @DvReal
                                          WHEN RTRIM(ISNULL(dest.NITVERIFICA,'')) = '' AND ISNULL(@DvCalc,'') <> '' THEN @DvCalc
                                          ELSE dest.NITVERIFICA END,
                        EMAIL      = CASE WHEN RTRIM(ISNULL(dest.EMAIL,'')) NOT IN ('','default@gmail.com') THEN dest.EMAIL
                                         WHEN ISNULL(@Email,'') NOT IN ('','default@gmail.com') THEN @Email
                                         ELSE dest.EMAIL END,
                        -- Mismo codigo de municipio/departamento = misma ciudad: se conserva el texto de Visions
                        -- (el nombre del catalogo de NEXO puede escribirse distinto).
                        CIUDAD     = CASE WHEN ISNULL(@Ciudad,'') IN ('','SIN DATOS') THEN dest.CIUDAD
                                          WHEN ISNULL(@CiudadCodigo,'') <> '' AND RTRIM(ISNULL(dest.CIUDADCODIGO,'')) = @CiudadCodigo
                                               AND RTRIM(ISNULL(dest.DEPARTAMENTOCODIGO,'')) = ISNULL(@DeptCodigo,'')
                                               AND RTRIM(ISNULL(dest.CIUDAD,'')) <> '' THEN dest.CIUDAD
                                          ELSE @Ciudad END,
                        CIUDADCODIGO = CASE WHEN ISNULL(@CiudadCodigo,'') <> '' THEN @CiudadCodigo ELSE dest.CIUDADCODIGO END,
                        DEPARTAMENTO = CASE WHEN ISNULL(@Departamento,'') IN ('','SIN DATOS') THEN dest.DEPARTAMENTO
                                            WHEN ISNULL(@DeptCodigo,'') <> '' AND RTRIM(ISNULL(dest.DEPARTAMENTOCODIGO,'')) = @DeptCodigo
                                                 AND RTRIM(ISNULL(dest.DEPARTAMENTO,'')) <> '' THEN dest.DEPARTAMENTO
                                            ELSE @Departamento END,
                        DEPARTAMENTOCODIGO = CASE WHEN ISNULL(@DeptCodigo,'') <> '' THEN @DeptCodigo ELSE dest.DEPARTAMENTOCODIGO END,
                        PAIS = CASE WHEN RTRIM(ISNULL(dest.PAIS,'')) = '' THEN 'COLOMBIA' ELSE dest.PAIS END,
                        PAISCODIGO = CASE WHEN ISNULL(dest.PAISCODIGO,0) = 0 THEN 170 ELSE dest.PAISCODIGO END,
                        -- Visions es autoritativo para contacto: solo actualiza si Visions no tiene dato real
                        TELEFONOVIVE  = CASE WHEN RTRIM(ISNULL(dest.TELEFONOVIVE,''))    NOT IN ('','3000000000') THEN dest.TELEFONOVIVE
                                             WHEN ISNULL(@TelNatural,'') NOT IN ('','3000000000') THEN @TelNatural
                                             ELSE dest.TELEFONOVIVE END,
                        TELEFONOEMPRESA = CASE WHEN RTRIM(ISNULL(dest.TELEFONOEMPRESA,'')) NOT IN ('','3000000000') THEN dest.TELEFONOEMPRESA
                                               WHEN ISNULL(@TelEmpresa,'') NOT IN ('','3000000000') THEN @TelEmpresa
                                               ELSE dest.TELEFONOEMPRESA END,
                        DIRECCIONVIVE   = CASE WHEN RTRIM(ISNULL(dest.DIRECCIONVIVE,''))    NOT IN ('','default') THEN dest.DIRECCIONVIVE
                                               WHEN ISNULL(@DirNatural,'') NOT IN ('','default') THEN @DirNatural
                                               ELSE dest.DIRECCIONVIVE END,
                        DIRECCIONEMPRESA= CASE WHEN RTRIM(ISNULL(dest.DIRECCIONEMPRESA,'')) NOT IN ('','default') THEN dest.DIRECCIONEMPRESA
                                               WHEN ISNULL(@DirEmpresa,'') NOT IN ('','default') THEN @DirEmpresa
                                               ELSE dest.DIRECCIONEMPRESA END,
                        CLIENTE = 1
                    WHEN NOT MATCHED THEN INSERT
                        (NIT, NOMBRE1, NOMBRE2, APELLIDO1, APELLIDO2, EMPRESA, TIPOTERCERO, TIPOID,
                         NITVERIFICA, EMAIL, TELEFONOVIVE, TELEFONOEMPRESA, DIRECCIONVIVE, DIRECCIONEMPRESA,
                         CIUDAD, CIUDADCODIGO, DEPARTAMENTO, DEPARTAMENTOCODIGO, PAIS, PAISCODIGO, CLIENTE)
                    VALUES
                        (@NIT,
                         ISNULL(@Nombre1Ins,''), ISNULL(@Nombre2,''),
                         ISNULL(@Apellido1Ins,''), ISNULL(@Apellido2,''),
                         ISNULL(@EmpresaIns,''), ISNULL(@Tipotercero,''), ISNULL(@Tipoid, @TipoidDefault),
                         COALESCE(@DvReal, @DvCalc, ''),
                         ISNULL(@Email,''), ISNULL(@TelNatural,''), ISNULL(@TelEmpresa,''),
                         ISNULL(@DirNatural,''), ISNULL(@DirEmpresa,''),
                         ISNULL(@Ciudad,''), ISNULL(@CiudadCodigo,''),
                         ISNULL(@Departamento,''), ISNULL(@DeptCodigo,''),
                         'COLOMBIA', 170, 1);",
                    new
                    {
                        SoloInsertar = soloInsertar,
                        NIT          = T(c.NIT, 25),
                        // Para actualizar: solo datos reales de NEXO. Un nombre igual al NIT o un apellido
                        // deducido partiendo el nombre son relleno y no deben pisar lo que Visions tiene.
                        Nombre1      = T(esJuridica || EsRelleno(c.PrimerNombre, c.NIT) ? null : c.PrimerNombre, 255),
                        Nombre1Ins   = T(esJuridica ? null : primerNombre, 255),
                        Nombre2      = T(esJuridica ? null : c.SegundoNombre, 50),
                        Apellido1    = T(esJuridica || EsRelleno(c.PrimerApellido, c.NIT) ? null : c.PrimerApellido, 50),
                        Apellido1Ins = T(esJuridica ? null : primerApellido, 50),
                        Apellido2    = T(esJuridica ? null : c.SegundoApellido, 50),
                        Empresa      = T(EsRelleno(empresa, c.NIT) ? null : empresa, 50),
                        EmpresaIns   = T(empresa, 50),
                        Tipotercero  = T(tipotercero, 10),
                        Tipoid       = T(tipoidReal, 20),
                        TipoidDefault = tipoidDefault,
                        DvReal       = dvReal,
                        DvCalc       = dvCalc,
                        Email        = T(email, 50),
                        TelNatural   = T(telNatural, 50),
                        TelEmpresa   = T(telEmpresa, 50),
                        DirNatural   = T(dirNatural, 200),
                        DirEmpresa   = T(dirEmpresa, 50),
                        Ciudad       = T(ciudad, 50),
                        CiudadCodigo = T(c.CodigoMuni, 10),
                        Departamento = T(departamento, 50),
                        DeptCodigo   = T(c.CodigoDept, 10)
                    });

                fallosSeguidos = 0;
                _logger.LogDebug("Cliente NIT {NIT} sincronizado a USUARIOS en Visions", c.NIT);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al sincronizar cliente NIT {NIT} a Visions USUARIOS", c.NIT);
                // Solo un fallo de CONEXION aborta (Visions caido): asi el Worker no avanza la marca de
                // ultima sync y estos clientes se reintentan. Un dato malo de un cliente (truncamiento,
                // conversion) se registra y se sigue: no debe frenar ventas ni el resto del ciclo.
                if (EsFalloDeConexion(ex) && ++fallosSeguidos >= 3)
                    throw new InvalidOperationException("Sync de clientes NEXO → Visions abortado: Visions no responde.", ex);
            }
        }

        _logger.LogInformation("Clientes NEXO → Visions completado");
    }


    // dbo.USUARIOS → NEXO
    private async Task SincronizarVisionsANexoAsync(CancellationToken ct)
    {
        using var connection = _visionsDb.CreateConnection();

        var usuarios = (await connection.QueryAsync<UsuarioVisions>(
            @"SELECT NIT, TIPOTERCERO, TIPOID, NOMBRE1, NOMBRE2, APELLIDO1, APELLIDO2,
                     EMPRESA, REPRESENTANTE, TELEFONOVIVE, TELEFONOEMPRESA, EMAIL,
                     DIRECCIONVIVE, DIRECCIONEMPRESA, CIUDAD, DEPARTAMENTO,
                     CIUDADCODIGO, DEPARTAMENTOCODIGO, NITVERIFICA, REGIMEN
              FROM dbo.USUARIOS
              WHERE CLIENTE = 1 AND NIT IS NOT NULL AND NIT <> ''")).ToList();

        if (usuarios.Count == 0) return;

        _logger.LogInformation("Sincronizando {N} usuarios Visions → NEXO", usuarios.Count);

        foreach (var u in usuarios)
        {
            if (ct.IsCancellationRequested) break;

            try
            {
                // TIPOTERCERO es la autoridad cuando está presente.
                // Solo usar EMPRESA como fallback cuando TIPOTERCERO está vacío.
                var tipoTerceroSet = !string.IsNullOrWhiteSpace(u.TIPOTERCERO);
                var esJuridica = tipoTerceroSet
                    ? (u.TIPOTERCERO!).Contains("JURIDICA", StringComparison.OrdinalIgnoreCase)
                    : !string.IsNullOrWhiteSpace(u.EMPRESA);

                // Cuando NOMBRE1/APELLIDO1/EMPRESA estan vacios en USUARIOS (ej: CONSUMIDOR FINAL,
                // CUANTIAS MENORES), Visions guarda el nombre de pantalla en REPRESENTANTE.
                // Se inyecta como PrimerNombre para que el API lo use directamente como Nombre
                // sin tocar TipoPersona (que viene de TIPOTERCERO en Visions y determina el tipo
                // de identificación que se asigna en NEXO).
                // "." es el placeholder que el sync NEXO→Visions pone cuando faltan campos; tratarlo como vacío.
                var nombre1Real   = EsDotPlaceholder(u.NOMBRE1)   ? null : u.NOMBRE1;
                var apellido1Real = EsDotPlaceholder(u.APELLIDO1) ? null : u.APELLIDO1;
                var empresaReal   = EsDotPlaceholder(u.EMPRESA)   ? null : u.EMPRESA;

                var tieneNombrePersona = !string.IsNullOrWhiteSpace(nombre1Real) || !string.IsNullOrWhiteSpace(apellido1Real);
                var tieneNombreEmpresa = !string.IsNullOrWhiteSpace(empresaReal);
                var usaRepresentante   = !tieneNombrePersona && !tieneNombreEmpresa && !string.IsNullOrWhiteSpace(u.REPRESENTANTE);

                if (!tieneNombrePersona && !tieneNombreEmpresa && !usaRepresentante)
                {
                    // Todos los campos de nombre son "." o vacíos; usar NIT como nombre de display en NEXO.
                    nombre1Real = u.NIT;
                    tieneNombrePersona = true;
                }

                var telVisions  = esJuridica ? (u.TELEFONOEMPRESA ?? u.TELEFONOVIVE) : (u.TELEFONOVIVE ?? u.TELEFONOEMPRESA);
                var dirVisions  = esJuridica ? (u.DIRECCIONEMPRESA ?? u.DIRECCIONVIVE) : (u.DIRECCIONVIVE ?? u.DIRECCIONEMPRESA);

                await _apiClient.SyncClienteDesdeVisionsAsync(new SyncClienteDesdeVisionsRequest(
                    NIT: u.NIT,
                    TipoPersona: esJuridica ? "Juridica" : "Natural",
                    PrimerNombre: usaRepresentante ? u.REPRESENTANTE : nombre1Real,
                    SegundoNombre: usaRepresentante ? null : u.NOMBRE2,
                    PrimerApellido: usaRepresentante ? null : apellido1Real,
                    SegundoApellido: usaRepresentante ? null : u.APELLIDO2,
                    NombreEmpresa: empresaReal,
                    Telefono: string.IsNullOrWhiteSpace(telVisions)  ? "3000000000"      : telVisions,
                    Email:    (string.IsNullOrWhiteSpace(u.EMAIL) || u.EMAIL.Equals("default@gmail.com", StringComparison.OrdinalIgnoreCase)) ? null : u.EMAIL,
                    Direccion: string.IsNullOrWhiteSpace(dirVisions) ? "default"          : dirVisions,
                    Departamento: EsSinDatos(u.DEPARTAMENTO) ? null : u.DEPARTAMENTO,
                    Ciudad:       EsSinDatos(u.CIUDAD)       ? null : u.CIUDAD,
                    CodigoDept: u.DEPARTAMENTOCODIGO,
                    CodigoMuni: u.CIUDADCODIGO,
                    DigitoVerificacion: int.TryParse(u.NITVERIFICA, out var dv) ? dv : null,
                    TipoIdentificacionDetalle: string.IsNullOrWhiteSpace(u.TIPOID) ? null : u.TIPOID.Trim()
                ), ct);
            }
            catch (OperationCanceledException)
            {
                // Puede ser el stoppingToken o el timeout del HttpClient; en ambos casos no tiene sentido continuar.
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al sincronizar usuario NIT {NIT} desde Visions a NEXO", u.NIT);
            }
        }

        _logger.LogInformation("Usuarios Visions → NEXO completado");
    }

    private static string? T(string? s, int max) => s?.Length > max ? s[..max] : s;
    private static bool EsFalloDeConexion(Exception ex) =>
        ex is TimeoutException or System.IO.IOException
        || (ex is InvalidOperationException && ex is not Microsoft.Data.SqlClient.SqlException)
        || (ex is Microsoft.Data.SqlClient.SqlException s
            && (s.Class >= 20 || s.Number is -2 or -1 or 2 or 53 or 121 or 233 or 4060 or 10053 or 10054 or 10060 or 18456));

    private static bool EsRelleno(string? s, string? nit) =>
        string.IsNullOrWhiteSpace(s) || s.Trim() == "." || s.Trim() == (nit ?? "").Trim();
    private static bool EsDotPlaceholder(string? s) => !string.IsNullOrWhiteSpace(s) && s.Trim() == ".";
    private static bool EsSinDatos(string? s) => string.IsNullOrWhiteSpace(s) || s.Trim().Equals("SIN DATOS", StringComparison.OrdinalIgnoreCase);

    private record UsuarioVisions(
        string NIT, string? TIPOTERCERO, string? TIPOID,
        string? NOMBRE1, string? NOMBRE2, string? APELLIDO1, string? APELLIDO2,
        string? EMPRESA, string? REPRESENTANTE,
        string? TELEFONOVIVE, string? TELEFONOEMPRESA, string? EMAIL,
        string? DIRECCIONVIVE, string? DIRECCIONEMPRESA, string? CIUDAD, string? DEPARTAMENTO,
        string? CIUDADCODIGO, string? DEPARTAMENTOCODIGO, string? NITVERIFICA, string? REGIMEN
    );
}
