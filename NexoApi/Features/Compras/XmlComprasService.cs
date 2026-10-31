using System.IO.Compression;
using System.Xml.Linq;
using Dapper;
using NexoApi.Common.Data;
using NexoApi.Features.Compras.Dtos;

namespace NexoApi.Features.Compras;

public interface IXmlComprasService
{
    Task<OrdenCompraXmlDraft> ParsearXmlAsync(Stream fileStream, string fileName);
}

public class XmlComprasService : IXmlComprasService
{
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    private readonly IDbConnectionFactory _db;

    public XmlComprasService(IDbConnectionFactory db) => _db = db;

    public async Task<OrdenCompraXmlDraft> ParsearXmlAsync(Stream fileStream, string fileName)
    {
        Stream xmlStream;
        if (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var zip = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: false);
            var entry = zip.Entries.FirstOrDefault(e =>
                e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("El ZIP no contiene ningún archivo .xml.");
            var ms = new MemoryStream();
            await using (var es = entry.Open()) await es.CopyToAsync(ms);
            ms.Position = 0;
            xmlStream = ms;
        }
        else
        {
            xmlStream = fileStream;
        }

        var doc  = await XDocument.LoadAsync(xmlStream, LoadOptions.None, CancellationToken.None);
        var root = doc.Root ?? throw new InvalidOperationException("XML vacío o inválido.");

        // DIAN AttachedDocument: el XML real está en cbc:Description del primer nodo
        var attached = root.Descendants(Cbc + "Description").FirstOrDefault()?.Value;
        XElement invoice;
        if (!string.IsNullOrWhiteSpace(attached))
        {
            try   { invoice = XDocument.Parse(attached).Root!; }
            catch { invoice = root; }
        }
        else
        {
            invoice = root;
        }

        // ── Encabezado ──────────────────────────────────────────────────────
        var numFactura = invoice.Element(Cbc + "ID")?.Value ?? "";
        var cufe       = invoice.Element(Cbc + "UUID")?.Value ?? "";
        var fechaStr   = invoice.Element(Cbc + "IssueDate")?.Value ?? "";
        var fecha      = DateTime.TryParse(fechaStr, out var dt) ? dt : DateTime.Today;

        var supplier  = invoice.Element(Cac + "AccountingSupplierParty");
        var nombreProv = supplier?.Descendants(Cbc + "RegistrationName").FirstOrDefault()?.Value ?? "";
        var nitProv    = supplier?.Descendants(Cbc + "CompanyID").FirstOrDefault()?.Value ?? "";

        // ── Líneas ──────────────────────────────────────────────────────────
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        var rawLines = invoice.Elements(Cac + "InvoiceLine")
            .Select(line =>
            {
                var cantidad   = ParseDec(line.Element(Cbc + "InvoicedQuantity")?.Value, inv);
                var totalLinea = ParseDec(line.Element(Cbc + "LineExtensionAmount")?.Value, inv);
                var precio     = ParseDec(line.Element(Cac + "Price")?.Element(Cbc + "PriceAmount")?.Value, inv);

                var codigo = line.Element(Cac + "Item")?
                    .Element(Cac + "StandardItemIdentification")?
                    .Elements().FirstOrDefault()?.Value ?? "";
                var nombre = line.Element(Cac + "Item")?
                    .Element(Cbc + "Description")?.Value ?? "";

                decimal ivaPorc = 0, valIva = 0, valIco = 0;
                foreach (var taxTotal in line.Elements(Cac + "TaxTotal"))
                {
                    foreach (var sub in taxTotal.Elements(Cac + "TaxSubtotal"))
                    {
                        var schemeId = sub.Descendants(Cbc + "ID").FirstOrDefault()?.Value ?? "01";
                        var monto    = ParseDec(sub.Element(Cbc + "TaxAmount")?.Value, inv);
                        var porc     = ParseDec(sub.Descendants(Cbc + "Percent").FirstOrDefault()?.Value, inv);
                        if (schemeId == "01") { valIva  = monto; ivaPorc = porc; }
                        else                  { valIco  += monto; }
                    }
                }

                return new
                {
                    Codigo = codigo, Nombre = nombre,
                    Cantidad = cantidad, Precio = precio,
                    IvaPorc = ivaPorc, ValIva = valIva, ValIco = valIco,
                    TotalLinea = totalLinea
                };
            })
            .ToList();

        // ── Resolver contra Catalogo.Tarjetas (Referencia OR Barras) ────────
        var codigos = rawLines
            .Where(l => !string.IsNullOrWhiteSpace(l.Codigo))
            .Select(l => l.Codigo)
            .Distinct()
            .ToList();

        var mapa = new Dictionary<string, TarjetaRow>(StringComparer.OrdinalIgnoreCase);

        if (codigos.Count > 0)
        {
            using var conn = _db.CreateConnection();
            var rows = await conn.QueryAsync<TarjetaRow>(
                @"SELECT Referencia, ArticuloID, Nombre, Costo
                  FROM Catalogo.Tarjetas
                  WHERE Referencia IN @Codigos",
                new { Codigos = codigos });

            foreach (var r in rows)
            {
                if (!mapa.ContainsKey(r.Referencia)) mapa[r.Referencia] = r;
            }
        }

        var resueltas   = new List<XmlLineaDraft>();
        var sinResolver = new List<XmlLineaDraft>();

        foreach (var l in rawLines)
        {
            if (mapa.TryGetValue(l.Codigo, out var art))
                resueltas.Add(new XmlLineaDraft(
                    l.Codigo, l.Nombre, l.Cantidad, l.Precio, l.IvaPorc,
                    l.ValIva, l.ValIco, l.TotalLinea,
                    art.ArticuloID, art.Nombre, art.Costo));
            else
                sinResolver.Add(new XmlLineaDraft(
                    l.Codigo, l.Nombre, l.Cantidad, l.Precio, l.IvaPorc,
                    l.ValIva, l.ValIco, l.TotalLinea, null, null, null));
        }

        var subtotal = rawLines.Sum(l => l.TotalLinea);
        var totalIva = rawLines.Sum(l => l.ValIva);
        var totalIco = rawLines.Sum(l => l.ValIco);
        var total    = subtotal + totalIva + totalIco;

        return new OrdenCompraXmlDraft(
            nombreProv, nitProv, numFactura, cufe, fecha,
            subtotal, totalIva, totalIco, total,
            resueltas, sinResolver);
    }

    private static decimal ParseDec(string? s, System.Globalization.CultureInfo inv)
        => decimal.TryParse(s, System.Globalization.NumberStyles.Any, inv, out var v) ? v : 0m;

    private record TarjetaRow(string Referencia, int ArticuloID, string Nombre, decimal? Costo);
}
