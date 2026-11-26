namespace AfsBench.Core.Network;

/// <summary>
/// Os números do teste da conexão que importam para jogar e fazer live: ping até a internet, oscilação, perda de
/// pacotes, download, upload e o ping com a internet cheia (durante o download). Campo nulo = não deu para medir.
/// </summary>
public sealed record ConnectionResult(double? PingMs, double? JitterMs, double LossPct, double? DownloadMbps, double? UploadMbps,
    double? LoadedPingMs)
{
    /// <summary>Quantos ms o ping sobe com a internet cheia (pode ser negativo, se por acaso cair).</summary>
    public double? BufferbloatMs => LoadedPingMs is { } loaded && PingMs is { } ping ? loaded - ping : null;
}
