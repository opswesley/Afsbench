using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Benchmarks: a ficha e os desenhos das peças.</summary>
public sealed partial class BenchmarksViewModel
{
    // ---- Ficha e desenhos ----

    /// <summary>Relê o inventário, o layout e as unidades para a ficha e os desenhos das 4 peças.</summary>
    public void RefreshParts()
    {
        if (Parts is null)
            return; // página de mentira dos testes do Shell
        HardwareInventory? inv = null;
        MachineLayout? layout = null;
        IReadOnlyList<DriveCard> cards = [];
        try
        {
            inv = Inventory?.Invoke();
            layout = Layout?.Invoke();
            cards = DriveCards?.Invoke() ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { }
        var noReading = Units.NoReading;
        GuardLimits lim;
        try { lim = limits(); }
        catch (InvalidOperationException) { lim = new GuardLimits(ThermalLimits.CpuFallbackC, ThermalLimits.GpuDefaultC); }

        string Best(BenchmarkDefinition d)
        {
            var best = history.Where(h => h.TestId == d.Id && h.Score is not null)
                .Select(h => h.Score!.Value).DefaultIfEmpty(double.NaN);
            var v = d.LowerIsBetter ? best.Min() : best.Max();
            return double.IsFinite(v) ? $"{Score(d.Id, v)} {d.Unit}" : "ainda não rodou";
        }

        // Processador
        var cpu = inv?.Cpus.FirstOrDefault();
        var cpuPart = Parts[0];
        CpuSpec = PartArtSpec.Cpu(cpu?.Name);
        CpuDetail = cpu is null ? null : string.Join(", ", new[] { Ghz(cpu.BaseClockMhz), MachineArtSpec.Socket(cpu) }.Where(s => s is not null));
        cpuPart.Model = cpu is null ? noReading : HomeSummary.CpuTitle(cpu.Name);
        cpuPart.Spec = cpu is null ? [] :
        [
            new("Núcleos", cpu.Cores > 0 ? $"{cpu.Cores} núcleos, {cpu.Threads} threads" : noReading),
            new("Clock", cpu.BaseClockMhz is null ? noReading
                : Ghz(cpu.BaseClockMhz) + (cpu.MaxClockMhz is { } max && max > cpu.BaseClockMhz ? $" (até {Ghz(max)})" : "")),
            new("Soquete", MachineArtSpec.Socket(cpu) ?? noReading),
            new("Limite de temperatura", $"{lim.CpuC.ToString("0", PtBr)} °C"),
            new("Melhor nota", Best(BenchmarkCatalog.CpuMulti)),
        ];

        // Memória
        var mem = inv?.Memory ?? [];
        var ramPart = Parts[1];
        var labels = PartsSheet.RamLabels(inv);
        RamSpec = new(labels.Count > 0 ? labels : [""], layout?.IsLaptop ?? false);
        if (mem.Count == 0)
        {
            ramPart.Model = noReading;
            ramPart.Spec = [];
        }
        else
        {
            var type = mem.Select(m => m.Type).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            var running = mem.Select(m => m.ConfiguredSpeedMts).Where(s => s is > 0).DefaultIfEmpty(null).Min();
            ramPart.Model = $"{Units.FormatBytes(mem.Sum(m => m.CapacityBytes))} {type}".Trim() + (running is { } rr ? $" a {rr}" : "");
            var slots = mem.Select(m => HomeSummary.ShortSlot(m.Slot)).Where(s => s.Length > 0).ToList();
            var sameSize = mem.Select(m => m.CapacityBytes).Distinct().Count() == 1;
            var sticks = (sameSize ? $"{mem.Count} de {Units.FormatBytes(mem[0].CapacityBytes)}" : $"{mem.Count}")
                         + (slots.Count > 0 ? $" ({string.Join(", ", slots)})" : "");
            var accepts = mem.Select(m => m.SpeedMts).Where(s => s is > 0 && s > running).Distinct().Order().Select(s => s!.Value.ToString(PtBr)).ToList();
            var speed = running is { } r2 ? $"{r2} MT/s" + (accepts.Count > 0 ? $" ({(mem.Count > 1 ? "aceitam" : "aceita")} {Join(accepts)})" : "") : noReading;
            var empty = HomeSummary.Slots(mem, layout?.MemorySlots).Where(s => !s.Used).Select(s => s.Label).ToList();
            var spec = new List<SpecRow> { new("Pentes", sticks), new("Velocidade", speed) };
            if (empty.Count > 0)
                spec.Add(new(empty.Count == 1 ? "Slot vazio" : "Slots vazios", string.Join(", ", empty)));
            spec.Add(new("Melhor banda", Best(BenchmarkCatalog.RamBandwidth)));
            ramPart.Spec = spec;
        }

        // Placa de vídeo
        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        var gpuPart = Parts[2];
        GpuSpec = PartArtSpec.Gpu(gpu?.Name, gpu?.VramBytes);
        if (gpu is null)
        {
            gpuPart.Model = noReading;
            gpuPart.Spec = [];
        }
        else
        {
            var integrated = GpuSpec.Integrated;
            gpuPart.Model = FpsEstimator.ShortGpuName(gpu.Name) + (integrated || gpu.VramBytes is null ? "" : $", {Units.FormatBytes(gpu.VramBytes)}");
            gpuPart.Spec =
            [
                new("Memória", integrated ? "da RAM (integrada)" : Units.FormatBytes(gpu.VramBytes)),
                new("Ligação", layout?.Gpu?.Current is { } now ? $"PCIe x{now}" : noReading),
                new("Driver", HomeSummary.DriverText(gpu.Name, gpu.DriverVersion, null)),
                new("Limite de temperatura", $"{lim.GpuC.ToString("0", PtBr)} °C"),
                new("Melhor nota", Best(BenchmarkCatalog.GpuScene)),
            ];
        }

        // Disco
        var diskPart = Parts[3];
        var disks = inv?.Disks ?? [];
        DiskSpec = disks.Count == 0 ? new(false, true, false) : new(
            disks.Any(d => d.MediaType is "HDD" || (d.MediaType is null && d.BusType == "USB")),
            disks.Any(d => d.MediaType == "SSD" && d.BusType != "NVMe"),
            disks.Any(d => d.BusType == "NVMe"));
        DiskInfo? Physical(DriveCard c) => disks.FirstOrDefault(d => d.Model.Equals(c.Disk, StringComparison.OrdinalIgnoreCase));
        string Media(DriveCard c) => Physical(c) switch
        {
            { BusType: "NVMe" } => "NVMe",
            { MediaType: "SSD" } => "SSD",
            { MediaType: "HDD" } => "HD",
            { BusType: "USB" } => "HD",
            _ => c.Kind,
        } + (c.Removable ? " externo" : "");
        diskPart.Model = cards.Count == 0 ? noReading : string.Join(", ", cards.Take(4).Select(c => $"{c.Letter} {Media(c)}"));
        var rows = cards.Take(4).Select(c => new SpecRow(c.Letter,
            string.Join(", ", new[] { $"{Media(c)} {c.Disk}".Trim(), c.Total > 0 ? DriveCard.Fmt(c.Total) : null }.Where(s => !string.IsNullOrWhiteSpace(s))))).ToList();
        rows.Add(new("Testando agora", SelectedDrive is { } sd ? $"{sd.Letter}, arquivo de {DiskSize.Label}" : "nenhuma unidade com espaço"));
        diskPart.Spec = rows;
        var ssd = cards.Select(c => (Card: c, Disk: Physical(c))).FirstOrDefault(x => x.Disk?.MediaType == "SSD");
        SsdBrand = ssd.Disk is { } sdisk ? sdisk.Model.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() : null;
        SsdDetail = ssd.Disk is { } sdisk2 ? $"SSD {Units.FormatBytes(sdisk2.SizeBytes)}, {sdisk2.BusType ?? "SATA"}" : null;
        SsdCaption = ssd.Card is { } scard ? $"{scard.Letter} {(scard.Letter.StartsWith('C') ? "sistema" : scard.Label)}".Trim() : null;
        var hd = cards.Select(c => (Card: c, Disk: Physical(c))).LastOrDefault(x => x.Disk?.MediaType == "HDD");
        HddCaption = hd.Card is { } hcard && hd.Disk is { } hdisk
            ? $"{hcard.Letter} HD {Units.FormatBytes(hdisk.SizeBytes)}" : null;
    }

    private static string? Ghz(int? mhz) => mhz is { } m && m > 0 ? $"{(m / 1000.0).ToString("0.0#", PtBr)} GHz" : null;

    private static string Join(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " e " + items[^1];
}
