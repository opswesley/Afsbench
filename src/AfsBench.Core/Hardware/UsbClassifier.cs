namespace AfsBench.Core.Hardware;

/// <summary>
/// O que um hub USB informa de uma porta (o mesmo dado do USBView). Speed: 0 baixa, 1 total, 2 alta (USB 2.0), 3 SuperSpeed ou mais.
/// SuperSpeedNow: o aparelho está rodando em SuperSpeed. SuperSpeedCapable: aguenta SuperSpeed, mesmo que esteja mais lento agora.
/// </summary>
/// <param name="UserConnectable">A porta é uma entrada que o usuário vê (o firmware do PC informa). false = porta interna (câmera, Bluetooth, leitor de cartão...). null = não deu para saber.</param>
public sealed record UsbPortReading(string Name, bool Connected, bool IsHub, int Speed, bool SuperSpeedNow, bool SuperSpeedCapable, bool? UserConnectable = null);

/// <summary>Resultado da contagem: aparelhos em SuperSpeed, em USB 2.0 e, destes, quantos aguentariam SuperSpeed.</summary>
public sealed record UsbCount(int Usb3, int Usb2, int Usb2Capable3);

/// <summary>
/// Conta aparelhos USB físicos pela velocidade que cada um negociou de verdade. Cada porta do hub é um aparelho só
/// (um fone com várias interfaces ocupa uma porta); hubs e portas vazias não contam. Quem está atrás de um hub 3.0
/// mas negociou alta velocidade conta como 2.0, porque é isso que ele está usando.
/// </summary>
public static class UsbClassifier
{
    public static bool IsSuperSpeed(UsbPortReading p) => p.Speed >= 3 || p.SuperSpeedNow;

    /// <param name="skipInternal">Ignora os aparelhos presos em portas internas (câmera, Bluetooth...). Só ligue se o firmware do PC informa quais portas são de verdade (senão tudo seria "interno").</param>
    public static UsbCount Count(IEnumerable<UsbPortReading> ports, bool skipInternal = false)
    {
        int usb3 = 0, usb2 = 0, slow = 0;
        foreach (var p in ports)
        {
            if (!p.Connected || p.IsHub)
                continue;
            if (skipInternal && p.UserConnectable == false)
                continue;
            if (IsSuperSpeed(p))
                usb3++;
            else
            {
                usb2++;
                if (p.SuperSpeedCapable)
                    slow++;
            }
        }
        return new UsbCount(usb3, usb2, slow);
    }
}
