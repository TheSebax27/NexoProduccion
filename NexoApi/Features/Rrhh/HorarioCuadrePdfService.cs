using NexoApi.Features.Rrhh.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NexoApi.Features.Rrhh;

public class HorarioCuadrePdfService
{
    private const string Accent   = "#7C5CFF";
    private const string AccentBg = "#F4F1FF";
    private const string Texto    = "#1A1A2E";
    private const string Muted    = "#64748B";
    private const string Border   = "#E2E8F0";
    private const string Verde    = "#10B981";
    private const string Naranja  = "#F59E0B";
    private const string Rojo     = "#EF4444";
    private const string Blanco   = "#FFFFFF";
    private const string Libre    = "#F1F5F9";

    public byte[] Generar(HorarioGeneradoDetalle detalle)
    {
        var cab  = detalle.Cabecera;
        var dias = detalle.Dias;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(t => t.FontFamily("Arial").FontSize(8).FontColor(Texto));

                page.Header().Column(hdr =>
                {
                    hdr.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Horario de Trabajo").FontSize(14).Bold().FontColor(Accent);
                            c.Item().Text(cab.Nombre).FontSize(10).Bold();
                            if (!string.IsNullOrEmpty(cab.EmpleadoNombre))
                                c.Item().Text($"Empleado: {cab.EmpleadoNombre}").FontSize(8).FontColor(Muted);
                        });
                        row.ConstantItem(200).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Modo: {cab.Modo}").FontSize(8).FontColor(Muted);
                            c.Item().Text($"Desde: {cab.FechaDesde:dd/MM/yyyy}").FontSize(8).FontColor(Muted);
                            if (cab.FechaHasta.HasValue)
                                c.Item().Text($"Hasta: {cab.FechaHasta:dd/MM/yyyy}").FontSize(8).FontColor(Muted);
                            c.Item().Text($"Estado: {cab.Estado}").FontSize(8).Bold().FontColor(Accent);
                        });
                    });
                    hdr.Item().PaddingTop(4).Row(stats =>
                    {
                        EstadoBadge(stats, "Total días",   cab.TotalDias.ToString(), Accent);
                        EstadoBadge(stats, "Días libres",  cab.DiasLibres.ToString(), Muted);
                        EstadoBadge(stats, "Días trabajo", (cab.TotalDias - cab.DiasLibres).ToString(), Verde);
                        EstadoBadge(stats, "Horas totales", $"{cab.HorasTotales:N1} h", Naranja);
                    });
                    hdr.Item().PaddingTop(6).Height(1.5f).Background(Accent);
                });

                page.Content().PaddingTop(8).Column(body =>
                {
                    // Group days by month
                    var meses = dias.GroupBy(d => new { d.Fecha.Year, d.Fecha.Month })
                        .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month);

                    foreach (var mes in meses)
                    {
                        var nombreMes = new System.Globalization.CultureInfo("es-CO")
                            .DateTimeFormat.GetMonthName(mes.Key.Month);
                        body.Item().PaddingTop(8).Text($"{char.ToUpper(nombreMes[0])}{nombreMes[1..]} {mes.Key.Year}")
                            .FontSize(9).Bold().FontColor(Accent);
                        body.Item().PaddingTop(2).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(28);   // Día
                                cols.ConstantColumn(55);   // Nombre día
                                cols.ConstantColumn(45);   // Entrada
                                cols.ConstantColumn(45);   // Salida
                                cols.ConstantColumn(40);   // Horas
                                cols.RelativeColumn();     // Nota
                            });

                            table.Header(h =>
                            {
                                IContainer Ch(IContainer c) =>
                                    c.Background(Accent).Padding(4).AlignCenter();
                                IContainer ChL(IContainer c) =>
                                    c.Background(Accent).Padding(4);

                                h.Cell().Element(Ch).Text("Día").FontSize(7).Bold().FontColor(Blanco);
                                h.Cell().Element(ChL).Text("Jornada").FontSize(7).Bold().FontColor(Blanco);
                                h.Cell().Element(Ch).Text("Entrada").FontSize(7).Bold().FontColor(Blanco);
                                h.Cell().Element(Ch).Text("Salida").FontSize(7).Bold().FontColor(Blanco);
                                h.Cell().Element(Ch).Text("Horas").FontSize(7).Bold().FontColor(Blanco);
                                h.Cell().Element(ChL).Text("Nota").FontSize(7).Bold().FontColor(Blanco);
                            });

                            foreach (var d in mes.OrderBy(x => x.Fecha))
                            {
                                string bg = d.EsLibre ? Libre
                                    : d.EsExtra ? "#FFFBEB"
                                    : d.Fecha.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "#EFF6FF"
                                    : Blanco;
                                string textColor = d.EsLibre ? Muted : Texto;

                                IContainer Cd(IContainer c) => c.Background(bg)
                                    .BorderBottom(0.3f).BorderColor(Border)
                                    .PaddingVertical(3).PaddingHorizontal(4);

                                table.Cell().Element(Cd).Text($"{d.Fecha.Day:00}").FontSize(8).FontColor(textColor);
                                table.Cell().Element(c => Cd(c)).Text(d.NombreDia).FontSize(8).FontColor(textColor);
                                table.Cell().Element(c => Cd(c).AlignCenter()).Text(d.HoraEntrada ?? (d.EsLibre ? "Libre" : "—")).FontSize(8).FontColor(textColor);
                                table.Cell().Element(c => Cd(c).AlignCenter()).Text(d.HoraSalida ?? "—").FontSize(8).FontColor(textColor);
                                table.Cell().Element(c => Cd(c).AlignCenter())
                                    .Text(d.HorasTrabajadas > 0 ? $"{d.HorasTrabajadas:N1}" : "—")
                                    .FontSize(8).FontColor(textColor);
                                table.Cell().Element(Cd).Text(d.Nota).FontSize(7).Italic().FontColor(
                                    d.Nota.StartsWith("⚠") ? Naranja : Muted);
                            }
                        });
                    }
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().Height(0.5f).Background(Border);
                    footer.Item().PaddingTop(4).Row(r =>
                    {
                        r.RelativeItem()
                         .Text($"Generado por NEXO ERP · {NexoApi.Common.ColombiaClock.Now:dd/MM/yyyy HH:mm}")
                         .FontSize(7).FontColor(Muted);
                        r.AutoItem().Text(t =>
                        {
                            t.Span("Página ").FontSize(7).FontColor(Muted);
                            t.CurrentPageNumber().FontSize(7).FontColor(Muted);
                            t.Span(" de ").FontSize(7).FontColor(Muted);
                            t.TotalPages().FontSize(7).FontColor(Muted);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void EstadoBadge(RowDescriptor row, string label, string valor, string color)
    {
        row.AutoItem().PaddingRight(16).Column(c =>
        {
            c.Item().Text(label).FontSize(7).FontColor(Muted);
            c.Item().Text(valor).FontSize(11).Bold().FontColor(color);
        });
    }
}
