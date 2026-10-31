using System.Text.Json;
using Dapper;
using NexoApi.Common.Data;
using NexoApi.Features.Rrhh.Dtos;

namespace NexoApi.Features.Rrhh;

public interface IHorarioCuadreService
{
    Task<IEnumerable<PlantillaHorarioItem>> ListarPlantillasAsync();
    Task<PlantillaHorarioItem?> ObtenerPlantillaAsync(int plantillaId);
    Task<int> CrearPlantillaAsync(CrearPlantillaRequest req);
    Task ActualizarPlantillaAsync(int plantillaId, CrearPlantillaRequest req);
    Task EliminarPlantillaAsync(int plantillaId);
    Task<int> AgregarRestriccionAsync(int plantillaId, AgregarRestriccionRequest req);
    Task EliminarRestriccionAsync(int restriccionId);
    Task ToggleRestriccionAsync(int restriccionId);

    Task<ValidacionHorarioResult> ValidarConflictosAsync(int plantillaId);
    Task<PreviewHorarioResult> PreviewHorarioAsync(int plantillaId, GenerarHorarioRequest req);
    Task<HorarioGeneradoDetalle> GenerarHorarioAsync(int plantillaId, GenerarHorarioRequest req);

    Task<IEnumerable<HorarioGeneradoResumen>> ListarGeneradosAsync();
    Task<HorarioGeneradoDetalle?> ObtenerGeneradoAsync(int horarioGenId);
    Task CambiarEstadoAsync(int horarioGenId, string estado);
    Task ActivarHorarioAsync(int horarioGenId);
    Task<GenerarMasivoResponse> GenerarHorarioMasivoAsync(int plantillaId, GenerarMasivoRequest req);
    Task EliminarGeneradoAsync(int horarioGenId);
}

public class HorarioCuadreService(IDbConnectionFactory db) : IHorarioCuadreService
{
    private static readonly string[] NombresDia = ["", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo"];

    // Festivos Colombia 2024-2028. Actualizar anualmente en console.gov.co/festivos.
    // Los festivos de la Ley Emiliani están trasladados al lunes correspondiente.
    private static readonly HashSet<DateOnly> FestivosColombiaHash = new(new[]
    {
        // 2024
        "2024-01-01","2024-01-08","2024-03-25","2024-03-28","2024-03-29",
        "2024-05-01","2024-05-13","2024-06-03","2024-06-10","2024-07-01",
        "2024-07-20","2024-08-07","2024-08-19","2024-10-14","2024-11-04",
        "2024-11-11","2024-12-08","2024-12-25",
        // 2025
        "2025-01-01","2025-01-06","2025-03-24","2025-04-17","2025-04-18",
        "2025-05-01","2025-06-02","2025-06-23","2025-06-30","2025-07-20",
        "2025-08-07","2025-08-18","2025-10-13","2025-11-03","2025-11-17",
        "2025-12-08","2025-12-25",
        // 2026
        "2026-01-01","2026-01-12","2026-03-23","2026-04-02","2026-04-03",
        "2026-05-01","2026-05-18","2026-06-08","2026-06-15","2026-06-29",
        "2026-07-20","2026-08-07","2026-08-17","2026-10-12","2026-11-02",
        "2026-11-16","2026-12-08","2026-12-25",
        // 2027
        "2027-01-01","2027-01-11","2027-03-22","2027-03-25","2027-03-26",
        "2027-05-01","2027-05-10","2027-05-31","2027-06-07","2027-07-05",
        "2027-07-20","2027-08-07","2027-08-16","2027-10-18","2027-11-01",
        "2027-11-15","2027-12-08","2027-12-25",
        // 2028
        "2028-01-01","2028-01-10","2028-03-20","2028-04-13","2028-04-14",
        "2028-05-01","2028-05-29","2028-06-19","2028-06-26","2028-07-03",
        "2028-07-20","2028-08-07","2028-08-16","2028-10-16","2028-11-07",
        "2028-11-13","2028-12-08","2028-12-25",
    }.Select(DateOnly.Parse));

    // ---- Plantillas ----

    public async Task<IEnumerable<PlantillaHorarioItem>> ListarPlantillasAsync()
    {
        using var conn = db.CreateConnection();

        var rows = (await conn.QueryAsync("""
            SELECT p.PlantillaID, p.Nombre, p.EmpleadoID,
                   ISNULL(e.Nombres+' '+e.Apellidos,'') AS EmpleadoNombre,
                   p.HorarioBaseID, ISNULL(h.Nombre,'') AS HorarioBaseNombre,
                   p.Descripcion
            FROM Rrhh.PlantillaHorario p
            LEFT JOIN Rrhh.Empleados e ON e.EmpleadoID = p.EmpleadoID
            LEFT JOIN Rrhh.Horarios  h ON h.HorarioID  = p.HorarioBaseID
            ORDER BY p.PlantillaID DESC
            """)).AsList();

        if (rows.Count == 0) return [];

        var ids = rows.Select(r => (int)r.PlantillaID).ToList();
        var restriccionesRaw = (await conn.QueryAsync("""
            SELECT RestriccionID, PlantillaID, TipoRestriccion, Parametros, Descripcion, Activo
            FROM Rrhh.RestriccionHorario
            WHERE PlantillaID IN @ids
            ORDER BY RestriccionID
            """, new { ids })).AsList();

        var restricciones = restriccionesRaw
            .GroupBy(r => (int)r.PlantillaID)
            .ToDictionary(g => g.Key, g => g.Select(r => new RestriccionHorarioItem(
                (int)r.RestriccionID,
                (string)r.TipoRestriccion,
                (string)r.Parametros,
                (string)r.Descripcion,
                (bool)r.Activo
            )).ToList());

        return rows.Select(r => new PlantillaHorarioItem(
            (int)r.PlantillaID,
            (string)r.Nombre,
            r.EmpleadoID is null ? (int?)null : (int)r.EmpleadoID,
            string.IsNullOrEmpty((string)r.EmpleadoNombre) ? null : (string)r.EmpleadoNombre,
            r.HorarioBaseID is null ? (int?)null : (int)r.HorarioBaseID,
            string.IsNullOrEmpty((string)r.HorarioBaseNombre) ? null : (string)r.HorarioBaseNombre,
            (string)r.Descripcion,
            restricciones.TryGetValue((int)r.PlantillaID, out var rs) ? rs : []
        ));
    }

    public async Task<PlantillaHorarioItem?> ObtenerPlantillaAsync(int plantillaId)
    {
        var lista = await ListarPlantillasAsync();
        return lista.FirstOrDefault(p => p.PlantillaID == plantillaId);
    }

    public async Task<int> CrearPlantillaAsync(CrearPlantillaRequest req)
    {
        using var conn = db.CreateConnection();
        return await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Rrhh.PlantillaHorario (Nombre, EmpleadoID, HorarioBaseID, Descripcion)
            VALUES (@Nombre, @EmpleadoID, @HorarioBaseID, @Descripcion);
            SELECT SCOPE_IDENTITY();
            """, req);
    }

    public async Task ActualizarPlantillaAsync(int plantillaId, CrearPlantillaRequest req)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync("""
            UPDATE Rrhh.PlantillaHorario
            SET Nombre = @Nombre, EmpleadoID = @EmpleadoID,
                HorarioBaseID = @HorarioBaseID, Descripcion = @Descripcion
            WHERE PlantillaID = @id
            """, new { req.Nombre, req.EmpleadoID, req.HorarioBaseID, req.Descripcion, id = plantillaId });
    }

    public async Task EliminarPlantillaAsync(int plantillaId)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM Rrhh.PlantillaHorario WHERE PlantillaID = @id", new { id = plantillaId });
    }

    public async Task<int> AgregarRestriccionAsync(int plantillaId, AgregarRestriccionRequest req)
    {
        using var conn = db.CreateConnection();
        return await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Rrhh.RestriccionHorario (PlantillaID, TipoRestriccion, Parametros, Descripcion)
            VALUES (@plantillaId, @TipoRestriccion, @Parametros, @Descripcion);
            SELECT SCOPE_IDENTITY();
            """, new { plantillaId, req.TipoRestriccion, req.Parametros, req.Descripcion });
    }

