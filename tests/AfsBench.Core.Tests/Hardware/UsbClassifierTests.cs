using AfsBench.Core.Hardware;

namespace AfsBench.Core.Tests.Hardware;

public class UsbClassifierTests
{
    private static UsbPortReading P(string n, int speed, bool hub = false, bool now = false, bool capable = false, bool connected = true) =>
        new(n, connected, hub, speed, now, capable);

    [Fact]
    public void TecladoEMouse_NoRootHub2_ContamComo20()
    {
        var c = UsbClassifier.Count([P("teclado", 2), P("mouse", 1)]);
        Assert.Equal(new UsbCount(0, 2, 0), c);
    }

    [Fact]
    public void HdExternoUasp_EmSuperSpeed_Conta30()
    {
        var c = UsbClassifier.Count([P("hd", 3, now: true, capable: true), P("teclado", 2)]);
        Assert.Equal(new UsbCount(1, 1, 0), c);
    }

    [Fact]
    public void SuperSpeedSoPeloFlag_TambemConta30()
    {
        Assert.Equal(new UsbCount(1, 0, 0), UsbClassifier.Count([P("hd", 2, now: true, capable: true)]));
    }

    [Fact]
    public void HdQueAguenta30MasNegociouAlta_Conta20ComAviso()
    {
        // Caso real desta máquina: caixinha USB 3 em cabo/porta 2.0 (alta velocidade, flag "aguenta SuperSpeed").
        var c = UsbClassifier.Count([P("hd", 2, capable: true)]);
        Assert.Equal(new UsbCount(0, 1, 1), c);
    }

    [Fact]
    public void FoneComposto_UmaPortaContaUmaVez()
    {
        // O hub informa a porta, não as 3 interfaces (áudio, HID, controle) do fone.
        Assert.Equal(new UsbCount(0, 1, 0), UsbClassifier.Count([P("fone", 1)]));
    }

    [Fact]
    public void Hub_NaoConta_EAparelhoAtrasDeHub30EmAlta_Conta20()
    {
        var c = UsbClassifier.Count([P("hub 3.0", 3, hub: true, now: true), P("pendrive 2.0", 2), P("porta vazia", 0, connected: false)]);
        Assert.Equal(new UsbCount(0, 1, 0), c);
    }

    [Fact]
    public void SemPortas_ZeroEmTudo() => Assert.Equal(new UsbCount(0, 0, 0), UsbClassifier.Count([]));

    [Fact]
    public void NotebookComPortasInternas_ContaSoOQueFoiLigadoNaPorta()
    {
        // Câmera, Bluetooth e leitor de cartão ficam em portas internas; só o mouse está numa porta que o usuário vê.
        UsbPortReading[] portas =
        [
            new("camera", true, false, 2, false, false, false), new("bluetooth", true, false, 2, false, false, false),
            new("cartao", true, false, 2, false, false, false), new("mouse", true, false, 2, false, true, true),
        ];
        Assert.Equal(new UsbCount(0, 1, 1), UsbClassifier.Count(portas, skipInternal: true));
        // Sem a informação do firmware, nada é descartado (comportamento antigo).
        Assert.Equal(new UsbCount(0, 4, 1), UsbClassifier.Count(portas));
    }

    [Fact]
    public void SemInformacaoNaPorta_NuncaDescarta()
    {
        UsbPortReading[] portas = [new("a", true, false, 3, true, true, null), new("b", true, false, 2, false, false, null)];
        Assert.Equal(new UsbCount(1, 1, 0), UsbClassifier.Count(portas, skipInternal: true));
    }
}
