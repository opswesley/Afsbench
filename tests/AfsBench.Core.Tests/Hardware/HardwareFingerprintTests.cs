using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public class HardwareFingerprintTests
{
    private static HardwareInventory Sample() => SampleInventory.Create();

    [Fact]
    public void Fingerprint_SameInventory_SameHash() =>
        Assert.Equal(HardwareFingerprint.Compute(Sample()), HardwareFingerprint.Compute(Sample()));

    [Fact]
    public void Fingerprint_GpuSwapped_Changes() =>
        Assert.NotEqual(HardwareFingerprint.Compute(Sample()),
            HardwareFingerprint.Compute(Sample() with { Gpus = [SampleInventory.Gt710()] }));

    [Fact]
    public void Fingerprint_IgnoresEnumerationOrder()
    {
        var a = Sample();
        var b = a with
        {
            Memory = a.Memory.Reverse().ToList(),
            Monitors = a.Monitors.Reverse().ToList(),
            Gpus = a.Gpus.Reverse().ToList(),
        };
        Assert.Equal(HardwareFingerprint.Compute(a), HardwareFingerprint.Compute(b));
    }

    [Fact]
    public void Fingerprint_IgnoresVolatileFields()
    {
        var a = Sample();
        var b = a with
        {
            CollectedAt = a.CollectedAt.AddDays(3),
            Gpus = a.Gpus.Select(g => g with { DriverVersion = "999.99" }).ToList(),
            Monitors = a.Monitors.Select(m => m with { CurrentRefreshHz = 75 }).ToList(),
            Disks = a.Disks.Select(d => d with { TemperatureC = 70, PowerOnHours = 9999 }).ToList(),
        };
        Assert.Equal(HardwareFingerprint.Compute(a), HardwareFingerprint.Compute(b));
    }
}
