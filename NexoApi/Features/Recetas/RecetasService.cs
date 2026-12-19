using ClosedXML.Excel;
using Dapper;
using NexoApi.Common.Data;
using NexoApi.Features.Recetas.Dtos;

namespace NexoApi.Features.Recetas;

public interface IRecetasService
{
    Task<int> CrearAsync(CrearRecetaRequest request);
    Task<int> CrearNuevaVersionAsync(int recetaBaseId, CrearNuevaVersionRequest request);
    Task<RecetasPageResponse> ListarAsync(int? productoTerminadoId, bool soloActivas, int page, int pageSize);
    Task<List<RecetaExportItem>> ListarParaExportarAsync(int? productoTerminadoId, bool soloActivas);
    Task<IEnumerable<RecetaDetalleItem>> ObtenerDetalleAsync(int recetaId);
    Task DesactivarAsync(int recetaId);
    Task<ImportarRecetasResult> ImportarExcelAsync(Stream stream);
}

public class RecetasService : IRecetasService
{
    private readonly IDbConnectionFactory _db;

    public RecetasService(IDbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<int> CrearAsync(CrearRecetaRequest r)
    {
        using var connection = _db.CreateConnection();
        connection.Open();

        await ValidarInsumosPTAsync(connection, null, r.ProductoTerminadoID, r.Detalle);

        var yaExiste = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Produccion.RecetaBOM WHERE ProductoTerminadoID = @pt AND Estado = 1",
            new { pt = r.ProductoTerminadoID });
        if (yaExiste > 0)
            throw new InvalidOperationException(
                "Este producto terminado ya tiene una receta activa. Usá Nueva Versión para actualizarla.");

        using var transaction = connection.BeginTransaction();

        try
        {
            const string sqlHeader = @"
                INSERT INTO Produccion.RecetaBOM
                    (ProductoTerminadoID, NombreReceta, Version, CantidadRendimientoBase)
                OUTPUT INSERTED.RecetaID
                VALUES (@ProductoTerminadoID, @NombreReceta, 1, @CantidadRendimientoBase)";

            var recetaId = await connection.ExecuteScalarAsync<int>(sqlHeader, new
            {
                r.ProductoTerminadoID,
                r.NombreReceta,
                r.CantidadRendimientoBase
            }, transaction);

            await InsertarDetalleAsync(connection, transaction, recetaId, r.Detalle);
            await InsertarMaquinariaAsync(connection, transaction, recetaId, r.Maquinas);

            transaction.Commit();
            return recetaId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private record RecetaBaseInfo(int ProductoTerminadoID, int VersionActual);

    public async Task<int> CrearNuevaVersionAsync(int recetaBaseId, CrearNuevaVersionRequest r)
    {
        using var connection = _db.CreateConnection();
        connection.Open();

        var ptId = await connection.ExecuteScalarAsync<int?>(
            "SELECT ProductoTerminadoID FROM Produccion.RecetaBOM WHERE RecetaID = @RecetaBaseId",
            new { RecetaBaseId = recetaBaseId });

        if (ptId.HasValue)
            await ValidarInsumosPTAsync(connection, recetaBaseId, ptId.Value, r.Detalle);

        using var transaction = connection.BeginTransaction();

        try
        {
            // Dapper no soporta mapear una fila directo a ValueTuple -- con
            // (int,int) esto fallaba con 500 en TODA llamada a este endpoint.
            var baseInfo = await connection.QuerySingleOrDefaultAsync<RecetaBaseInfo>(
                "SELECT ProductoTerminadoID, Version AS VersionActual FROM Produccion.RecetaBOM WHERE RecetaID = @RecetaBaseId",
                new { RecetaBaseId = recetaBaseId }, transaction);

            if (baseInfo is null)
                throw new KeyNotFoundException($"No existe la receta {recetaBaseId} para versionar.");

            const string sqlHeader = @"
                INSERT INTO Produccion.RecetaBOM
                    (ProductoTerminadoID, NombreReceta, Version, CantidadRendimientoBase)
                OUTPUT INSERTED.RecetaID
                VALUES (@ProductoTerminadoID, @NombreReceta, @NuevaVersion, @CantidadRendimientoBase)";

            var nuevaRecetaId = await connection.ExecuteScalarAsync<int>(sqlHeader, new
            {
                baseInfo.ProductoTerminadoID,
                r.NombreReceta,
                NuevaVersion = baseInfo.VersionActual + 1,
                r.CantidadRendimientoBase
            }, transaction);

            await InsertarDetalleAsync(connection, transaction, nuevaRecetaId, r.Detalle);
            await InsertarMaquinariaAsync(connection, transaction, nuevaRecetaId, r.Maquinas);

            await connection.ExecuteAsync(
                "UPDATE Produccion.RecetaBOM SET Estado = 0 WHERE RecetaID = @RecetaBaseId",
                new { RecetaBaseId = recetaBaseId }, transaction);

            transaction.Commit();
            return nuevaRecetaId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static async Task InsertarDetalleAsync(
        System.Data.IDbConnection connection, System.Data.IDbTransaction transaction,
        int recetaId, List<DetalleRecetaRequest> detalle)
    {
        const string sqlDetalle = @"
            INSERT INTO Produccion.RecetaBOM_Detalle
                (RecetaID, InsumoID, CantidadRequerida, PorcentajeMermaEstandar, CentroTrabajoID, Orden)
            VALUES
                (@RecetaID, @InsumoID, @CantidadRequerida, @PorcentajeMermaEstandar, @CentroTrabajoID, @Orden)";

        if (detalle.Any(d => d.CantidadRequerida <= 0))
            throw new InvalidOperationException("Todos los insumos deben tener CantidadRequerida mayor a 0.");

        foreach (var linea in detalle)
        {
            await connection.ExecuteAsync(sqlDetalle, new
            {
                RecetaID = recetaId,
                linea.InsumoID,
                linea.CantidadRequerida,
                linea.PorcentajeMermaEstandar,
                linea.CentroTrabajoID,
                linea.Orden
            }, transaction);
        }
    }

    private static async Task InsertarMaquinariaAsync(
        System.Data.IDbConnection conn, System.Data.IDbTransaction tx,
        int recetaId, List<MaquinariaRecetaInput>? maquinas)
    {
        if (maquinas is null || maquinas.Count == 0) return;
        const string sql = """
            INSERT INTO Produccion.RecetaMaquinaria (RecetaID, MaquinariaID, HorasEstimadasPorLote, Notas)
            VALUES (@RecetaID, @MaquinariaID, @HorasEstimadasPorLote, @Notas)
            """;
        foreach (var m in maquinas)
            await conn.ExecuteAsync(sql, new { RecetaID = recetaId, m.MaquinariaID, m.HorasEstimadasPorLote, m.Notas }, tx);
    }

    public async Task<RecetasPageResponse> ListarAsync(int? productoTerminadoId, bool soloActivas, int page, int pageSize)
    {
        using var connection = _db.CreateConnection();

        const string sqlCount = @"
            SELECT COUNT(*)
            FROM Produccion.RecetaBOM r
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = r.ProductoTerminadoID
            WHERE (@ProductoTerminadoId IS NULL OR r.ProductoTerminadoID = @ProductoTerminadoId)
              AND (@SoloActivas = 0 OR r.Estado = 1)";

        const string sql = @"
            SELECT r.RecetaID, r.ProductoTerminadoID, a.Nombre AS ProductoTerminado, r.NombreReceta, r.Version,
                   r.CantidadRendimientoBase, ISNULL(p.Presentacion, ISNULL(a.PresentacionCodigo, '')) AS UnidadRendimiento, r.Estado,
                   ISNULL(
                       (SELECT SUM(d.CantidadRequerida * (1 + d.PorcentajeMermaEstandar / 100.0)
                                   * ISNULL(NULLIF(ins.CostoPromedio, 0), ISNULL(ins.Costo, 0)))
                        FROM Produccion.RecetaBOM_Detalle d
                        JOIN Catalogo.Tarjetas ins ON ins.ArticuloID = d.InsumoID
                        WHERE d.RecetaID = r.RecetaID)
                       / NULLIF(r.CantidadRendimientoBase, 0)
                   , 0) AS CostoEstimado
            FROM Produccion.RecetaBOM r
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = r.ProductoTerminadoID
            LEFT JOIN Catalogo.Presentacion p ON p.Codigo = a.PresentacionCodigo
            WHERE (@ProductoTerminadoId IS NULL OR r.ProductoTerminadoID = @ProductoTerminadoId)
              AND (@SoloActivas = 0 OR r.Estado = 1)
            ORDER BY a.Nombre, r.Version DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

        var param = new { ProductoTerminadoId = productoTerminadoId, SoloActivas = soloActivas,
                          Offset = (page - 1) * pageSize, PageSize = pageSize };

        var total = await connection.ExecuteScalarAsync<int>(sqlCount, param);
        var items = await connection.QueryAsync<RecetaResumen>(sql, param);
        return new RecetasPageResponse(items.ToList(), total);
    }

    private record DetalleExportRaw(
        int RecetaDetalleID, int RecetaID, int InsumoID, string Insumo, decimal CantidadRequerida,
        string Unidad, decimal PorcentajeMermaEstandar, int? CentroTrabajoID, int Orden);

    public async Task<List<RecetaExportItem>> ListarParaExportarAsync(int? productoTerminadoId, bool soloActivas)
    {
        using var connection = _db.CreateConnection();

        // Misma lógica que ListarAsync pero sin paginación y con ProductoTerminadoID
        const string sqlRecetas = @"
            SELECT r.RecetaID, r.ProductoTerminadoID, a.Nombre AS ProductoTerminado, r.NombreReceta, r.Version,
                   r.CantidadRendimientoBase, ISNULL(p.Presentacion, ISNULL(a.PresentacionCodigo, '')) AS UnidadRendimiento,
                   r.Estado,
                   ISNULL(
                       (SELECT SUM(d.CantidadRequerida * (1 + d.PorcentajeMermaEstandar / 100.0)
                                   * ISNULL(NULLIF(ins.CostoPromedio, 0), ISNULL(ins.Costo, 0)))
                        FROM Produccion.RecetaBOM_Detalle d
                        JOIN Catalogo.Tarjetas ins ON ins.ArticuloID = d.InsumoID
                        WHERE d.RecetaID = r.RecetaID)
                       / NULLIF(r.CantidadRendimientoBase, 0)
                   , 0) AS CostoEstimado
            FROM Produccion.RecetaBOM r
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = r.ProductoTerminadoID
            LEFT JOIN Catalogo.Presentacion p ON p.Codigo = a.PresentacionCodigo
            WHERE (@ProductoTerminadoId IS NULL OR r.ProductoTerminadoID = @ProductoTerminadoId)
              AND (@SoloActivas = 0 OR r.Estado = 1)
            ORDER BY a.Nombre, r.Version DESC";

        var param = new { ProductoTerminadoId = productoTerminadoId, SoloActivas = soloActivas };
        var resumen = (await connection.QueryAsync<RecetaResumen>(sqlRecetas, param)).ToList();
        if (resumen.Count == 0) return new();

        var recetaIds = resumen.Select(r => r.RecetaID).ToList();

        const string sqlDetalle = @"
            SELECT d.RecetaDetalleID, d.RecetaID, d.InsumoID, a.Nombre AS Insumo, d.CantidadRequerida,
                   ISNULL(NULLIF(ISNULL(p.Presentacion, a.PresentacionCodigo), ''), 'Sin unidad') AS Unidad,
                   d.PorcentajeMermaEstandar, d.CentroTrabajoID, d.Orden
            FROM Produccion.RecetaBOM_Detalle d
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = d.InsumoID
            LEFT JOIN Catalogo.Presentacion p ON p.Codigo = a.PresentacionCodigo
            WHERE d.RecetaID IN @RecetaIds
            ORDER BY d.RecetaID, d.Orden";

        var todoDetalle = (await connection.QueryAsync<DetalleExportRaw>(sqlDetalle, new { RecetaIds = recetaIds })).ToList();
        var detallePorReceta = todoDetalle.GroupBy(d => d.RecetaID)
            .ToDictionary(g => g.Key, g => g.Select(d =>
                new RecetaDetalleItem(d.RecetaDetalleID, d.InsumoID, d.Insumo, d.CantidadRequerida,
                                      d.Unidad, d.PorcentajeMermaEstandar, d.CentroTrabajoID, d.Orden))
                .ToList());

        return resumen
            .Select(r => new RecetaExportItem(r.RecetaID, r.ProductoTerminado, r.NombreReceta, r.Version,
                r.CantidadRendimientoBase, r.UnidadRendimiento, r.Estado, r.CostoEstimado,
                detallePorReceta.GetValueOrDefault(r.RecetaID) ?? new()))
            .ToList();
    }

    public async Task<IEnumerable<RecetaDetalleItem>> ObtenerDetalleAsync(int recetaId)
    {
        using var connection = _db.CreateConnection();

        const string sql = @"
            SELECT d.RecetaDetalleID, d.InsumoID, a.Nombre AS Insumo, d.CantidadRequerida,
                   ISNULL(NULLIF(ISNULL(p.Presentacion, a.PresentacionCodigo), ''), 'Sin unidad') AS Unidad,
                   d.PorcentajeMermaEstandar, d.CentroTrabajoID, d.Orden
            FROM Produccion.RecetaBOM_Detalle d
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = d.InsumoID
            LEFT JOIN Catalogo.Presentacion p ON p.Codigo = a.PresentacionCodigo
            WHERE d.RecetaID = @RecetaId
            ORDER BY d.Orden";

        return await connection.QueryAsync<RecetaDetalleItem>(sql, new { RecetaId = recetaId });
    }

    // Valida que ningun insumo PT cause auto-referencia ni ciclo directo (A→B, B→A).
    // Se llama antes de abrir la transaccion para que el error sea limpio.
    private static async Task ValidarInsumosPTAsync(
        System.Data.IDbConnection connection,
        int? recetaBaseId,
        int productoTerminadoID,
        List<DetalleRecetaRequest> detalle)
    {
        var ptInsumos = detalle.Select(d => d.InsumoID).Where(id => id == productoTerminadoID).ToList();
        if (ptInsumos.Count > 0)
            throw new InvalidOperationException(
                "Un producto terminado no puede ser insumo de su propia receta (auto-referencia).");

        // Ciclo directo: si alguno de los PT-insumos tiene una receta activa
        // que usa el PT actual como insumo.
        var insumoIds = detalle.Select(d => d.InsumoID).Distinct().ToList();
        if (insumoIds.Count == 0) return;

        const string sqlCiclo = @"
            SELECT TOP 1 a.Nombre
            FROM Produccion.RecetaBOM r
            JOIN Produccion.RecetaBOM_Detalle bd ON bd.RecetaID = r.RecetaID
            JOIN Catalogo.Tarjetas a ON a.ArticuloID = r.ProductoTerminadoID
            WHERE r.Estado = 1
              AND (@RecetaBaseId IS NULL OR r.RecetaID <> @RecetaBaseId)
              AND r.ProductoTerminadoID IN @InsumoIds
              AND bd.InsumoID = @ProductoTerminadoID";

        var nombreCiclo = await connection.ExecuteScalarAsync<string?>(sqlCiclo, new
        {
            InsumoIds = insumoIds,
            ProductoTerminadoID = productoTerminadoID,
            RecetaBaseId = recetaBaseId
        });

        if (nombreCiclo is not null)
            throw new InvalidOperationException(
                $"Referencia circular: «{nombreCiclo}» ya usa este producto terminado como insumo.");
    }

    // No se borra fisicamente: las ordenes de produccion ya ejecutadas quedan
    // enlazadas a esta receta por RecetaID, asi que se desactiva (igual que
    // Bodegas, Articulos, Clientes, Proveedores en este mismo sistema) para no
    // romper ese historial.
    public async Task DesactivarAsync(int recetaId)
    {
        using var connection = _db.CreateConnection();

        var filas = await connection.ExecuteAsync(
            "UPDATE Produccion.RecetaBOM SET Estado = 0 WHERE RecetaID = @RecetaId",
            new { RecetaId = recetaId });

        if (filas == 0)
            throw new KeyNotFoundException($"No existe la receta {recetaId}.");
    }

    public async Task<ImportarRecetasResult> ImportarExcelAsync(Stream stream)
    {
        using var connection = _db.CreateConnection();

        // Pre-carga: nombre → ArticuloID (case-insensitive)
        var articulos = (await connection.QueryAsync<(string Nombre, int ArticuloID)>(
            "SELECT LTRIM(RTRIM(Nombre)) AS Nombre, ArticuloID FROM Catalogo.Tarjetas WHERE Estado = 1"))
            .GroupBy(a => a.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().ArticuloID, StringComparer.OrdinalIgnoreCase);

        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheet(1);

        // Agrupar filas: Producto Terminado + Receta son la clave de grupo
        // Formato: col1=PT col2=Nombre col3=Version col4=Rendimiento col5=Unidad col6=Estado col7=Insumo col8=Cantidad col9=%Merma
        var grupos = new Dictionary<string, (string PT, string Nombre, decimal Rendimiento, List<(string Insumo, decimal Cantidad, decimal Merma)> Lineas)>();

        string? ptActual = null, nombreActual = null;
        decimal rendimientoActual = 1;

        foreach (var row in ws.RowsUsed().Skip(1)) // skip header
        {
            var ptCell     = row.Cell(1).GetString().Trim();
            var nombreCell = row.Cell(2).GetString().Trim();
            var rendCell   = row.Cell(4).GetString().Trim();
            var insumoCell = row.Cell(7).GetString().Trim();
            var cantCell   = row.Cell(8).GetString().Trim();
            var mermaCell  = row.Cell(9).GetString().Trim();

            if (!string.IsNullOrWhiteSpace(ptCell))     ptActual = ptCell;
            if (!string.IsNullOrWhiteSpace(nombreCell)) nombreActual = nombreCell;
            if (!string.IsNullOrWhiteSpace(rendCell) && decimal.TryParse(rendCell, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var r))
                rendimientoActual = r;

            if (ptActual is null || nombreActual is null) continue;
            if (string.IsNullOrWhiteSpace(insumoCell))  continue; // fila sin insumo = sin líneas de detalle

            var clave = $"{ptActual}|||{nombreActual}";
            if (!grupos.ContainsKey(clave))
                grupos[clave] = (ptActual, nombreActual, rendimientoActual, new());

            decimal.TryParse(cantCell, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var cant);
            decimal.TryParse(mermaCell, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var merma);
            grupos[clave].Lineas.Add((insumoCell, cant, merma));
        }

        int creadas = 0, omitidas = 0;
        var errores = new List<string>();

        int orden = 1;
        foreach (var (_, g) in grupos)
        {
            if (!articulos.TryGetValue(g.PT, out var ptId))
            {
                errores.Add($"Producto terminado no encontrado: «{g.PT}»");
                omitidas++;
                continue;
            }

            var detalle = new List<DetalleRecetaRequest>();
            bool insumosFallidos = false;
            orden = 1;
            foreach (var (insumoNombre, cant, merma) in g.Lineas)
            {
                if (!articulos.TryGetValue(insumoNombre, out var insumoId))
                {
                    errores.Add($"Insumo no encontrado en «{g.Nombre}»: «{insumoNombre}»");
                    insumosFallidos = true;
                    break;
                }
                detalle.Add(new DetalleRecetaRequest(insumoId, cant, merma, null, orden++));
            }

            if (insumosFallidos) { omitidas++; continue; }

            try
            {
                await CrearAsync(new CrearRecetaRequest(ptId, g.Nombre, g.Rendimiento, detalle));
                creadas++;
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("ya tiene una receta activa"))
            {
                errores.Add($"«{g.PT}» ya tiene receta activa — omitida (usa Nueva Versión para actualizar).");
                omitidas++;
            }
            catch (Exception ex)
            {
                errores.Add($"Error creando «{g.Nombre}»: {ex.Message}");
                omitidas++;
            }
        }

        return new ImportarRecetasResult(creadas, omitidas, errores);
    }
}