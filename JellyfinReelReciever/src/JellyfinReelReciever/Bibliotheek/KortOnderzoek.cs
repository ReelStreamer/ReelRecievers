using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>
/// Jellyfin leest standaard tot 1 GB van een film voordat hij speelt. Van Usenet duurt dat langer dan een app wacht.
/// Alleen de standaardwaarden worden kleiner gezet; wie zelf iets instelde, houdt dat.
/// </summary>
public sealed class KortOnderzoek(IConfiguration instellingen) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (instellingen["FFmpeg:probesize"] is null or "1G") instellingen["FFmpeg:probesize"] = "50M";
        if (instellingen["FFmpeg:analyzeduration"] is null or "200M") instellingen["FFmpeg:analyzeduration"] = "10M";
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
