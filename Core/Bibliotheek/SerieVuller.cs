using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Zet de afleveringen die ReelStreamer koos in de map van één serie.</summary>
public static class SerieVuller
{
    /// <summary>Geeft het aantal nieuwe afleveringen.</summary>
    public static async Task<int> VulAsync(NzbClient client, string serieMap, string jellyfin, string geheim, CancellationToken ct)
    {
        OudeNaam.HernoemSleutels(serieMap);
        var kort = Path.GetFileName(serieMap).Split(" [")[0];
        var nieuw = 0;
        foreach (var sleutel in await File.ReadAllLinesAsync(Path.Combine(serieMap, AlleSeries.Sleutelbestand), ct).ConfigureAwait(false))
        {
            if (sleutel.Length == 0) continue;
            foreach (var a in await client.AfleveringenAsync(sleutel, ct).ConfigureAwait(false))
            {
                if (a.Seizoen is not { } seizoen || a.Aflevering is not { } nummer) continue;
                var submap = $"Season {seizoen:00}";
                var bestand = $"{kort} S{seizoen:00}E{nummer:00}";
                // Bestaat hij al (ook handmatig toegevoegd), dan blijft hij zoals hij is.
                if (File.Exists(Path.Combine(serieMap, submap, bestand + ".strm"))) continue;
                await StrmSchrijver.SchrijfAsync(serieMap, submap, bestand, SpeelAdres.Maak(jellyfin, a.MessageId, geheim, a.Bestand), ct).ConfigureAwait(false);
                nieuw++;
            }
        }

        return nieuw;
    }
}
