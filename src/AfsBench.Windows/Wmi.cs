using System.Management;

namespace AfsBench.Windows;

/// <summary>
/// Consultas ao WMI com tempo limite: sem ele, um WMI do Windows com problema prendia a consulta para sempre (e a tela
/// ou o laço que esperava por ela).
/// </summary>
public static class Wmi
{
    /// <summary>Tempo máximo de espera por cada resultado de uma consulta.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public static ManagementObjectSearcher Searcher(string wql) => Searcher(@"root\cimv2", wql);

    public static ManagementObjectSearcher Searcher(string scope, string wql) =>
        new(new ManagementScope(scope), new ObjectQuery(wql), new System.Management.EnumerationOptions { Timeout = Timeout, ReturnImmediately = false });
}
