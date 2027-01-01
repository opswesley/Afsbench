using System.Globalization;
using System.Text.RegularExpressions;
using AfsBench.Core.Hardware;

namespace AfsBench.Core.Overview;

/// <summary>Um slot de memória do Início: o rótulo, o pente (null = vazio) e quanto da velocidade nominal ele usa.</summary>
/// <param name="Fill">Velocidade em uso dividida pela nominal (0 a 1). Null quando o Windows não diz uma das duas.</param>
public sealed record SlotStick(string Label, MemoryModule? Module, double? Fill)
{
    public bool Used => Module is not null;

    /// <summary>Roda abaixo do que o pente aceita (fica laranja).</summary>
    public bool Slow => Fill is < 0.995;
}

/// <summary>Situação de uma dica: verde (ok), laranja (warn) ou roxa (info).</summary>
public enum HintLevel { Ok, Warn, Info }

public sealed record Hint(HintLevel Level, string Text);

/// <summary>
/// Contas e textos do Início (Resumo): pentes por slot, dica dos canais, "Conectado agora", monitores e Sistema.
/// Tudo aqui é puro (sem Windows), para dar para testar; campo que não veio vira "sem leitura" ou some.
/// </summary>
public static partial class HomeSummary
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    public const string NoReading = "sem leitura";

    // "DIMM_B1", "ChannelA-DIMM0", "A1": uma letra do canal e o número do slot no fim.
    [GeneratedRegex(@"([A-H])[_\- ]?(?:DIMM)?(\d)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SlotName();

    /// <summary>Rótulo curto do slot: "DIMM_B1" vira "B1"; sem padrão conhecido fica o texto do Windows.</summary>
    public static string ShortSlot(string? slot)
    {
        if (string.IsNullOrWhiteSpace(slot))
            return "";
        var m = SlotName().Match(slot.Trim());
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() + m.Groups[2].Value : slot.Trim();
    }

    /// <summary>
    /// Um item por slot, na ordem da placa. Com o número de slots e rótulos no padrão letra+número (A1, B1...),
    /// os vazios ganham o nome certo; senão os pentes vêm primeiro e os vazios depois. Sem o número de slots, mostra
    /// só os pentes. Pentes a mais do que slots (simulador) ficam de fora.
    /// </summary>
    public static IReadOnlyList<SlotStick> Slots(IReadOnlyList<MemoryModule> modules, int? slotCount)
    {
        var sticks = modules.Select(m => new SlotStick(ShortSlot(m.Slot), m, Fill(m))).ToList();
        var total = slotCount is > 0 ? slotCount.Value : sticks.Count;
        if (total == 0)
            return [];

        if (Candidates(sticks, total) is { } names)
        {
            var byName = sticks.GroupBy(s => s.Label).ToDictionary(g => g.Key, g => g.First());
            return [.. names.Select(n => byName.TryGetValue(n, out var s) ? s : new SlotStick(n, null, null))];
        }

        var list = sticks.Take(total).ToList();
        for (var i = list.Count; i < total; i++)
            list.Add(new SlotStick($"Slot {i + 1}", null, null));
        return list;
    }

    // Nomes dos slots da placa quando dá para deduzir. Placa comum: dois slots por canal (A1, A2, B1, B2). Placa com
    // um slot por canal (X99 com 4 slots: A1, B1, C1, D1): só quando algum pente está numa letra que não caberia em
    // dois por canal (C ou D com 4 slots), ou com 2 slots.
    private static List<string>? Candidates(List<SlotStick> sticks, int total)
    {
        if (sticks.Count == 0 || sticks.Count > total || total > 8)
            return null;
        if (!sticks.All(s => IsLettered(s.Label)))
            return null;
        var digits = sticks.Select(s => s.Label[1]).Distinct().ToList();
        var maxLetter = sticks.Max(s => s.Label[0] - 'A');
        var first = digits.Min() == '0' ? 0 : 1;
        List<string> names;
        if (digits.Count == 1 && (total <= 2 || (total <= 4 && maxLetter >= total / 2)))
            names = [.. Enumerable.Range(0, total).Select(i => $"{(char)('A' + i)}{digits[0]}")];
        else if (total % 2 == 0)
            names = [.. Enumerable.Range(0, total).Select(i => $"{(char)('A' + i / 2)}{first + i % 2}")];
        else
            return null;
        return sticks.All(s => names.Contains(s.Label)) && sticks.Select(s => s.Label).Distinct().Count() == sticks.Count ? names : null;
    }

    private static bool IsLettered(string label) =>
        label.Length == 2 && char.IsAsciiLetterUpper(label[0]) && char.IsAsciiDigit(label[1]);

    /// <summary>Velocidade em uso dividida pela nominal, de 0 a 1 (null sem uma das duas).</summary>
    public static double? Fill(MemoryModule m) =>
        m.SpeedMts is > 0 && m.ConfiguredSpeedMts is > 0 ? Math.Clamp((double)m.ConfiguredSpeedMts.Value / m.SpeedMts.Value, 0, 1) : null;

    private static string Channels(int n) => n switch
    {
        1 => "single channel",
        2 => "dual channel",
        3 => "tri channel",
        4 => "quad channel",
        6 => "hexa channel",
        8 => "octa channel",
        _ => $"{n} canais",
    };

    /// <summary>
    /// Dica dos canais de memória. Os canais saem da letra do slot (A, B, C, D); sem letras, conta só os pentes.
    /// Sem pente nenhum, não tem dica.
    /// </summary>
    public static Hint? ChannelHint(IReadOnlyList<SlotStick> slots, bool laptop)
    {
        var used = slots.Where(s => s.Used).ToList();
        if (used.Count == 0)
            return null;
        var same = used.Select(s => s.Module!.CapacityBytes).Distinct().Count() == 1;
        var lettered = slots.All(s => IsLettered(s.Label));
        if (lettered)
        {
            var all = slots.Select(s => s.Label[0]).Distinct().Count();
            var inUse = used.Select(s => s.Label[0]).Distinct().Count();
            var perChannel = used.GroupBy(s => s.Label[0]).ToList();
            // Um canal só em uso nunca é "completo": sem o número de slots, os vazios nem aparecem na lista.
            if (inUse == 1 && all == 1)
                return new(HintLevel.Warn, $"{Pentes(used.Count, same)}: single channel. Se a placa-mãe tiver slot de outro canal, confira no manual onde encaixar para virar dual channel.");
            if (inUse >= all && perChannel.Select(g => g.Count()).Distinct().Count() > 1)
                return new(HintLevel.Warn, $"{Pentes(used.Count, same)}: {Channels(inUse)} desbalanceado ({string.Join(", ", perChannel.Select(g => $"{g.Count()} no canal {g.Key}"))}). " +
                    "Parte da memória roda em canal único; com a mesma quantidade de pentes em cada canal fica mais rápida.");
            if (inUse >= all)
                return new(HintLevel.Ok, $"{Pentes(used.Count, same)}: {Channels(inUse)} completo.");
            // O slot livre de outro canal, de preferência com o mesmo número dos pentes que já estão lá.
            var free = slots.Where(s => !s.Used && used.All(u => u.Label[0] != s.Label[0]))
                .OrderBy(s => used.Any(u => u.Label[1] == s.Label[1]) ? 0 : 1).First();
            if (used.Count > inUse)
            {
                // Mais de um pente no mesmo canal: o conselho é mudar um de lugar, não comprar outro.
                var crowded = perChannel.First(g => g.Count() > 1).Last();
                return new(HintLevel.Warn, $"{Pentes(used.Count, same)} no mesmo canal ({Channels(inUse)}). Mudando o pente do {crowded.Label} " +
                    $"para o {free.Label}, vira {Channels(inUse + 1)} e a memória fica mais rápida, sem comprar nada.");
            }
            return new(HintLevel.Warn, $"{Pentes(used.Count, false)} em {Canais(inUse)} ({Channels(inUse)}). Com um {used.Count + 1}º pente " +
                $"igual no {free.Label}, vira {Channels(inUse + 1)} e a memória fica mais rápida.");
        }
        if (used.Count == 1)
            return slots.Count > 1
                ? new(HintLevel.Warn, "1 pente só: single channel. Com um 2º pente igual, vira dual channel e a memória fica mais rápida.")
                : new(HintLevel.Info, "1 pente só: single channel.");
        if (used.Count % 2 == 0)
            return new(HintLevel.Ok, $"{Pentes(used.Count, same)}: dual channel{(laptop && used.Count == 2 && same ? " completo" : "")}.");
        return new(HintLevel.Info, $"{Pentes(used.Count, false)}: um deles fica fora do dual channel.");
    }

    private static string Pentes(int n, bool same) => n == 1 ? "1 pente" : same ? $"{n} pentes iguais" : $"{n} pentes";
    private static string Canais(int n) => n == 1 ? "1 canal" : $"{n} canais";

    /// <summary>"2 em uso", ou "sem leitura" quando nenhum hub de USB respondeu.</summary>
    public static string UsbText(int inUse, bool? speedKnown) => speedKnown is null ? NoReading : $"{inUse} em uso";

    /// <summary>" (1 aguenta 3.0)" quando há aparelho 3.0 rodando em 2.0 (cabo ou porta limitando).</summary>
    public static string SlowSuffix(int capable, bool? speedKnown) => speedKnown is null || capable <= 0 ? "" : $" ({capable} aguenta 3.0)";

    /// <summary>Velocidade do link: 1000000000 vira "1 Gbps", 866700000 vira "867 Mbps".</summary>
    public static string LinkSpeed(long? bps) => bps switch
    {
        null or <= 0 => NoReading,
        >= 1_000_000_000 => (bps.Value / 1e9).ToString("0.#", PtBr) + " Gbps",
        _ => (bps.Value / 1e6).ToString("0", PtBr) + " Mbps",
    };

    /// <summary>Uma linha de "Conectado agora": nome, quantos e quantos quadradinhos acender.</summary>
    /// <param name="Tip">Os nomes dos aparelhos desta linha (aparece ao passar o mouse).</param>
    public sealed record Connected(string Kind, string Name, string Value, int Lit, string? Tip = null);

    /// <summary>Linhas de "Conectado agora": USB 3, USB 2 e a rede (cabo ou Wi-Fi). Layout nulo: tudo sem leitura.</summary>
    public static IReadOnlyList<Connected> ConnectedNow(MachineLayout? layout)
    {
        var known = layout?.UsbSpeedKnown;
        var net = layout?.Network;
        var devices = layout?.UsbDevices ?? [];
        var outside = devices.Where(d => !d.LooksInternal).ToList();
        var inside = devices.Where(d => d.LooksInternal).ToList();
        static string? Names(IEnumerable<string> names) => names.ToList() is { Count: > 0 } l ? string.Join(", ", l) : null;
        var rows = new List<Connected>
        {
            new("usb3", "USB 3.0", UsbText(layout?.Usb3InUse ?? 0, known), known is null ? 0 : layout!.Usb3InUse, Names(outside.Where(d => d.SuperSpeed).Select(d => d.Name))),
            new("usb2", "USB 2.0", UsbText(layout?.Usb2InUse ?? 0, known) + SlowSuffix(layout?.Usb2CapableOf3 ?? 0, known), known is null ? 0 : layout!.Usb2InUse,
                Names(outside.Where(d => !d.SuperSpeed).Select(d => d.Name))),
        };
        // Peças de dentro do PC que também usam a USB da placa (luzes RGB, Bluetooth, bomba do water cooler): não contam nas portas.
        if (inside.Count > 0)
            rows.Add(new("usbint", "Internos da placa", inside.Count.ToString(PtBr), 0,
                string.Join(", ", inside.Select(d => d.KindText.Length > 0 ? $"{d.Name} ({d.KindText})" : d.Name))));
        rows.Add(net is null
            ? new("net", "Rede", NoReading, 0)
            : new(net.Wired ? "cabo" : "wifi", net.Wired ? "Rede por cabo" : "Wi-Fi", LinkSpeed(net.SpeedBps), 1));
        return rows;
    }

    /// <summary>Nome do plano de energia pelo GUID dos planos do Windows; outro GUID é um plano próprio.</summary>
    public static string PowerPlan(Guid? scheme) => scheme?.ToString() switch
    {
        null => NoReading,
        "381b4222-f694-41f0-9685-ff5bb260df2e" => "Equilibrado",
        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => "Alto desempenho",
        "a1841308-3541-4fab-bc81-f71556f20b4a" => "Economia de energia",
        "e9a42b02-d5df-448d-aa00-03f14749eb61" => "Desempenho máximo",
        _ => "Personalizado",
    };

    /// <summary>Tempo ligado em texto curto: "3 h 14 min", "2 dias e 5 h", "12 min".</summary>
    public static string Uptime(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
            t = TimeSpan.Zero;
        if (t.TotalDays >= 1)
            return $"{(int)t.TotalDays} {((int)t.TotalDays == 1 ? "dia" : "dias")} e {t.Hours} h";
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" : $"{t.Minutes} min";
    }

    /// <summary>"hoje, 09:09", "ontem, 22:40" ou "12/11, 07:15".</summary>
    public static string BootText(DateTime bootLocal, DateTime nowLocal)
    {
        var day = (nowLocal.Date - bootLocal.Date).Days;
        var hour = bootLocal.ToString("HH:mm", PtBr);
        return day switch
        {
            0 => $"hoje, {hour}",
            1 => $"ontem, {hour}",
            _ => $"{bootLocal.ToString("dd/MM", PtBr)}, {hour}",
        };
    }

    /// <summary>"15/09/2026 (há 2 meses)".</summary>
    public static string InstalledText(DateTime installedLocal, DateTime nowLocal)
    {
        var days = (nowLocal.Date - installedLocal.Date).Days;
        var ago = days switch
        {
            < 1 => "hoje",
            1 => "ontem",
            < 31 => $"há {days} dias",
            < 365 => days / 30 is var m && m <= 1 ? "há 1 mês" : $"há {days / 30} meses",
            _ => days / 365 == 1 ? "há 1 ano" : $"há {days / 365} anos",
        };
        return $"{installedLocal.ToString("dd/MM/yyyy", PtBr)} ({ago})";
    }

    /// <summary>"UEFI, Secure Boot ligado"; o que não veio fica de fora (tudo nulo: sem leitura).</summary>
    public static string Firmware(bool? uefi, bool? secureBoot)
    {
        var parts = new List<string>();
        if (uefi is { } u)
            parts.Add(u ? "UEFI" : "Legado (CSM)");
        if (secureBoot is { } s)
            parts.Add(s ? "Secure Boot ligado" : "Secure Boot desligado");
        return parts.Count == 0 ? NoReading : string.Join(", ", parts);
    }

    /// <summary>
    /// As duas linhas da bateria no Sistema a partir da ficha dela: "78%, carregando" e "86% da original, 212 ciclos".
    /// Sem dado, a linha não aparece.
    /// </summary>
    public static IReadOnlyList<(string Key, string Value)> BatteryLines(IReadOnlyList<KeyValuePair<string, string>> metrics)
    {
        string? Get(string k) => metrics.FirstOrDefault(m => m.Key == k).Value;
        var lines = new List<(string, string)>();
        var charge = Get("Carga atual");
        var state = Get("Estado");
        if (charge is not null)
            lines.Add(("Bateria", state is null ? charge : $"{charge}, {state.ToLower(PtBr)}"));
        var wear = Get("Desgaste");
        var cycles = Get("Ciclos de carga");
        if (wear is not null && double.TryParse(wear.TrimEnd('%'), NumberStyles.Float, PtBr, out var w))
            lines.Add(("Saúde da bateria", $"{100 - w:0}% da original" + (cycles is null ? "" : $", {cycles} ciclos")));
        return lines;
    }

    /// <summary>Um monitor no Início: nome, ligação, resolução e os Hz.</summary>
    public sealed record MonitorRow(string Name, string? Connection, string Resolution, int? NowHz, int? MaxHz, bool Internal);

    /// <summary>
    /// Junta os monitores do layout (ligação e Hz) com os do inventário (nome e resolução), pelo nome. Sem layout,
    /// usa só o inventário (sem a ligação).
    /// </summary>
    public static IReadOnlyList<MonitorRow> Monitors(IReadOnlyList<MonitorInfo> inventory, IReadOnlyList<MonitorLink>? layout)
    {
        var rows = new List<MonitorRow>();
        // Casa cada monitor do inventário com o do layout pelo modelo (nome); o que sobrar casa pela ordem.
        var pairs = new List<(MonitorInfo? Inv, MonitorLink? Link)>();
        var used = new bool[layout?.Count ?? 0];
        var match = new int[inventory.Count];
        for (var i = 0; i < inventory.Count; i++)
        {
            match[i] = -1;
            var model = inventory[i].Model?.Trim();
            if (layout is null || string.IsNullOrEmpty(model))
                continue;
            for (var j = 0; j < layout.Count; j++)
                if (!used[j] && layout[j].Name.Contains(model, StringComparison.OrdinalIgnoreCase))
                {
                    match[i] = j;
                    used[j] = true;
                    break;
                }
        }
        var free = 0;
        for (var i = 0; i < inventory.Count; i++)
        {
            if (match[i] < 0)
            {
                while (free < used.Length && used[free])
                    free++;
                if (free < used.Length)
                {
                    match[i] = free;
                    used[free] = true;
                }
            }
            pairs.Add((inventory[i], match[i] >= 0 ? layout![match[i]] : null));
        }
        for (var j = 0; j < used.Length; j++)
            if (!used[j])
                pairs.Add((null, layout![j]));
        for (var i = 0; i < pairs.Count; i++)
        {
            var (inv, link) = pairs[i];
            var name = inv is not null && !string.IsNullOrWhiteSpace(inv.Model)
                ? $"{inv.Manufacturer} {inv.Model}".Trim()
                : link?.Name is { Length: > 0 } n ? n : $"Monitor {i + 1}";
            if (link?.Internal == true)
                name = "Tela do notebook";
            var res = inv is { Width: > 0, Height: > 0 } ? $"{inv.Width} x {inv.Height}" : NoReading;
            int? now = link?.NowHz is > 0 ? link.NowHz : inv?.CurrentRefreshHz is > 0 ? inv.CurrentRefreshHz : null;
            int? max = link?.MaxHz is > 0 ? link.MaxHz : inv?.MaxRefreshHz is > 0 ? inv.MaxRefreshHz : null;
            rows.Add(new(name, link?.Connection, res, now, max is not null && now is not null ? Math.Max(max.Value, now.Value) : max, link?.Internal ?? false));
        }
        return rows;
    }

    /// <summary>Dica dos Hz do monitor principal.</summary>
    public static Hint? RefreshHint(MonitorRow? main) => main switch
    {
        { NowHz: { } now, MaxHz: { } max } when now > 1 && max - now > 1 => new(HintLevel.Warn, $"Dá para subir para {max} Hz nas configurações de vídeo do Windows."),
        { NowHz: not null, MaxHz: not null } => new(HintLevel.Ok, "Já está na taxa máxima do monitor."),
        _ => null,
    };

    /// <summary>
    /// Versão do driver de vídeo como a pessoa conhece. Na NVIDIA, "32.0.15.8157" vira "581.57" (os 5 últimos
    /// algarismos); nas outras fica como o Windows diz. Com a data: "581.57, de 22/07/2026".
    /// </summary>
    public static string DriverText(string? gpuName, string? version, DateOnly? date)
    {
        if (string.IsNullOrWhiteSpace(version))
            return NoReading;
        var v = version.Trim();
        var parts = v.Split('.');
        if (gpuName?.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) == true && parts.Length == 4
            && (parts[2] + parts[3]) is var digits && digits.Length >= 5 && digits.All(char.IsAsciiDigit))
            v = $"{int.Parse(digits[^5..^2], CultureInfo.InvariantCulture)}.{digits[^2..]}";
        return date is { } d ? $"{v}, de {d.ToString("dd/MM/yyyy", PtBr)}" : v;
    }

    /// <summary>Nome do processador para o título do cartão: "Xeon E5-2667 v4", "Ryzen 5 5600H", "Core i5-1235U".</summary>
    public static string CpuTitle(string? name)
    {
        var spec = Presentation.PartArtSpec.Cpu(name);
        if (spec.Brand == "CPU")
            return "Processador";
        var brand = spec.Brand.Length > 3 ? PtBr.TextInfo.ToTitleCase(spec.Brand.ToLowerInvariant()) : spec.Brand;
        return $"{brand} {spec.Model}".Trim();
    }
}
