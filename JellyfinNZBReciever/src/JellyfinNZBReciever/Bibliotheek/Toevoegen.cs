using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

public sealed record Uitkomst(bool Klaar, string Melding);

/// <summary>Zet een film of de afleveringen van een release in de bibliotheek.</summary>
public static class Toevoegen
{
    public static async Task<Uitkomst> FilmAsync(NzbClient client, string messageId, string titel, string map, CancellationToken ct)
    {
        var nzb = await client.HaalNzbAsync(messageId, ct).ConfigureAwait(false);
        var info = await client.InfoAsync([messageId], ct).ConfigureAwait(false);
        var naam = StrmSchrijver.Naam(titel, info.GetValueOrDefault(messageId));
        var afspelen = await AfspeelAdres.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
        if (afspelen.Adres is null)
        {
            return new(false, afspelen.Voortgang);
        }

        var strm = await StrmSchrijver.SchrijfAsync(map, naam, naam, afspelen.Adres, ct).ConfigureAwait(false);
        await Extras.MapAsync(client, messageId, Path.GetDirectoryName(strm)!, "movie", titel, info.GetValueOrDefault(messageId), ct).ConfigureAwait(false);
        await Extras.OndertitelsAsync(client, nzb.Id, strm, null, ct).ConfigureAwait(false);
        return new(true, $"Toegevoegd: {naam}");
    }

    public static async Task<Uitkomst> SerieAsync(NzbClient client, string messageId, string titel, string map, CancellationToken ct)
    {
        var nzb = await client.HaalNzbAsync(messageId, ct).ConfigureAwait(false);
        var info = await client.InfoAsync([messageId], ct).ConfigureAwait(false);
        var serie = info.TryGetValue(messageId, out var i)
            ? StrmSchrijver.Naam(titel, i)
            : StrmSchrijver.Naam(SerieNamen.Titel(titel), null);
        var stand = await SerieAdressen.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
        if (stand.Delen is null)
        {
            return new(false, stand.Voortgang);
        }

        var delen = stand.Delen
            .Select(d => (d.Adres, A: SerieNamen.Lees(d.Bestand, titel) ?? (stand.Delen.Count == 1 ? SerieNamen.Lees(titel, titel) : null)))
            .Where(d => d.A is not null).ToList();
        if (delen.Count == 0)
        {
            throw new NzbFout("Geen afleveringen herkend in deze release.");
        }

        var kort = serie.Split(" [")[0];
        foreach (var (adres, a) in delen)
        {
            var seizoen = Path.Combine(serie, $"Season {a!.Seizoen:00}");
            var strm = await StrmSchrijver.SchrijfAsync(map, seizoen, $"{kort} S{a.Seizoen:00}E{a.Nummer:00}", adres, ct).ConfigureAwait(false);
            await Extras.OndertitelsAsync(client, nzb.Id, strm, delen.Count == 1 ? null : a, ct).ConfigureAwait(false);
        }

        await Extras.MapAsync(client, messageId, Path.Combine(map, serie), "tvshow", SerieNamen.Titel(titel), info.GetValueOrDefault(messageId), ct).ConfigureAwait(false);

        var over = stand.Delen.Count - delen.Count;
        return new(true, $"Toegevoegd: {kort}, {delen.Count} aflevering(en)" + (over > 0 ? $"; {over} bestand(en) niet herkend." : "."));
    }
}
