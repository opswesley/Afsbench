using System.Globalization;
using System.Text;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;

namespace AfsBench.App.Presentation;

/// <summary>Uma linha da ficha. Hot pinta o valor de laranja (algo que vale olhar).</summary>
public sealed record PartRow(string Key, string Value, bool Hot = false);

/// <summary>
/// Uma parte da ficha ("Básico", "Velocidade", "B1"...). Used (0 a 1) liga a régua de usado da unidade de disco;
/// Full pinta a régua de laranja e mostra o aviso de quase cheia.
/// </summary>
public sealed record PartSection(string Title, IReadOnlyList<PartRow> Rows, double? Used = null, bool Full = false)
{
    public bool HasBar => Used is not null;
    public const string FullWarning = "Quase cheia: o Windows e os jogos ficam lentos com menos de 10% livre.";
    public string Warning => FullWarning;
}

/// <summary>O cartão de uma peça na aba Peças: nome, modelo e a ficha em partes.</summary>
public sealed record PartCard(string Name, string Model, IReadOnlyList<PartSection> Sections);

/// <summary>
/// Monta as fichas da aba Peças (processador, rede, placa de vídeo, sistema, memória, monitores, discos e placa-mãe)
/// pelo inventário, pelo layout da máquina e pelas unidades. O que não veio fica "sem leitura"; o que está na lista
/// de <see cref="PartWarnings.HotValues"/> vai marcado para ficar laranja.
/// </summary>
public static class PartsSheet
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static string NoReading => Units.NoReading;

    public static PartCard Cpu(HardwareInventory? inv)
    {
        var cpu = inv?.Cpus.FirstOrDefault();
        if (cpu is null)
            return new("Processador", NoReading, []);
        return new("Processador", CpuModel(cpu.Name),
        [
            new("Básico",
            [
                new("Modelo", HomeSummary.CpuTitle(cpu.Name)),
                new("Fabricante", Vendor(cpu)),
                new("Núcleos e threads", cpu.Cores > 0 ? $"{cpu.Cores} núcleos, {cpu.Threads} threads" : NoReading),
                new("Soquete", MachineArtSpec.Socket(cpu) ?? NoReading),
            ]),
            new("Velocidade",
            [
                new("Clock base", Ghz(cpu.BaseClockMhz)),
                new("Turbo máximo", cpu.MaxClockMhz is { } max && max > (cpu.BaseClockMhz ?? 0) ? Ghz(max) : NoReading),
                new("Cache L2", Kb(cpu.L2CacheKb)),
                new("Cache L3", Kb(cpu.L3CacheKb)),
            ]),
            new("Recursos",
            [
                new("Instruções", cpu.InstructionSets.Count > 0 ? string.Join(", ", cpu.InstructionSets) : NoReading),
                new("Processadores", inv!.Cpus.Count == 1 ? "1" : $"{inv.Cpus.Count} (placa com mais de um soquete)"),
            ]),
        ]);
    }

    public static PartCard Network(MachineLayout? layout)
    {
        var net = layout?.Network;
        var model = net?.Name is { Length: > 0 } n ? n : NoReading;
        var link = net is null ? NoReading : $"{(net.Wired ? "cabo" : "Wi-Fi")}, {HomeSummary.LinkSpeed(net.SpeedBps)}";
        return new("Rede", net is null ? NoReading : $"{model}, {(net.Wired ? "cabo" : "Wi-Fi")}",
        [
            new("Placa de rede",
            [
                new("Modelo", model),
                new("Ligação", link),
            ]),
        ]);
    }

    public static PartCard Gpu(HardwareInventory? inv, MachineLayout? layout, IReadOnlyCollection<string> hot)
    {
        var gpu = MachineArtSpec.Dedicated(inv) ?? inv?.Gpus.FirstOrDefault();
        if (gpu is null)
            return new("Placa de vídeo", NoReading, []);
        var integrated = PartArtSpec.Gpu(gpu.Name, gpu.VramBytes).Integrated;
        var sections = new List<PartSection>
        {
            new("Básico",
            [
                new("Modelo", FpsEstimator.ShortGpuName(gpu.Name)),
                new("Tipo", integrated ? "integrada, usa a RAM" : "dedicada"),
                new("Memória", integrated ? "da RAM" : Units.FormatBytes(gpu.VramBytes)),
            ]),
        };
        if (!integrated)
        {
            var link = layout?.Gpu;
            sections.Add(new("Ligação",
            [
                new("Funcionando em", link?.Current is { } now ? $"PCIe x{now}" : NoReading, hot.Contains(PartWarnings.GpuPcie)),
                new("A placa aceita", link?.Max is { } max ? $"PCIe x{max}" : NoReading),
            ]));
        }
        sections.Add(new("Driver",
        [
            new("Versão", HomeSummary.DriverText(gpu.Name, gpu.DriverVersion, null)),
            new("Data", gpu.DriverDate?.ToString("dd/MM/yyyy", PtBr) ?? NoReading),
        ]));
        var others = inv!.Gpus.Where(g => g != gpu).ToList();
        if (others.Count > 0)
            sections.Add(new(others.Count == 1 ? "Outra placa" : "Outras placas", [.. others.Select(g => new PartRow(
                FpsEstimator.ShortGpuName(g.Name), PartArtSpec.Gpu(g.Name, g.VramBytes).Integrated ? "integrada" : Units.FormatBytes(g.VramBytes)))]));
        return new("Placa de vídeo", gpu.Name, sections);
    }

    public static PartCard System(HardwareInventory? inv, MachineLayout? layout, DateTime nowLocal, TimeZoneInfo zone)
    {
        var os = inv?.Os;
        var name = os is null ? NoReading : os.Name.Replace("Microsoft ", "", StringComparison.Ordinal).Trim();
        return new("Sistema", name,
        [
            new("Windows",
            [
                new("Edição", name),
                new("Versão", os?.Version is { Length: > 0 } v ? v : NoReading),
                new("Compilação", os?.Build is { Length: > 0 } b ? b : NoReading),
                new("Arquitetura", os?.Architecture is { Length: > 0 } a ? a : NoReading),
                new("Instalado em", layout?.InstalledAt is { } i ? Local(i, zone).ToString("dd/MM/yyyy", PtBr) : NoReading),
                new("Ligado desde", layout?.BootAt is { } boot ? HomeSummary.BootText(Local(boot, zone), nowLocal) : NoReading),
            ]),
            new("Segurança",
            [
                new("TPM", layout?.Tpm is { Length: > 0 } tpm ? tpm : NoReading),
                new("Secure Boot", layout?.SecureBoot switch { true => "ligado", false => "desligado", null => NoReading }),
                new("Modo da BIOS", layout?.Uefi switch { true => "UEFI", false => "Legado (BIOS antiga)", null => NoReading }),
            ]),
        ]);
    }

    public static PartCard Memory(HardwareInventory? inv, MachineLayout? layout, IReadOnlyCollection<string> hot)
    {
        var modules = inv?.Memory ?? [];
        if (modules.Count == 0)
            return new("Memória RAM", NoReading, []);
        var total = modules.Sum(m => m.CapacityBytes);
        var type = modules.Select(m => m.Type).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        var running = modules.Select(m => m.ConfiguredSpeedMts).Where(s => s is > 0).Min();
        var slots = HomeSummary.Slots(modules, layout?.MemorySlots);
        var empty = slots.Where(s => !s.Used).Select(s => s.Label).ToList();
        var sameSize = modules.Select(m => m.CapacityBytes).Distinct().Count() == 1;
        var resumo = new List<PartRow>
        {
            new("Total", Units.FormatBytes(total)),
            new("Velocidade em uso", running is { } r ? $"{r} MT/s" : NoReading),
            new("Pentes", sameSize ? $"{modules.Count} de {Units.FormatBytes(modules[0].CapacityBytes)}" : $"{modules.Count}"),
        };
        if (layout?.MemorySlots is { } count)
            resumo.Add(new("Slots", $"{count} ({modules.Count} em uso)"));
        if (empty.Count > 0)
            resumo.Add(new(empty.Count == 1 ? "Slot vazio" : "Slots vazios", string.Join(", ", empty)));

        var sections = new List<PartSection> { new("Resumo", resumo) };
        var ramHot = hot.Contains(PartWarnings.RamSpeed);
        // Pentes iguais (marca, tamanho e velocidades) ficam juntos numa parte só, como "C1 e D1".
        foreach (var group in modules.GroupBy(m => (Brand(m), m.CapacityBytes, m.Type, m.SpeedMts, m.ConfiguredSpeedMts)))
        {
            var list = group.ToList();
            var labels = list.Select(m => HomeSummary.ShortSlot(m.Slot)).Where(s => s.Length > 0).ToList();
            var title = labels.Count == 0 ? "Pente" : labels.Count == 1 ? labels[0]
                : string.Join(", ", labels[..^1]) + " e " + labels[^1];
            var slow = ramHot && PartWarnings.IsSlow(list[0]);
            var many = list.Count > 1;
            sections.Add(new(title,
            [
                new("Marca", group.Key.Item1 ?? NoReading),
                new("Tamanho", $"{Units.FormatBytes(group.Key.CapacityBytes)} {(many ? "cada" : group.Key.Type)}".Trim()),
                new(many ? "Aceitam" : "Aceita", group.Key.SpeedMts is { } s ? $"{s} MT/s" : NoReading, slow),
                new("Rodando a", group.Key.ConfiguredSpeedMts is { } c ? $"{c} MT/s" : NoReading, slow),
                new("Modelo", list[0].PartNumber is { Length: > 0 } pn ? pn.Trim() : NoReading),
            ]));
        }
        return new("Memória RAM", $"{Units.FormatBytes(total)} {type}".Trim(), sections);
    }

    public static PartCard Monitors(HardwareInventory? inv, MachineLayout? layout, IReadOnlyCollection<string> hot)
    {
        var rows = HomeSummary.Monitors(inv?.Monitors ?? [], layout?.Monitors);
        if (rows.Count == 0)
            return new("Monitores", NoReading, []);
        return new(rows.Count == 1 ? "Monitor" : "Monitores", rows.Count == 1 ? "1 tela" : $"{rows.Count} telas",
        [
            .. rows.Select(m => new PartSection(m.Name,
            [
                new("Resolução", m.Resolution.Replace(" x ", "x", StringComparison.Ordinal)),
                new("Atualização agora", m.NowHz is { } now ? $"{now} Hz" : NoReading, hot.Contains(PartWarnings.MonitorKey(m.Name))),
                new("O monitor aceita", m.MaxHz is { } max ? $"{max} Hz" : NoReading),
                new("Ligado em", m.Connection ?? NoReading),
            ])),
        ]);
    }

    public static PartCard Disks(HardwareInventory? inv, IReadOnlyList<DriveCard> drives, IReadOnlyCollection<string> hot)
    {
        var sections = new List<PartSection>();
        foreach (var d in drives)
        {
            var letter = d.Letter.TrimEnd('\\');
            var what = letter.StartsWith("C", StringComparison.OrdinalIgnoreCase) ? "sistema" : d.Label;
            sections.Add(new($"{letter} {what}".Trim(),
            [
                new("Disco", string.IsNullOrWhiteSpace(d.Disk) ? NoReading : d.Disk),
                new("Tipo", string.Join(", ", new[] { d.Kind, d.FileSystem, d.Removable ? "USB" : null }.Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } k ? k : NoReading),
                new("Livre", d.Total > 0 ? $"{DriveCard.Fmt(d.Free)} de {DriveCard.Fmt(d.Total)}" : NoReading, hot.Contains(PartWarnings.DiskKey(d.Letter))),
            ], d.Total > 0 ? d.UsedFraction : null, PartWarnings.IsAlmostFull(d)));
        }
        // A saúde é do disco físico (o Windows não liga a letra ao modelo de um jeito simples): uma linha por disco,
        // com o tipo, o tamanho e o que foi lido da saúde.
        var disks = inv?.Disks ?? [];
        if (disks.Count > 0)
            sections.Add(new(disks.Count == 1 ? "Saúde do disco" : "Saúde dos discos", [.. disks.Select(d => new PartRow(d.Model, DiskLine(d)))]));
        var model = drives.Count switch
        {
            0 => disks.Count == 0 ? NoReading : disks.Count == 1 ? "1 disco" : $"{disks.Count} discos",
            1 => "1 unidade",
            var n => $"{n} unidades",
        };
        return new("Discos", model, sections);
    }

    public static PartCard Board(HardwareInventory? inv, MachineLayout? layout, string? chipset)
    {
        var board = inv?.Board;
        if (board is null)
            return new("Placa-mãe", NoReading, []);
        var used = inv!.Memory.Count;
        var basico = new List<PartRow>
        {
            new("Modelo", board.Model is { Length: > 0 } m ? m : NoReading),
            new("Fabricante informado", board.Manufacturer is { Length: > 0 } f ? f : NoReading),
            new("Chipset", chipset is null ? NoReading : Vendor(inv.Cpus.FirstOrDefault()) is var v && v != NoReading ? $"{v} {chipset}" : chipset),
        };
        var encaixes = new List<PartRow>
        {
            new("Slots de memória", layout?.MemorySlots is { } s ? $"{s} ({used} em uso)" : NoReading),
            new("M.2", layout is null ? NoReading : layout.M2Used > 0 ? $"{layout.M2Used} em uso" : "livre"),
            new("SATA", layout is null ? NoReading : $"{layout.SataUsed} em uso"),
        };
        if (layout is { ExtraCards.Count: > 0 })
            encaixes.Add(new("Outras placas", string.Join(", ", layout.ExtraCards.Select(c => c.Current is { } w ? $"{c.Name} no x{w}" : c.Name))));
        return new("Placa-mãe", board.Model is { Length: > 0 } model ? model : NoReading,
        [
            new("Básico", basico),
            new("Encaixes", encaixes),
            new("BIOS",
            [
                new("Versão", board.BiosVersion is { Length: > 0 } bv
                    ? board.BiosDate is { } bd ? $"{bv}, de {bd.ToString("dd/MM/yyyy", PtBr)}" : bv : NoReading),
                new("Fabricante", board.BiosVendor is { Length: > 0 } bvend ? bvend : NoReading),
                new("Modo", layout?.Uefi switch { true => "UEFI", false => "Legado", null => NoReading }),
            ]),
        ]);
    }

    /// <summary>A ficha de todas as peças em texto simples, para colar num fórum ou numa conversa.</summary>
    public static string Text(IEnumerable<PartCard> cards, DateTime nowLocal)
    {
        var sb = new StringBuilder();
        sb.Append("Ficha do PC (AfsBench, ").Append(nowLocal.ToString("dd/MM/yyyy HH:mm", PtBr)).Append(')').Append('\n');
        foreach (var card in cards)
        {
            sb.Append('\n').Append(card.Name).Append(": ").Append(card.Model).Append('\n');
            foreach (var section in card.Sections)
            {
                sb.Append("  ").Append(section.Title).Append('\n');
                foreach (var row in section.Rows)
                    sb.Append("    ").Append(row.Key).Append(": ").Append(row.Value).Append(row.Hot ? " (vale olhar)" : "").Append('\n');
            }
        }
        return sb.ToString();
    }

    /// <summary>"Intel Xeon E5-2667 v4": o nome do processador sem (R), (TM), "CPU" e o "@ 3.20GHz".</summary>
    public static string CpuModel(string name)
    {
        var spec = PartArtSpec.Cpu(name);
        var title = HomeSummary.CpuTitle(name);
        var vendor = name.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel"
            : name.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD" : null;
        return vendor is null || spec.Brand is "INTEL" or "AMD" || title.StartsWith(vendor, StringComparison.OrdinalIgnoreCase) ? title : $"{vendor} {title}";
    }

    /// <summary>Rótulos dos pentes para o desenho: "TEAM GROUP 8 GB DDR4".</summary>
    public static IReadOnlyList<string> RamLabels(HardwareInventory? inv) =>
        [.. (inv?.Memory ?? []).Select(m => $"{Brand(m)?.ToUpperInvariant()} {Units.FormatBytes(m.CapacityBytes)} {m.Type}".Trim())];

    /// <summary>Marca do pente: pelo modelo (a BIOS costuma mandar vazio ou um código), senão o fabricante informado.</summary>
    public static string? Brand(MemoryModule m)
    {
        if (MemoryBrands.FromPartNumber(m.PartNumber) is { } b)
            return b;
        return string.IsNullOrWhiteSpace(m.Manufacturer) || m.Manufacturer.Trim().All(c => char.IsAsciiHexDigit(c) || c == ' ')
            || m.Manufacturer.Contains("Unknown", StringComparison.OrdinalIgnoreCase) ? null : m.Manufacturer.Trim();
    }

    // "SSD, SATA, 447,1 GB: Saudável, vida 92%, 34 °C, 9.120 h ligado, 12.000 GB gravados".
    private static string DiskLine(DiskInfo d)
    {
        var parts = new List<string>();
        foreach (var x in new[] { d.MediaType, d.BusType })
            if (!string.IsNullOrWhiteSpace(x)) parts.Add(x);
        parts.Add(Units.FormatBytes(d.SizeBytes));
        var extra = new List<string> { Health(d) };
        if ((d.LifePercent ?? (100 - d.WearPercent)) is { } life) extra.Add($"vida {life}%");
        if (d.TemperatureC is { } temp) extra.Add($"{temp} °C");
        if (d.PowerOnHours is { } hours) extra.Add($"{hours.ToString("N0", PtBr)} h ligado");
        if (d.DataWrittenGb is { } gb) extra.Add($"{gb.ToString("N0", PtBr)} GB gravados");
        return $"{string.Join(", ", parts)}: {string.Join(", ", extra)}";
    }

    private static string Health(DiskInfo d)
    {
        var h = DiskHealth.Evaluate(d);
        return h.Reason is null ? h.Status ?? NoReading : $"{h.Status}: {h.Reason}";
    }

    private static string Vendor(CpuInfo? cpu)
    {
        var text = $"{cpu?.Manufacturer} {cpu?.Name}";
        return text.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel"
            : text.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD" : NoReading;
    }

    private static string Ghz(int? mhz) => mhz is > 0 ? (mhz.Value / 1000.0).ToString("0.0#", PtBr) + " GHz" : NoReading;

    private static string Kb(int? kb) => kb is { } v and > 0 ? Units.FormatBytes(v * 1024L) : NoReading;

    // Hora do Windows (UTC ou local) no fuso dado; sem fuso informado, fica como veio.
    private static DateTime Local(DateTime d, TimeZoneInfo zone) =>
        d.Kind == DateTimeKind.Unspecified ? d : TimeZoneInfo.ConvertTime(d, zone);
}
