using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Zet de afleveringen van één serie in zijn map: eerst losse, dan wat alleen in seizoenspakketten zit.</summary>
public static class SerieVuller
{
    /// <summary>Per aflevering één release: 1080p, dan 720p, dan onbekend, 4K als laatste; bij gelijk de nieuwste.</summary>
    public static IReadOnlyList<AfleveringSpot> Kies(IEnumerable<AfleveringSpot> spots) => spots
        .Where(s => s.Seizoen is not null && s.Aflevering is not null)
        .GroupBy(s => (s.Seizoen, s.Aflevering))
        .Select(g => g.OrderBy(Rang).First())   // de lijst komt nieuwste eerst binnen
        .ToList();

    public static int Rang(AfleveringSpot s) => s.Resolutie?.ToLowerInvariant() switch
    {
        "1080p" => 0,
        "720p" => 1,
        "2160p" or "4k" => 3,
        _ => 2,
    };

    /// <summary>Geeft het aantal nieuwe afleveringen.</summary>
    public static async Task<int> VulAsync(NzbClient client, string serieMap, string jellyfin, string geheim, CancellationToken ct)
    {
        OudeNaam.HernoemSleutels(serieMap);
        var spots = new List<AfleveringSpot>();
        foreach (var sleutel in await File.ReadAllLinesAsync(Path.Combine(serieMap, AlleSeries.Sleutelbestand), ct).ConfigureAwait(false))
        {
            if (sleutel.Length > 0) spots.AddRange(await client.AfleveringenAsync(sleutel, ct).ConfigureAwait(false));
        }

        var kort = Path.GetFileName(serieMap).Split(" [")[0];
        var nieuw = 0;
        foreach (var d in Kies(spots))
        {
            nieuw += await SchrijfAsync(serieMap, kort, new(d.Seizoen!.Value, d.Aflevering!.Value),
                SpeelAdres.Maak(jellyfin, d.MessageId, geheim), ct).ConfigureAwait(false);
        }

        return nieuw + await PakkettenAsync(client, serieMap, jellyfin, geheim, spots, ct).ConfigureAwait(false);
    }

    public static async Task<int> PakkettenAsync(NzbClient client, string serieMap, string jellyfin, string geheim,
        IEnumerable<AfleveringSpot> spots, CancellationToken ct)
    {
        var kort = Path.GetFileName(serieMap).Split(" [")[0];
        var nieuw = 0;
        // Per seizoen het beste pakket; alleen de bestandsnamen worden gelezen, er wordt niets gedownload.
        foreach (var seizoen in spots.Where(s => s.Seizoen is not null && s.Aflevering is null).GroupBy(s => s.Seizoen))
        {
            var pakket = seizoen.OrderBy(Rang).First();
            try
            {
                foreach (var naam in await BestandenAsync(client, pakket.MessageId, ct).ConfigureAwait(false))
                {
                    if (SerieNamen.Lees(naam, pakket.Titel) is not { } a) continue;
                    nieuw += await SchrijfAsync(serieMap, kort, a, SpeelAdres.Maak(jellyfin, pakket.MessageId, geheim, naam), ct).ConfigureAwait(false);
                }
            }
            catch (System.Exception e) when (e is NzbFout or HttpRequestException)
            {
                // Een onleesbaar pakket mag de rest van de serie niet tegenhouden.
            }
        }

        return nieuw;
    }

    private static async Task<IEnumerable<string>> BestandenAsync(NzbClient client, string messageId, CancellationToken ct)
    {
        var nzb = await client.HaalNzbAsync(messageId, ct).ConfigureAwait(false);
        var namen = (await client.NzbBestandenAsync(nzb.Id, ct).ConfigureAwait(false)).Where(SerieAdressen.IsVideo).ToList();
        return namen.Count > 0 ? namen
            : (await client.ArchiefAsync(nzb.Id, ct).ConfigureAwait(false))?.Where(SerieAdressen.IsVideo).ToList() ?? [];
    }

    private static async Task<int> SchrijfAsync(string serieMap, string kort, Aflevering a, string adres, CancellationToken ct)
    {
        var seizoen = $"Season {a.Seizoen:00}";
        var bestand = $"{kort} S{a.Seizoen:00}E{a.Nummer:00}";
        // Bestaat hij al (ook handmatig toegevoegd), dan blijft hij zoals hij is.
        if (File.Exists(Path.Combine(serieMap, seizoen, bestand + ".strm"))) return 0;
        await StrmSchrijver.SchrijfAsync(serieMap, seizoen, bestand, adres, ct).ConfigureAwait(false);
        return 1;
    }
}
