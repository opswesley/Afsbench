using AfsBench.Core.Hardware;
using AfsBench.Core.Presentation;

namespace AfsBench.Core.Testing;

/// <summary>
/// A placa de vídeo que os testes de GPU usam: a dedicada (num notebook com integrada + dedicada, a integrada
/// costuma vir primeiro na lista). A mesma placa é a protegida pela caixa "Proteger a placa de vídeo", a que a
/// carga usa e a que a proteção de temperatura acompanha.
/// </summary>
public static class GpuTarget
{
    public static GpuInfo? Pick(HardwareInventory? inventory) =>
        MachineArtSpec.Dedicated(inventory) ?? inventory?.Gpus.FirstOrDefault();
}
