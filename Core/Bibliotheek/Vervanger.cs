using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Is de release van een film niet meer compleet, dan speelt een andere release van dezelfde film.</summary>
public static class Vervanger
{
    private const int MaxPogingen = 10;
    private static readonly ConcurrentDictionary<string, string> Vervangen = new();
    private static readonly ConcurrentDictionary<string, bool> Goedgekeurd = new();

    private static readonly ConcurrentDictionary<string, bool> Gekozen = new();
    private static ReleaseVoorkeur _voorkeur = new();

    /// <summary>Welke versie de voorkeur heeft; bij een andere keuze worden alle films opnieuw bekeken.</summary>
    public static ReleaseVoorkeur Voorkeur
    {
        get => _voorkeur;
        set
        {
            if (value == _voorkeur) return;
            _voorkeur = value;
            Gekozen.Clear();
            Vervangen.Clear();
            SpeelAdressen.Vergeet();
        }
    }

    /// <summary>De spot die nu voor deze film gebruikt wordt.</summary>
    public static string Voor(string id) => Vervangen.GetValueOrDefault(id, id);

    public static async Task<NzbAntwoord> KiesAsync(NzbClient client, string id, string? bestand, CancellationToken ct)
    {
        // Een aflevering hoort bij de bestandsnamen van haar eigen pakket: daar valt niets te wisselen.
        if (bestand is not null) return await client.HaalNzbAsync(Voor(id), ct).ConfigureAwait(false);

        await PasVoorkeurToeAsync(client, id, ct).ConfigureAwait(false);
        NzbAntwoord nzb;
        try
        {
            nzb = await client.HaalNzbAsync(Voor(id), ct).ConfigureAwait(false);
        }
        catch (NzbFout) when (Voor(id) != id)
        {
            // De voorkeursversie is niet op te halen: dan een andere, ook de oorspronkelijke.
            if (await ZoekAsync(client, id, null, ct).ConfigureAwait(false) is { } ander) return ander;
            throw;
        }

        if (Goedgekeurd.ContainsKey(nzb.Id)) return nzb;

        try
        {
            // Een download mislukt pas halverwege als er delen ontbreken: daarom eerst controleren.
            if (await client.DirectTeStreamenAsync(nzb.Id, null, ct).ConfigureAwait(false)
                || await client.ControleerAsync(nzb.Id, ct).ConfigureAwait(false) is not { Compleet: false })
            {
                Goedgekeurd[nzb.Id] = true;
                return nzb;
            }
        }
        catch (NzbFout)
        {
            if (await ZoekAsync(client, id, nzb.Id, ct).ConfigureAwait(false) is { } ander) return ander;
            throw;
        }

        return await ZoekAsync(client, id, nzb.Id, ct).ConfigureAwait(false)
            ?? throw new NzbFout("Deze film staat niet meer compleet op de newsserver.");
    }

    /// <summary>Eén keer per film: de versie nemen die het best bij de voorkeur past.</summary>
    private static async Task PasVoorkeurToeAsync(NzbClient client, string id, CancellationToken ct)
    {
        var voorkeur = _voorkeur;
        if (!voorkeur.Ingesteld || Gekozen.ContainsKey(id)) return;
        var beste = (await VolgordeAsync(client, id, voorkeur, ct).ConfigureAwait(false))[0];
        if (voorkeur == _voorkeur && Gekozen.TryAdd(id, true) && beste != id) Vervangen.TryAdd(id, beste);
    }

    /// <summary>Alle versies van dezelfde film, beste eerst; de film zelf staat er altijd tussen.</summary>
    private static async Task<List<string>> VolgordeAsync(NzbClient client, string id, ReleaseVoorkeur voorkeur, CancellationToken ct)
    {
        var anderen = (await client.VersiesAsync(id, ct).ConfigureAwait(false)).Where(v => v.MessageId != id).ToList();
        if (anderen.Count == 0) return [id];
        // De lijst bevat de film zelf niet; zijn titel staat wel in de lijst van een andere versie.
        var zelf = (await client.VersiesAsync(anderen[0].MessageId, ct).ConfigureAwait(false)).FirstOrDefault(v => v.MessageId == id);
        if (zelf is null) return [id, .. anderen.Select(v => v.MessageId)];
        var zelfde = anderen.Where(v => ReleaseVoorkeur.ZelfdeNaam(v.Titel, zelf.Titel)).Prepend(zelf);
        return (voorkeur.Ingesteld ? voorkeur.Sorteer(zelfde) : zelfde).Select(v => v.MessageId).ToList();
    }

    private static async Task<NzbAntwoord?> ZoekAsync(NzbClient client, string id, string? nzbId, CancellationToken ct)
    {
        var huidig = Voor(id);
        var voorkeur = _voorkeur;
        var versies = await VolgordeAsync(client, id, voorkeur, ct).ConfigureAwait(false);
        if (!voorkeur.Ingesteld && nzbId is not null
            && (await client.ControleerAsync(nzbId, ct).ConfigureAwait(false))?.Alternatief is { } beste && versies.Remove(beste.MessageId))
        {
            versies.Insert(0, beste.MessageId);
        }

        // De oorspronkelijke versie krijgt altijd een kans: een voorkeur mag een film niet onspeelbaar maken.
        foreach (var kandidaat in versies.Where(k => k != huidig).Take(MaxPogingen).Append(id).Where(k => k != huidig).Distinct())
        {
            try
            {
                var nzb = await client.HaalNzbAsync(kandidaat, ct).ConfigureAwait(false);
                if (await client.ControleerAsync(nzb.Id, ct).ConfigureAwait(false) is not { Compleet: true }) continue;
                await client.DirectTeStreamenAsync(nzb.Id, null, ct).ConfigureAwait(false);
                Vervangen[id] = kandidaat;
                Goedgekeurd[nzb.Id] = true;
                return nzb;
            }
            catch (NzbFout)
            {
                // Ook deze niet: de volgende proberen.
            }
        }

        return null;
    }
}
