// Adaptado de ResetExplode (MIT): BatteryInfo.cs (só a parte da bateria; a de energia já está na tela inicial).
// Mudanças: resultado próprio (BatteryReport), sem travessão, sem o cartão de energia.
using System.Management;

namespace AfsBench.Windows.Inventory;

/// <summary>Cartão de uma bateria: veredito (Estavel, Atencao, Ruim, SemDado), explicação e números.</summary>
public sealed record BatteryReport(string Title, string Meta, string Kind, string Label, string Reasons, IReadOnlyList<KeyValuePair<string, string>> Metrics,
    double? WearPercent = null, int? ChargePercent = null, long? Cycles = null, bool? OnAc = null, int? RunMinutes = null, double? DesignWh = null, double? FullWh = null,
    bool RunFromConsumption = false);

/// <summary>
/// Bateria de notebook: desgaste, ciclos, carga e consumo. Lê o WMI do Windows; nada é alterado. Em PC de mesa a
/// lista vem vazia (e a aba Bateria nem aparece).
/// </summary>
public static class BatteryInfo
{
    private static List<Dictionary<string, object?>> Q(string scope, string cls)
    {
        var list = new List<Dictionary<string, object?>>();
        try
        {
            using var s = AfsBench.Windows.Wmi.Searcher(scope, "SELECT * FROM " + cls);
            foreach (ManagementObject o in s.Get())
            {
                var d = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (PropertyData p in o.Properties) d[p.Name] = p.Value;
                list.Add(d);
                o.Dispose();
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        return list;
    }

    private static Dictionary<string, object?>? At(List<Dictionary<string, object?>> l, int i) => i < l.Count ? l[i] : null;

    private static long? L(Dictionary<string, object?>? d, string k)
    {
        if (d != null && d.TryGetValue(k, out var v) && v != null)
            try { return Convert.ToInt64(v); }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException) { }
        return null;
    }

    private static bool? B(Dictionary<string, object?>? d, string k)
    {
        if (d != null && d.TryGetValue(k, out var v) && v is bool b) return b;
        return null;
    }

    private static string? S(Dictionary<string, object?>? d, string k)
        => d != null && d.TryGetValue(k, out var v) && v is string s && s.Trim().Length > 0 ? s.Trim() : null;

    private static string Chemistry(long? c) => c switch
    {
        3 => "Chumbo-ácido", 4 => "NiCd", 5 => "NiMH", 6 => "Íon-lítio", 7 => "Zinco-ar", 8 => "Polímero de lítio", _ => "-"
    };

    private static string Status(long? s) => s switch
    {
        1 => "Descarregando", 2 => "Na tomada", 3 => "Totalmente carregada", 4 => "Carga baixa", 5 => "Carga crítica",
        6 or 7 or 8 or 9 => "Carregando", 11 => "Parcialmente carregada", _ => "-"
    };

    /// <summary>
    /// Minutos de bateria que sobram, pela carga de agora e pelo consumo de agora (varia com o que o PC está fazendo).
    /// null se faltar dado ou se o resultado não fizer sentido (menos de 1 minuto ou mais de 3 dias).
    /// </summary>
    /// <param name="fullChargeMwh">Capacidade máxima atual, em mWh.</param>
    /// <param name="chargePercent">Carga de agora, de 1 a 100.</param>
    /// <param name="dischargeMw">Consumo de agora, em mW.</param>
    public static long? EstimateRunMinutes(long? fullChargeMwh, long? chargePercent, long? dischargeMw)
    {
        if (fullChargeMwh is not > 0 || chargePercent is not > 0 || dischargeMw is not > 0)
            return null;
        var minutes = fullChargeMwh.Value * Math.Min(chargePercent.Value, 100) / 100.0 / dischargeMw.Value * 60;
        return minutes is >= 1 and <= 3 * 24 * 60 ? (long)minutes : null;
    }

    public static List<BatteryReport> Read()
    {
        var cards = new List<BatteryReport>();
        var win = Q(@"root\cimv2", "Win32_Battery");
        var stat = Q(@"root\WMI", "BatteryStaticData");
        var full = Q(@"root\WMI", "BatteryFullChargedCapacity");
        var cyc = Q(@"root\WMI", "BatteryCycleCount");
        var live = Q(@"root\WMI", "BatteryStatus");
        int count = Math.Max(win.Count, stat.Count);
        var onAc = false;

        for (int i = 0; i < count; i++)
        {
            var w = At(win, i); var st = At(stat, i); var fu = At(full, i); var cy = At(cyc, i); var lv = At(live, i);
            long? design = L(st, "DesignedCapacity");
            long? fullCap = L(fu, "FullChargedCapacity");
            long? cycles = L(cy, "CycleCount");
            if (cycles == 0) cycles = null; // muitos fabricantes não informam (vem 0)
            long? pct = L(w, "EstimatedChargeRemaining");
            if (pct > 100) pct = 100; // alguns notebooks informam 101 a 104% na tomada
            long? bstat = L(w, "BatteryStatus");
            bool? ac = B(lv, "PowerOnline");
            bool charging = B(lv, "Charging") == true;
            bool discharging = B(lv, "Discharging") == true;
            if (ac == true) onAc = true;
            else if (ac == null && bstat is 2 or 3 or 6 or 7 or 8 or 9) onAc = true;
            bool? cardAc = ac ?? (bstat is 2 or 3 or 6 or 7 or 8 or 9 ? true : bstat is 1 ? false : null);

            double? wear = design is > 0 && fullCap is > 0 ? Math.Max(0, 100.0 * (1 - (double)fullCap.Value / design.Value)) : null;
            var reasons = new List<string>();
            var verdict = "Estavel";
            string label = "Saudável";
            if (wear == null) { verdict = "SemDado"; label = "SEM DADOS"; reasons.Add("O Windows não informou a capacidade de projeto ou a atual, então o desgaste não pôde ser calculado."); }
            else if (wear >= 50) { verdict = "Ruim"; label = "Desgastada"; reasons.Add($"Perdeu {wear:0}% da capacidade original: a autonomia é metade do que era. Vale trocar a bateria."); }
            else if (wear >= 30) { verdict = "Atencao"; label = "Atenção"; reasons.Add($"Perdeu {wear:0}% da capacidade original. Ainda funciona, mas a autonomia já caiu bastante."); }
            else if (wear >= 15) reasons.Add($"Desgaste de {wear:0}%, normal para uma bateria com uso.");
            else reasons.Add($"Desgaste de apenas {wear:0}%: bateria em ótimo estado.");
            if (cycles is >= 1000 && verdict == "Estavel") { verdict = "Atencao"; label = "Atenção"; }
            if (cycles is >= 800) reasons.Add($"{cycles} ciclos de carga: perto do fim da vida útil típica das baterias de íon-lítio (500 a 1000).");
            if (pct is < 20 && !onAc) reasons.Add("Carga baixa e fora da tomada.");

            var m = new List<KeyValuePair<string, string>>();
            void Add(string k, string? v) { if (!string.IsNullOrEmpty(v)) m.Add(new(k, v)); }
            Add("Carga atual", pct != null ? $"{pct}%" : null);
            Add("Estado", Status(bstat) is var s1 && s1 != "-" ? s1 : (charging ? "Carregando" : discharging ? "Descarregando" : null));
            long? run = L(w, "EstimatedRunTime");
            var runFromConsumption = false;
            if (!(run is > 0 and < 71582788) && discharging && EstimateRunMinutes(fullCap, pct, L(lv, "DischargeRate")) is { } mine)
            {
                // O Windows não estimou (acontece em muitos notebooks): a conta é a carga que sobrou dividida pelo consumo de agora.
                run = mine;
                runFromConsumption = true;
            }
            if (run is > 0 and < 71582788 && !onAc) Add(runFromConsumption ? "Autonomia (pelo consumo de agora)" : "Autonomia estimada", $"{run / 60}h {run % 60:00}min");
            Add("Capacidade de projeto", design != null ? $"{design / 1000.0:0.0} Wh" : null);
            Add("Capacidade máxima atual", fullCap != null ? $"{fullCap / 1000.0:0.0} Wh" : null);
            Add("Desgaste", wear != null ? $"{wear:0.0}%" : null);
            Add("Ciclos de carga", cycles?.ToString());
            long? volt = L(lv, "Voltage");
            if (volt is > 0) Add("Tensão", $"{volt / 1000.0:0.00} V");
            long? cr = L(lv, "ChargeRate"), dr = L(lv, "DischargeRate");
            if (charging && cr is > 0) Add("Potência de carga", $"{cr / 1000.0:0.0} W");
            if (discharging && dr is > 0) Add("Consumo atual", $"{dr / 1000.0:0.0} W");
            Add("Fabricante", S(st, "ManufactureName"));
            Add("Modelo", S(st, "DeviceName") ?? S(w, "Name"));
            Add("Química", Chemistry(L(w, "Chemistry")) is var ch && ch != "-" ? ch : null);

            cards.Add(new BatteryReport(count > 1 ? $"Bateria {i + 1}" : "Bateria",
                (S(st, "ManufactureName") ?? "") + (pct != null ? $" · {pct}% de carga" : ""), verdict, label, string.Join(" ", reasons), m,
                wear, pct is { } pc ? (int)pc : null, cycles, cardAc, run is > 0 and < 71582788 ? (int)run : null,
                design is > 0 ? design / 1000.0 : null, fullCap is > 0 ? fullCap / 1000.0 : null, runFromConsumption));
        }

        return cards;
    }
}

/// <summary>Resposta instantânea "tem bateria?" (para decidir na abertura se a aba aparece, sem esperar o WMI).</summary>
public static partial class BatteryPresence
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SystemPowerStatus { public byte AcLine, Flag, Percent, SystemStatus; public int LifeTime, FullLifeTime; }

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    /// <summary>BatteryFlag 128 = sem bateria; 255 = desconhecido (trata como sem).</summary>
    public static bool HasBattery() => GetSystemPowerStatus(out var s) && s.Flag is not (128 or 255);
}
