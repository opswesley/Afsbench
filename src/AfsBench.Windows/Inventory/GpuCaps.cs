// Ideia de ResetExplode (MIT): Dxgi.cs (VRAM real pelo DXGI e o feature level do Direct3D 12).
// Aqui pelo Vortice, a mesma biblioteca dos testes de GPU.
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace AfsBench.Windows.Inventory;

/// <summary>O que o DirectX diz da placa: VRAM de verdade (o WMI trava em 4 GB), nível do DirectX 12 e ray tracing.</summary>
public sealed record GpuCapabilities(string Adapter, long DedicatedVramBytes, string? FeatureLevel, string? RaytracingTier, string? MeshShaders);

public static class GpuCaps
{
    /// <summary>Lê a placa cujo nome contém <paramref name="name"/> (ou a de mais VRAM). Só consulta; null se o DirectX falhar.</summary>
    public static GpuCapabilities? Read(string? name)
    {
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            var adapters = new List<IDXGIAdapter1>();
            for (uint i = 0; factory.EnumAdapters1(i, out var a).Success; i++)
            {
                if ((a.Description1.Flags & AdapterFlags.Software) == 0)
                    adapters.Add(a);
                else
                    a.Dispose();
            }
            try
            {
                var pick = adapters.FirstOrDefault(a => name is not null && a.Description1.Description.Contains(name, StringComparison.OrdinalIgnoreCase))
                           ?? adapters.OrderByDescending(a => a.Description1.DedicatedVideoMemory).FirstOrDefault();
                if (pick is null)
                    return null;
                var desc = pick.Description1;
                string? level = null, rt = null, mesh = null;
                if (D3D12.D3D12CreateDevice(pick, FeatureLevel.Level_11_0, out ID3D12Device? device).Success && device is not null)
                {
                    using (device)
                    {
                        level = device.CheckMaxSupportedFeatureLevel([FeatureLevel.Level_12_2, FeatureLevel.Level_12_1, FeatureLevel.Level_12_0,
                            FeatureLevel.Level_11_1, FeatureLevel.Level_11_0]) switch
                        {
                            FeatureLevel.Level_12_2 => "12_2 (DirectX 12 Ultimate)",
                            FeatureLevel.Level_12_1 => "12_1",
                            FeatureLevel.Level_12_0 => "12_0",
                            FeatureLevel.Level_11_1 => "11_1",
                            _ => "11_0",
                        };
                        rt = device.Options5.RaytracingTier switch
                        {
                            RaytracingTier.NotSupported => "Não tem",
                            RaytracingTier.Tier1_0 => "DXR 1.0",
                            _ => "DXR 1.1",
                        };
                        mesh = device.Options7.MeshShaderTier == MeshShaderTier.NotSupported ? "Não tem" : "Tem";
                    }
                }
                return new GpuCapabilities(desc.Description, (long)desc.DedicatedVideoMemory, level, rt, mesh);
            }
            finally
            {
                foreach (var a in adapters)
                    a.Dispose();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
