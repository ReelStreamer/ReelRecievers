using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Intro;

/// <summary>Kijkt of een release kan spelen; zo niet, dan start of volgt dit de download.</summary>
public static class Voorbereiding
{
    public static async Task<Stand> StandAsync(Verbinding verbinding, string messageId, string? bestand, CancellationToken ct)
    {
        var wachtwoord = false;
        try
        {
            using var client = new NzbClient(verbinding);
            var nzb = await Vervanger.KiesAsync(client, messageId, bestand, ct).ConfigureAwait(false);
            wachtwoord = nzb.Wachtwoord;
            if (await client.DirectTeStreamenAsync(nzb.Id, bestand, ct).ConfigureAwait(false)) return new("De film start.", Klaar: true);
            var download = await Download.VolgAsync(client, nzb.Id, ct).ConfigureAwait(false);
            return download.Bestanden is null ? new(download.Voortgang, Detail: download.Status, Wachtwoord: wachtwoord) : new("De film start.", Klaar: true);
        }
        catch (NzbFout e)
        {
            return new(e.Message, Mislukt: true);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or System.Text.Json.JsonException)
        {
            return new("NZBstreamer is even niet bereikbaar…");
        }
    }
}
