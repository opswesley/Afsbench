using System.Net.Sockets;

namespace AfsBench.App.ViewModels;

/// <summary>Reconhece falhas de internet (sem rede, DNS, tempo esgotado) para mostrar uma frase simples em vez de derrubar o programa.</summary>
internal static class NetErrors
{
    public static bool Is(Exception ex) =>
        ex is HttpRequestException or IOException or TimeoutException or SocketException
            or System.Net.NetworkInformation.NetworkInformationException or System.Net.NetworkInformation.PingException
            or InvalidOperationException;

    public const string Offline = "Sem internet: não deu para falar com o servidor agora. Confira a conexão e tente de novo.";
}