    public async Task EliminarRestriccionAsync(int restriccionId)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM Rrhh.RestriccionHorario WHERE RestriccionID = @id", new { id = restriccionId });
    }

    public async Task ToggleRestriccionAsync(int restriccionId)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync("""
            UPDATE Rrhh.RestriccionHorario SET Activo = ~Activo WHERE RestriccionID = @id
            """, new { id = restriccionId });
    }

    // ---- Validación de conflictos ----

    public async Task<ValidacionHorarioResult> ValidarConflictosAsync(int plantillaId)
    {
        var plantilla = await ObtenerPlantillaAsync(plantillaId);
        if (plantilla is null) return new ValidacionHorarioResult(false, []);

        var rs = plantilla.Restricciones.Where(r => r.Activo).ToList();
        var advertencias = new List<AdvertenciaHorario>();

        // SIEMPRE_LIBRE + SIEMPRE_TRABAJA en mismo día
        var siempreLibre  = rs.Where(r => r.TipoRestriccion == "SIEMPRE_LIBRE").ToList();
        var siempreTrabaja = rs.Where(r => r.TipoRestriccion == "SIEMPRE_TRABAJA").ToList();
        foreach (var rl in siempreLibre)
        {
            int dia = ObtenerIntParam([rl], "SIEMPRE_LIBRE", "DiaSemana") ?? 0;
            if (siempreTrabaja.Any(rt => (ObtenerIntParam([rt], "SIEMPRE_TRABAJA", "DiaSemana") ?? 0) == dia))
                advertencias.Add(new("CONFLICTO", $"El día {NombresDia[dia]} tiene SIEMPRE_LIBRE y SIEMPRE_TRABAJA al mismo tiempo. SIEMPRE_LIBRE tiene prioridad."));
        }

        // SIEMPRE_LIBRE + OCURRENCIA_DIA_MES en mismo día
        var ocurrencias = rs.Where(r => r.TipoRestriccion == "OCURRENCIA_DIA_MES").ToList();
        foreach (var oc in ocurrencias)
        {
            int dia = ObtenerIntParam([oc], "OCURRENCIA_DIA_MES", "DiaSemana") ?? 0;
            if (siempreLibre.Any(rl => (ObtenerIntParam([rl], "SIEMPRE_LIBRE", "DiaSemana") ?? 0) == dia))
                advertencias.Add(new("ADVERTENCIA", $"OCURRENCIA_DIA_MES para {NombresDia[dia]} nunca aplicará porque ese día es SIEMPRE_LIBRE."));
        }

        // MIN > MAX horas semana
        decimal? minH = ObtenerDecimalParam(rs, "MIN_HORAS_SEMANA", "Horas");
        decimal? maxH = ObtenerDecimalParam(rs, "MAX_HORAS_SEMANA", "Horas");
        if (minH.HasValue && maxH.HasValue && minH.Value > maxH.Value)
            advertencias.Add(new("CONFLICTO", $"MIN_HORAS_SEMANA ({minH.Value}h) es mayor que MAX_HORAS_SEMANA ({maxH.Value}h). El horario no se puede generar correctamente."));

        // Múltiples restricciones del mismo tipo escalar
        foreach (var tipo in new[] { "MAX_DIAS_CONSECUTIVOS", "MIN_HORAS_SEMANA", "MAX_HORAS_SEMANA" })
        {
            if (rs.Count(r => r.TipoRestriccion == tipo) > 1)
                advertencias.Add(new("ADVERTENCIA", $"Hay múltiples restricciones {tipo} activas. Solo aplica la primera que encuentre el algoritmo."));
        }

        // SEMANA_LIBRE_PERIODICA con período=1 (todas las semanas libres)
        var semanaLib = rs.FirstOrDefault(r => r.TipoRestriccion == "SEMANA_LIBRE_PERIODICA");
        if (semanaLib is not null)
        {
            int cadaCuantas = ObtenerIntParam([semanaLib], "SEMANA_LIBRE_PERIODICA", "CadaCuantasSemanas") ?? 4;
            if (cadaCuantas == 1)
                advertencias.Add(new("CONFLICTO", "SEMANA_LIBRE_PERIODICA con período=1 marcaría TODAS las semanas como libres."));
        }

        // COBERTURA_MINIMA_EQUIPO informativa
        var cobertura = rs.FirstOrDefault(r => r.TipoRestriccion == "COBERTURA_MINIMA_EQUIPO");
        if (cobertura is not null)
        {
            int min = ObtenerIntParam([cobertura], "COBERTURA_MINIMA_EQUIPO", "MinEmpleados") ?? 1;
            advertencias.Add(new("INFO", $"Esta plantilla requiere mínimo {min} empleado(s) en simultáneo. La cobertura del equipo debe verificarse manualmente contra otros horarios."));
        }

        bool hayConflictos = advertencias.Any(a => a.Tipo == "CONFLICTO");
        return new ValidacionHorarioResult(hayConflictos, advertencias);
    }

    // ---- Preview (sin persistir) ----

    public async Task<PreviewHorarioResult> PreviewHorarioAsync(int plantillaId, GenerarHorarioRequest req)
    {
        var plantilla = await ObtenerPlantillaAsync(plantillaId)
            ?? throw new KeyNotFoundException($"Plantilla {plantillaId} no encontrada.");

        using var conn = db.CreateConnection();
        var (tipoCiclo, baseDias) = await CargarDatosBaseAsync(plantilla.HorarioBaseID, conn);

        var desde = DateOnly.FromDateTime(req.FechaDesde.Date);
        var hasta = CalcularHasta(req, desde);

        var dias = GenerarDias(tipoCiclo, baseDias, desde, hasta, plantilla.Restricciones);

        // Construir resumen ficticio (HorarioGenID=0)
        int totalDias = dias.Count;
        int diasLibres = dias.Count(d => d.EsLibre);
        decimal horasTotales = dias
            .Where(d => !d.EsLibre && d.HoraEntrada.HasValue && d.HoraSalida.HasValue)
            .Sum(d => (decimal)(d.HoraSalida!.Value - d.HoraEntrada!.Value).TotalHours);

        int? empId = req.EmpleadoID ?? plantilla.EmpleadoID;
        string? empNombre = empId == plantilla.EmpleadoID
            ? plantilla.EmpleadoNombre
            : await conn.ExecuteScalarAsync<string?>(
                "SELECT ISNULL(Nombres+' '+Apellidos,NULL) FROM Rrhh.Empleados WHERE EmpleadoID=@id",
                new { id = empId });

        var cabecera = new HorarioGeneradoResumen(
            0, req.Nombre,
            empId,
            empNombre,
            req.FechaDesde,
            hasta.ToDateTime(TimeOnly.MinValue),
            req.Modo, "PREVIEW",
            totalDias, diasLibres, horasTotales,
            DateTime.UtcNow);

        var items = MapDias(dias);
        var detalle = new HorarioGeneradoDetalle(cabecera, items);

        var validacion = await ValidarConflictosAsync(plantillaId);
        return new PreviewHorarioResult(detalle, validacion.Advertencias);
    }

    // ---- Generación ----

    public async Task<HorarioGeneradoDetalle> GenerarHorarioAsync(int plantillaId, GenerarHorarioRequest req)
    {
        var plantilla = await ObtenerPlantillaAsync(plantillaId)
            ?? throw new KeyNotFoundException($"Plantilla {plantillaId} no encontrada.");

        using var conn = db.CreateConnection();
        var (tipoCiclo, baseDias) = await CargarDatosBaseAsync(plantilla.HorarioBaseID, conn);

        var desde = DateOnly.FromDateTime(req.FechaDesde.Date);
        var hasta = CalcularHasta(req, desde);

        var diasGenerados = GenerarDias(tipoCiclo, baseDias, desde, hasta, plantilla.Restricciones);

        // Persist
        int totalDias = diasGenerados.Count;
        int diasLibres = diasGenerados.Count(d => d.EsLibre);
        decimal horasTotales = diasGenerados
            .Where(d => !d.EsLibre && d.HoraEntrada.HasValue && d.HoraSalida.HasValue)
            .Sum(d => (decimal)(d.HoraSalida!.Value - d.HoraEntrada!.Value).TotalHours);

        int horarioGenId = await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Rrhh.HorarioGenerado
                (PlantillaID, Nombre, EmpleadoID, FechaDesde, FechaHasta, Modo, Estado, TotalDias, DiasLibres, HorasTotales)
            VALUES
                (@PlantillaID, @Nombre, @EmpleadoID, @FechaDesde, @FechaHasta, @Modo, 'GENERADO', @TotalDias, @DiasLibres, @HorasTotales);
            SELECT SCOPE_IDENTITY();
            """, new
        {
            PlantillaID  = plantillaId,
            req.Nombre,
            EmpleadoID   = req.EmpleadoID ?? plantilla.EmpleadoID,
            FechaDesde   = desde.ToDateTime(TimeOnly.MinValue),
            FechaHasta   = (DateTime?)hasta.ToDateTime(TimeOnly.MinValue),
            req.Modo,
            TotalDias    = totalDias,
            DiasLibres   = diasLibres,
            HorasTotales = horasTotales,
        });

        foreach (var d in diasGenerados)
        {
            await conn.ExecuteAsync("""
                INSERT INTO Rrhh.HorarioGeneradoDia (HorarioGenID, Fecha, HoraEntrada, HoraSalida, EsLibre, EsExtra, Nota)
                VALUES (@HorarioGenID, @Fecha, @HoraEntrada, @HoraSalida, @EsLibre, @EsExtra, @Nota)
                """, new
            {
                HorarioGenID = horarioGenId,
                Fecha        = d.Fecha.ToDateTime(TimeOnly.MinValue),
                HoraEntrada  = d.HoraEntrada.HasValue ? (object)d.HoraEntrada.Value : DBNull.Value,
                HoraSalida   = d.HoraSalida.HasValue  ? (object)d.HoraSalida.Value  : DBNull.Value,
                d.EsLibre,
                d.EsExtra,
                d.Nota,
            });
        }

        return await ObtenerGeneradoAsync(horarioGenId)
            ?? throw new InvalidOperationException("Error al recuperar horario generado.");
    }

    // ---- Algoritmo central (puro, sin DB) ----

    private static List<DiaDraft> GenerarDias(
        string tipoCiclo,
        List<HorarioDiaRow> baseDias,
        DateOnly desde,
        DateOnly hasta,
        IEnumerable<RestriccionHorarioItem> todasLasRestricciones)
    {
        var restriccionesActivas = todasLasRestricciones.Where(r => r.Activo).ToList();

        int? maxConsecutivos = ObtenerIntParam(restriccionesActivas, "MAX_DIAS_CONSECUTIVOS", "Max");
        decimal? minHorasSemana = ObtenerDecimalParam(restriccionesActivas, "MIN_HORAS_SEMANA", "Horas");
        decimal? maxHorasSemana = ObtenerDecimalParam(restriccionesActivas, "MAX_HORAS_SEMANA", "Horas");

        var diasGenerados = new List<DiaDraft>();
        var current = desde;

        while (current <= hasta)
        {
            int isoWeek = IsoWeekNumber(current);
            string semanaLetra = tipoCiclo switch
            {
                "SEMANA_AB" => (isoWeek % 2 == 1) ? "A" : "B",
                "SEMANA_4"  => (isoWeek % 4) switch { 1 => "A", 2 => "B", 3 => "C", _ => "D" },
                _           => ""
            };

            int dw = DotNetDowToNexo(current.DayOfWeek);
            var baseDia = tipoCiclo == "FIJO"
                ? baseDias.FirstOrDefault(d => d.DiaSemana == dw && d.Semana == null)
                : baseDias.FirstOrDefault(d => d.DiaSemana == dw && d.Semana == semanaLetra);

            var draft = new DiaDraft
            {
                Fecha       = current,
                EsLibre     = baseDia is null,
                HoraEntrada = baseDia?.HoraEntrada,
                HoraSalida  = baseDia?.HoraSalida,
            };

            // P2: SIEMPRE_LIBRE / SIEMPRE_TRABAJA (por día de semana)
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion is "SIEMPRE_LIBRE" or "SIEMPRE_TRABAJA"))
            {
                int dia = ObtenerIntParam([r], r.TipoRestriccion, "DiaSemana") ?? 0;
                if (dia != dw) continue;
                if (r.TipoRestriccion == "SIEMPRE_LIBRE")
                {
                    draft.EsLibre = true;
                    draft.HoraEntrada = null;
                    draft.HoraSalida = null;
                }
                else
                {
                    draft.EsLibre = false;
                    draft.HoraEntrada ??= new TimeSpan(8, 0, 0);
                    draft.HoraSalida  ??= new TimeSpan(17, 0, 0);
                }
            }

            // P2.5: SEMANA_LIBRE_PERIODICA (semana completa libre cada N semanas)
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion == "SEMANA_LIBRE_PERIODICA"))
            {
                var p = ParseParams(r.Parametros);
                int cadaCuantas = p.TryGetValue("CadaCuantasSemanas", out var cv) && int.TryParse(cv, out var ci) ? ci : 4;
                int semanaBase  = p.TryGetValue("SemanaBase", out var sv) && int.TryParse(sv, out var si) ? si : 1;
                if (cadaCuantas < 2) continue;
                int semanaRelativa = (int)Math.Floor((current.DayNumber - desde.DayNumber) / 7.0);
                if (semanaRelativa % cadaCuantas == (semanaBase - 1) % cadaCuantas)
                {
                    draft.EsLibre = true;
                    draft.HoraEntrada = null;
                    draft.HoraSalida  = null;
                    if (string.IsNullOrEmpty(draft.Nota)) draft.Nota = "Semana libre periódica";
                }
            }

            // P3a: FESTIVOS_LIBRE / FESTIVOS_TRABAJA_EXTRA
            bool esFestivo = FestivosColombiaHash.Contains(current);
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion is "FESTIVOS_LIBRE" or "FESTIVOS_TRABAJA_EXTRA"))
            {
                if (!esFestivo) continue;
                if (r.TipoRestriccion == "FESTIVOS_LIBRE")
                {
                    draft.EsLibre = true;
                    draft.HoraEntrada = null;
                    draft.HoraSalida  = null;
                    if (string.IsNullOrEmpty(draft.Nota)) draft.Nota = "Festivo Colombia";
                }
                else // FESTIVOS_TRABAJA_EXTRA
                {
                    draft.EsLibre = false;
                    draft.EsExtra = true;
                    draft.HoraEntrada ??= new TimeSpan(8, 0, 0);
                    draft.HoraSalida  ??= new TimeSpan(17, 0, 0);
                    if (string.IsNullOrEmpty(draft.Nota)) draft.Nota = "Festivo — jornada extra";
                }
            }

            // P3b: OCURRENCIA_DIA_MES + legacy PRIMER/ULTIMO
            foreach (var r in restriccionesActivas.Where(r =>
                r.TipoRestriccion is "PRIMER_DIA_SEMANA_MES" or "ULTIMO_DIA_SEMANA_MES" or "OCURRENCIA_DIA_MES"))
            {
                int dia = ObtenerIntParam([r], r.TipoRestriccion, "DiaSemana") ?? 0;
                if (dia != dw) continue;
                int diasEnMes = DateTime.DaysInMonth(current.Year, current.Month);
                bool aplica;
                if (r.TipoRestriccion == "OCURRENCIA_DIA_MES")
                {
                    int ocurrencia = ObtenerIntParam([r], "OCURRENCIA_DIA_MES", "Ocurrencia") ?? 1;
                    aplica = EsNesimaOcurrenciaDiaSemana(current, dw, ocurrencia, diasEnMes);
                }
                else
                {
                    aplica = r.TipoRestriccion == "PRIMER_DIA_SEMANA_MES"
                        ? current.Day <= 7
                        : current.Day > diasEnMes - 7;
                }
                if (aplica)
                {
                    draft.EsLibre = false;
                    draft.EsExtra = baseDia is null;
                    draft.HoraEntrada ??= new TimeSpan(8, 0, 0);
                    draft.HoraSalida  ??= new TimeSpan(17, 0, 0);
                    if (!string.IsNullOrEmpty(r.Descripcion)) draft.Nota = r.Descripcion;
                }
            }

            // P3c: TURNO_DIA_SEMANA (horas especiales por día de semana)
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion == "TURNO_DIA_SEMANA"))
            {
                int dia = ObtenerIntParam([r], "TURNO_DIA_SEMANA", "DiaSemana") ?? 0;
                if (dia != dw) continue;
                var p = ParseParams(r.Parametros);
                if (p.TryGetValue("Entrada", out var entStr) && TimeSpan.TryParse(entStr, out var ent))
                    draft.HoraEntrada = ent;
                if (p.TryGetValue("Salida", out var salStr) && TimeSpan.TryParse(salStr, out var sal))
                    draft.HoraSalida = sal;
                if (draft.EsLibre) { draft.EsLibre = false; draft.EsExtra = true; }
            }

            // P3d: TURNO_SEMANA_ALTERNADA (horas distintas según semana par/impar)
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion == "TURNO_SEMANA_ALTERNADA"))
            {
                if (draft.EsLibre) continue; // solo aplica a días de trabajo
                var p = ParseParams(r.Parametros);
                string tipoSemana = p.TryGetValue("TipoSemana", out var ts) ? ts : "PAR";
                bool semanaAplica = tipoSemana == "PAR"
                    ? isoWeek % 2 == 0
                    : isoWeek % 2 == 1;
                if (!semanaAplica) continue;
                if (p.TryGetValue("Entrada", out var entStr) && TimeSpan.TryParse(entStr, out var ent))
                    draft.HoraEntrada = ent;
                if (p.TryGetValue("Salida", out var salStr) && TimeSpan.TryParse(salStr, out var sal))
                    draft.HoraSalida = sal;
            }

            // P4 (máxima prioridad): FECHA_LIBRE / FECHA_TRABAJA
            foreach (var r in restriccionesActivas.Where(r => r.TipoRestriccion is "FECHA_LIBRE" or "FECHA_TRABAJA"))
            {
                var p = ParseParams(r.Parametros);
                if (!p.TryGetValue("Fecha", out var fechaStr)) continue;
                if (!DateOnly.TryParse(fechaStr, out var fecha) || fecha != current) continue;
                if (r.TipoRestriccion == "FECHA_LIBRE")
                {
                    draft.EsLibre = true;
                    draft.HoraEntrada = null;
                    draft.HoraSalida  = null;
                    if (!string.IsNullOrEmpty(r.Descripcion)) draft.Nota = r.Descripcion;
                }
                else
                {
                    draft.EsLibre = false;
                    draft.EsExtra = baseDia is null;
                    draft.HoraEntrada ??= new TimeSpan(8, 0, 0);
                    draft.HoraSalida  ??= new TimeSpan(17, 0, 0);
                    if (!string.IsNullOrEmpty(r.Descripcion)) draft.Nota = r.Descripcion;
                }
            }

            diasGenerados.Add(draft);
            current = current.AddDays(1);
        }

        // Post-proceso 1: MAX_DIAS_CONSECUTIVOS (primera pasada)
        AplicarMaxConsecutivos(diasGenerados, maxConsecutivos);

        // Post-proceso 2: MIN/MAX_HORAS_SEMANA
        if (minHorasSemana.HasValue || maxHorasSemana.HasValue)
        {
            var defaultEntrada = new TimeSpan(8, 0, 0);
            var defaultSalida  = new TimeSpan(17, 0, 0);

            var semanas = diasGenerados
                .GroupBy(d => IsoWeekNumber(d.Fecha) + "_" + d.Fecha.Year)
                .Select(g => g.ToList())
                .ToList();

            foreach (var sem in semanas)
            {
                // Semanas parciales (< 5 días en el rango): solo aplica MAX, no MIN
                bool semanaCompleta = sem.Count >= 5;

                decimal horasSem() => sem
                    .Where(d => !d.EsLibre && d.HoraEntrada.HasValue && d.HoraSalida.HasValue)
                    .Sum(d => (decimal)(d.HoraSalida!.Value - d.HoraEntrada!.Value).TotalHours);

                if (minHorasSemana.HasValue && semanaCompleta)
                {
                    foreach (var d in sem.Where(x => x.EsLibre).ToList())
                    {
                        if (horasSem() >= minHorasSemana.Value) break;
                        d.EsLibre     = false;
                        d.EsExtra     = true;
                        d.HoraEntrada = defaultEntrada;
                        d.HoraSalida  = defaultSalida;
                        d.Nota        = $"Día activado para cumplir mín. {minHorasSemana.Value}h/sem.";
                    }
                }

                if (maxHorasSemana.HasValue)
                {
                    foreach (var d in sem.Where(x => !x.EsLibre).ToList().AsEnumerable().Reverse())
                    {
                        if (horasSem() <= maxHorasSemana.Value) break;
                        d.EsLibre     = true;
                        d.HoraEntrada = null;
                        d.HoraSalida  = null;
                        d.Nota        = $"Día removido para no exceder máx. {maxHorasSemana.Value}h/sem.";
                    }
                }
            }
        }

        // Post-proceso 3: MAX_DIAS_CONSECUTIVOS segunda pasada
        // Necesaria porque MIN_HORAS pudo activar días que creen nuevas rachas.
        AplicarMaxConsecutivos(diasGenerados, maxConsecutivos);

        return diasGenerados;
    }

    // ---- Activar (ACTIVO + asignar a empleado) ----

    public async Task ActivarHorarioAsync(int horarioGenId)
    {
        using var conn = db.CreateConnection();

        var gen = await conn.QuerySingleOrDefaultAsync("""
            SELECT g.HorarioGenID, g.EmpleadoID, g.FechaDesde, g.PlantillaID
            FROM Rrhh.HorarioGenerado g WHERE g.HorarioGenID = @id
            """, new { id = horarioGenId });

        if (gen is null) throw new KeyNotFoundException($"Horario generado {horarioGenId} no encontrado.");

        // Cambiar estado a ACTIVO
        await conn.ExecuteAsync(
            "UPDATE Rrhh.HorarioGenerado SET Estado = 'ACTIVO' WHERE HorarioGenID = @id",
            new { id = horarioGenId });

        // Asignar horario base al empleado si aplica
        if (gen.EmpleadoID is null || gen.PlantillaID is null) return;

        int? horarioBaseId = await conn.QuerySingleOrDefaultAsync<int?>(
            "SELECT HorarioBaseID FROM Rrhh.PlantillaHorario WHERE PlantillaID = @id",
            new { id = (int)gen.PlantillaID });

        if (!horarioBaseId.HasValue) return;

        DateTime fechaDesde = (DateTime)gen.FechaDesde;
        int empleadoId      = (int)gen.EmpleadoID;

        await conn.ExecuteAsync("""
            IF NOT EXISTS (
                SELECT 1 FROM Rrhh.EmpleadoHorarios
                WHERE EmpleadoID = @EmpleadoID AND HorarioID = @HorarioID
                  AND CAST(Desde AS DATE) = CAST(@Desde AS DATE))
            INSERT INTO Rrhh.EmpleadoHorarios (EmpleadoID, HorarioID, Desde)
            VALUES (@EmpleadoID, @HorarioID, @Desde)
            """, new { EmpleadoID = empleadoId, HorarioID = horarioBaseId.Value, Desde = fechaDesde });
    }

    // ---- Read generados ----

    public async Task<IEnumerable<HorarioGeneradoResumen>> ListarGeneradosAsync()
    {
        using var conn = db.CreateConnection();
        return await conn.QueryAsync<HorarioGeneradoResumen>("""
            SELECT g.HorarioGenID, g.Nombre, g.EmpleadoID,
                   ISNULL(e.Nombres+' '+e.Apellidos,'') AS EmpleadoNombre,
                   g.FechaDesde, g.FechaHasta, g.Modo, g.Estado,
                   g.TotalDias, g.DiasLibres, g.HorasTotales, g.CreadoEn
            FROM Rrhh.HorarioGenerado g
            LEFT JOIN Rrhh.Empleados e ON e.EmpleadoID = g.EmpleadoID
            ORDER BY g.HorarioGenID DESC
            """);
    }

    public async Task<HorarioGeneradoDetalle?> ObtenerGeneradoAsync(int horarioGenId)
    {
        using var conn = db.CreateConnection();

        var cab = await conn.QuerySingleOrDefaultAsync<HorarioGeneradoResumen>("""
            SELECT g.HorarioGenID, g.Nombre, g.EmpleadoID,
                   ISNULL(e.Nombres+' '+e.Apellidos,'') AS EmpleadoNombre,
                   g.FechaDesde, g.FechaHasta, g.Modo, g.Estado,
                   g.TotalDias, g.DiasLibres, g.HorasTotales, g.CreadoEn
            FROM Rrhh.HorarioGenerado g
            LEFT JOIN Rrhh.Empleados e ON e.EmpleadoID = g.EmpleadoID
            WHERE g.HorarioGenID = @id
            """, new { id = horarioGenId });

        if (cab is null) return null;

        var diasRaw = await conn.QueryAsync("""
            SELECT DiaID, Fecha, HoraEntrada, HoraSalida, EsLibre, EsExtra, Nota
            FROM Rrhh.HorarioGeneradoDia
            WHERE HorarioGenID = @id
            ORDER BY Fecha
            """, new { id = horarioGenId });

        var dias = diasRaw.Select(d =>
        {
            DateTime fecha    = (DateTime)d.Fecha;
            TimeSpan? entrada = (TimeSpan?)d.HoraEntrada;
            TimeSpan? salida  = (TimeSpan?)d.HoraSalida;
            int dw            = DotNetDowToNexo(DateOnly.FromDateTime(fecha).DayOfWeek);
            decimal horas     = (entrada.HasValue && salida.HasValue)
                ? (decimal)(salida.Value - entrada.Value).TotalHours : 0m;
            return new HorarioGeneradoDiaItem(
                (int)d.DiaID,
                fecha,
                dw,
                dw > 0 && dw <= 7 ? NombresDia[dw] : "",
                entrada.HasValue ? $"{entrada.Value:hh\\:mm}" : null,
                salida.HasValue  ? $"{salida.Value:hh\\:mm}"  : null,
                (bool)d.EsLibre,
                (bool)d.EsExtra,
                (string?)d.Nota ?? "",
                horas
            );
        }).ToList();

        return new HorarioGeneradoDetalle(cab, dias);
    }

    public async Task CambiarEstadoAsync(int horarioGenId, string estado)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE Rrhh.HorarioGenerado SET Estado = @estado WHERE HorarioGenID = @id",
            new { estado, id = horarioGenId });
    }

    public async Task<GenerarMasivoResponse> GenerarHorarioMasivoAsync(int plantillaId, GenerarMasivoRequest req)
    {
        var plantilla = await ObtenerPlantillaAsync(plantillaId)
            ?? throw new KeyNotFoundException($"Plantilla {plantillaId} no encontrada.");

        using var conn = db.CreateConnection();
        var empleados = (await conn.QueryAsync("""
            SELECT EmpleadoID, ISNULL(Nombres+' '+Apellidos,'') AS NombreCompleto
            FROM Rrhh.Empleados
            WHERE Estado = 1
            ORDER BY Apellidos, Nombres
            """)).ToList();

        var resultados = new List<GenerarMasivoResultado>();

        foreach (var emp in empleados)
        {
            int empId = (int)emp.EmpleadoID;
            string empNombre = (string)emp.NombreCompleto;
            try
            {
                var genReq = new GenerarHorarioRequest(
                    $"{req.NombreBase} — {empNombre}",
                    req.Modo,
                    req.FechaDesde,
                    req.FechaHasta,
                    empId);
                var detalle = await GenerarHorarioAsync(plantillaId, genReq);
                resultados.Add(new(empId, empNombre, true, null, detalle.Cabecera.HorarioGenID));
            }
            catch (Exception ex)
            {
                resultados.Add(new(empId, empNombre, false, ex.Message, null));
            }
        }

        return new GenerarMasivoResponse(
            resultados.Count,
            resultados.Count(r => r.Exito),
            resultados.Count(r => !r.Exito),
            resultados);
    }

    public async Task EliminarGeneradoAsync(int horarioGenId)
    {
        using var conn = db.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM Rrhh.HorarioGenerado WHERE HorarioGenID = @id", new { id = horarioGenId });
    }

    // ---- Helpers privados ----

    private async Task<(string TipoCiclo, List<HorarioDiaRow> BaseDias)> CargarDatosBaseAsync(
        int? horarioBaseId, System.Data.IDbConnection conn)
    {
        if (!horarioBaseId.HasValue) return ("FIJO", []);

        var tipoCiclo = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT TipoCiclo FROM Rrhh.Horarios WHERE HorarioID = @id",
            new { id = horarioBaseId.Value }) ?? "FIJO";

        var baseDias = (await conn.QueryAsync<HorarioDiaRow>("""
            SELECT DiaSemana, Semana, HoraEntrada, HoraSalida
            FROM Rrhh.HorarioDias WHERE HorarioID = @id
            """, new { id = horarioBaseId.Value })).ToList();

        return (tipoCiclo, baseDias);
    }

    private static DateOnly CalcularHasta(GenerarHorarioRequest req, DateOnly desde) => req.Modo switch
    {
        "MES"        => desde.AddMonths(1).AddDays(-1),
        "ANO"        => desde.AddYears(1).AddDays(-1),
        "PERMANENTE" => desde.AddYears(2).AddDays(-1),
        _            => req.FechaHasta.HasValue
                        ? DateOnly.FromDateTime(req.FechaHasta.Value.Date)
                        : desde.AddMonths(1).AddDays(-1)
    };

    private static List<HorarioGeneradoDiaItem> MapDias(List<DiaDraft> drafts)
        => drafts.Select(d =>
        {
            int dw    = DotNetDowToNexo(d.Fecha.DayOfWeek);
            decimal h = (d.HoraEntrada.HasValue && d.HoraSalida.HasValue)
                ? (decimal)(d.HoraSalida!.Value - d.HoraEntrada!.Value).TotalHours : 0m;
            return new HorarioGeneradoDiaItem(
                0,
                d.Fecha.ToDateTime(TimeOnly.MinValue),
                dw,
                dw > 0 && dw <= 7 ? NombresDia[dw] : "",
                d.HoraEntrada.HasValue ? $"{d.HoraEntrada.Value:hh\\:mm}" : null,
                d.HoraSalida.HasValue  ? $"{d.HoraSalida.Value:hh\\:mm}"  : null,
                d.EsLibre,
                d.EsExtra,
                d.Nota,
                h
            );
        }).ToList();

    private static void AplicarMaxConsecutivos(List<DiaDraft> dias, int? maxConsecutivos)
    {
        if (!maxConsecutivos.HasValue) return;
        int streak = 0;
        foreach (var d in dias)
        {
            if (d.EsLibre) { streak = 0; continue; }
            streak++;
            if (streak > maxConsecutivos.Value)
            {
                d.EsLibre     = true;
                d.HoraEntrada = null;
                d.HoraSalida  = null;
                d.Nota        = "Descanso forzado (máx. días consecutivos)";
                streak        = 0;
            }
        }
    }

    private sealed class DiaDraft
    {
        public DateOnly  Fecha       { get; set; }
        public bool      EsLibre     { get; set; }
        public bool      EsExtra     { get; set; }
        public TimeSpan? HoraEntrada { get; set; }
        public TimeSpan? HoraSalida  { get; set; }
        public string    Nota        { get; set; } = "";
    }

    private record HorarioRow(int HorarioID, string TipoCiclo);
    private record HorarioDiaRow(int DiaSemana, string? Semana, TimeSpan HoraEntrada, TimeSpan HoraSalida);

    private static bool EsNesimaOcurrenciaDiaSemana(DateOnly date, int diaSemana, int ocurrencia, int diasEnMes)
    {
        if (DotNetDowToNexo(date.DayOfWeek) != diaSemana) return false;
        if (ocurrencia > 0)
        {
            int count = 0;
            for (int d = 1; d <= date.Day; d++)
                if (DotNetDowToNexo(new DateOnly(date.Year, date.Month, d).DayOfWeek) == diaSemana)
                    count++;
            return count == ocurrencia;
        }
        return date.Day > diasEnMes - 7; // último
    }

    private static int DotNetDowToNexo(DayOfWeek dow) => dow switch
    {
        DayOfWeek.Monday    => 1,
        DayOfWeek.Tuesday   => 2,
        DayOfWeek.Wednesday => 3,
        DayOfWeek.Thursday  => 4,
        DayOfWeek.Friday    => 5,
        DayOfWeek.Saturday  => 6,
        DayOfWeek.Sunday    => 7,
        _                   => 0,
    };

    private static int IsoWeekNumber(DateOnly date)
        => System.Globalization.ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue));

    private static Dictionary<string, string> ParseParams(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch { return []; }
    }

    private static int? ObtenerIntParam(IEnumerable<RestriccionHorarioItem> restricciones, string tipo, string campo)
    {
        var r = restricciones.FirstOrDefault(x => x.TipoRestriccion == tipo);
        if (r is null) return null;
        var p = ParseParams(r.Parametros);
        return p.TryGetValue(campo, out var v) && int.TryParse(v, out var n) ? n : null;
    }

    private static decimal? ObtenerDecimalParam(IEnumerable<RestriccionHorarioItem> restricciones, string tipo, string campo)
    {
        var r = restricciones.FirstOrDefault(x => x.TipoRestriccion == tipo);
        if (r is null) return null;
        var p = ParseParams(r.Parametros);
        return p.TryGetValue(campo, out var v) && decimal.TryParse(v, out var n) ? n : null;
    }
}
