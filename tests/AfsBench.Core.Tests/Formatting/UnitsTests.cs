using AfsBench.Core.Formatting;

namespace AfsBench.Core.Tests.Formatting;

public class UnitsTests
{
    [Fact] public void Format_NullValue_ShowsSemLeitura() => Assert.Equal("sem leitura", Units.Format(null, "°C"));
    [Fact] public void Format_NaN_ShowsSemLeitura() => Assert.Equal("sem leitura", Units.Format(double.NaN, "°C"));
    [Fact] public void Format_UsesBrazilianDecimal() => Assert.Equal("63,5 °C", Units.Format(63.5, "°C", 1));
    [Fact] public void Format_Percent_NoSpace() => Assert.Equal("98%", Units.Format(98, "%"));
    [Fact] public void Format_Clock() => Assert.Equal("2805 MHz", Units.Format(2805, "MHz"));
    [Fact] public void FormatBytes_16GiB() => Assert.Equal("16 GB", Units.FormatBytes(17_179_869_184));
    [Fact] public void FormatBytes_TerabyteHasDecimal() => Assert.Equal("1,8 TB", Units.FormatBytes(2_000_398_934_016));
    [Fact] public void FormatBytes_Null() => Assert.Equal("sem leitura", Units.FormatBytes(null));
}
