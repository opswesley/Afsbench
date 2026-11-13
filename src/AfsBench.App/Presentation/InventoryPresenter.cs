using System.Globalization;
using AfsBench.Core.Formatting;
using AfsBench.Core.Hardware;

namespace AfsBench.App.Presentation;

public sealed record InfoRow(string Label, string Value);
public sealed record InfoCard(string Title, IReadOnlyList<InfoRow> Rows);
public sealed record InfoSection(string Title, IReadOnlyList<InfoCard> Cards);

/// <summary>Transforma o inventário em seções de texto prontas para a tela (pt-BR, "sem leitura").</summary>
public static class InventoryPresenter
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<InfoSection> Build(HardwareInventory inv) =>
    [
        new("Sistema", [new(inv.Os.Name,
        [
            Row("Versão", inv.Os.Version),
            Row("Build", inv.Os.Build),
            Row("Arquitetura", inv.Os.Architecture),
        ])]),
        new("Placa-mãe", [new(inv.Board.Model ?? "Placa-mãe",
        [
            Row("Fabricante", inv.Board.Manufacturer),
            Row("Modelo", inv.Board.Model),
            Row("BIOS", inv.Board.BiosVendor),
            Row("Versão da BIOS", inv.Board.BiosVersion),
            Row("Data da BIOS", Date(inv.Board.BiosDate)),
        ])]),
        new("Processador", inv.Cpus.Select(c => new InfoCard(c.Name,
        [
            Row("Fabricante", c.Manufacturer),
            Row("Núcleos / threads", $"{c.Cores} / {c.Threads}"),
            Row("Clock base", Units.Format(c.BaseClockMhz, "MHz")),
            Row("Cache L2", Kb(c.L2CacheKb)),
            Row("Cache L3", Kb(c.L3CacheKb)),
            Row("Soquete", c.Socket),
            Row("Instruções", c.InstructionSets.Count > 0 ? string.Join(", ", c.InstructionSets) : null),
        ])).ToList()),
        new("Memória", inv.Memory.Select(m => new InfoCard(m.Slot ?? "Pente",
        [
            Row("Capacidade", Units.FormatBytes(m.CapacityBytes)),
            Row("Tipo", m.Type),
            Row("Velocidade", Units.Format(m.SpeedMts, "MT/s")),
            Row("Velocidade em uso", Units.Format(m.ConfiguredSpeedMts, "MT/s")),
            Row("Fabricante", m.Manufacturer ?? (MemoryBrands.FromPartNumber(m.PartNumber) is { } brand ? $"{brand} (pelo modelo)" : null)),
            Row("Modelo", m.PartNumber),
        ])).ToList()),
        new("Armazenamento", inv.Disks.Select(d => new InfoCard(d.Model,
        [
            Row("Capacidade", Units.FormatBytes(d.SizeBytes)),
            Row("Tipo", d.MediaType ?? (d.BusType == "USB" ? "Externo (USB)" : null)),
            Row("Interface", d.BusType),
            Row("Situação", Situation(d)),
            Row("Vida", Units.Format(d.LifePercent ?? (100 - d.WearPercent), "%")),
            Row("Temperatura", Units.Format(d.TemperatureC, "°C")),
            Row("Horas ligado", d.PowerOnHours?.ToString("N0", PtBr)),
            Row("Total gravado", d.DataWrittenGb is { } gb ? gb.ToString("N0", PtBr) + " GB" : null),
        ])).ToList()),
        new("Placa de vídeo", inv.Gpus.Select(g => new InfoCard(g.Name,
        [
            Row("VRAM", Units.FormatBytes(g.VramBytes)),
            Row("Driver", g.DriverVersion),
            Row("Data do driver", Date(g.DriverDate)),
        ])).ToList()),
        new("Monitores", inv.Monitors.Select(m => new InfoCard(
            string.Join(' ', new[] { m.Manufacturer, m.Model }.Where(s => s is not null)) is { Length: > 0 } name ? name : "Monitor",
        [
            Row("Resolução", $"{m.Width} × {m.Height}"),
            Row("Taxa de atualização", m.MaxRefreshHz > m.CurrentRefreshHz
                ? $"{m.CurrentRefreshHz} Hz (aceita até {m.MaxRefreshHz} Hz)"
                : $"{m.CurrentRefreshHz} Hz"),
            Row("Ligado em", m.AdapterName),
        ])).ToList()),
    ];

    private static InfoRow Row(string label, string? value) =>
        new(label, string.IsNullOrWhiteSpace(value) ? Units.NoReading : value);

    private static string? Situation(DiskInfo disk)
    {
        var health = DiskHealth.Evaluate(disk);
        return health.Reason is null ? health.Status : $"{health.Status} — {health.Reason}";
    }

    private static string? Date(DateOnly? d) => d?.ToString("dd/MM/yyyy", PtBr);

    private static string? Kb(int? kb) => kb is { } v ? Units.FormatBytes(v * 1024L) : null;
}
