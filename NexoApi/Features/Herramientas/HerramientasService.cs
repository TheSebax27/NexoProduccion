using ClosedXML.Excel;
using Whisper.net;
using NAudio.Wave;

namespace NexoApi.Features.Herramientas;

public class HerramientasService : IDisposable
{
    private readonly ILogger<HerramientasService> _log;
    private readonly string _modelPath;

    private WhisperFactory? _factory;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    public HerramientasService(ILogger<HerramientasService> log, IConfiguration config)
    {
        _log       = log;
        _modelPath = config["Whisper:ModelPath"]
                     ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "models", "ggml-tiny.bin");
    }

    // ─── Conversión CSV → Excel ───────────────────────────────────────────────

    public (string nombre, byte[] bytes) CsvToExcel(string csvText, string nombre, char delimitador = ',')
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Hoja1");

        var lineas = csvText.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (int r = 0; r < lineas.Length; r++)
        {
            var cols = lineas[r].TrimEnd('\r').Split(delimitador);
            for (int c = 0; c < cols.Length; c++)
                ws.Cell(r + 1, c + 1).Value = cols[c].Trim('"');

            if (r == 0)
            {
                var headerRow = ws.Range(1, 1, 1, cols.Length);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F0FE");
            }
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ($"{nombre}.xlsx", ms.ToArray());
    }

    // ─── Conversión Excel → CSV ───────────────────────────────────────────────

    public (string nombre, string csv) ExcelToCsv(Stream excelStream, string nombre)
    {
        using var wb = new XLWorkbook(excelStream);
        var ws = wb.Worksheets.First();

        var sb = new System.Text.StringBuilder();
        foreach (var row in ws.RowsUsed())
        {
            var cells = row.CellsUsed().Select(c =>
            {
                var val = c.Value.ToString() ?? "";
                return val.Contains(',') || val.Contains('"') || val.Contains('\n')
                    ? $"\"{val.Replace("\"", "\"\"")}\"" : val;
            });
            sb.AppendLine(string.Join(",", cells));
        }
        return ($"{nombre}.csv", sb.ToString());
    }

    // ─── Transcripción de audio con Whisper ───────────────────────────────────

    public async Task<TranscripcionResultado> TranscribirAsync(byte[] audioBytes, string formato, string idioma)
    {
        if (!File.Exists(_modelPath))
            return new TranscripcionResultado("", false,
                $"Modelo Whisper no encontrado en: {_modelPath}. " +
                "Contacta al administrador del sistema.");

        await EnsureFactoryAsync();

        // Convertir audio a 16kHz mono PCM WAV (formato requerido por Whisper)
        using var wavStream = ConvertirAWav16k(audioBytes, formato);

        using var processor = _factory!.CreateBuilder()
            .WithLanguage(idioma == "auto" ? "auto" : idioma)
            .Build();

        var sb = new System.Text.StringBuilder();
        await foreach (var seg in processor.ProcessAsync(wavStream))
            sb.Append(seg.Text);

        return new TranscripcionResultado(sb.ToString().Trim(), true, null);
    }

    private async Task EnsureFactoryAsync()
    {
        if (_factory is not null) return;
        await _initLock.WaitAsync();
        try
        {
            _factory ??= WhisperFactory.FromPath(_modelPath);
        }
        finally { _initLock.Release(); }
    }

    private static MemoryStream ConvertirAWav16k(byte[] audioBytes, string formato)
    {
        using var inputMs  = new MemoryStream(audioBytes);
        IWaveProvider source;

        source = formato.ToLower() switch
        {
            "mp3" => new Mp3FileReader(inputMs),
            _     => new WaveFileReader(inputMs)
        };

        var targetFormat = new WaveFormat(16000, 16, 1);
        using var resampler = new MediaFoundationResampler(source, targetFormat);
        resampler.ResamplerQuality = 60;

        var outMs = new MemoryStream();
        WaveFileWriter.WriteWavFileToStream(outMs, resampler);
        outMs.Position = 0;
        return outMs;
    }

    public void Dispose()
    {
        _factory?.Dispose();
        _initLock.Dispose();
    }
}

public record TranscripcionResultado(string Texto, bool ModeloListo, string? Mensaje);
