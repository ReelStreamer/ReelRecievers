using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

public sealed class SyncTaak(IApplicationPaths paden, ILibraryMonitor monitor, ILibraryManager bibliotheek, IFileSystem bestanden, DatabaseOnderhoud onderhoud, ILogger<SyncTaak> log) : IScheduledTask
{
    public string Name => "ReelStreamer: films en series synchroniseren";
    public string Key => "JellyfinReelRecieverSync";
    public string Description => "Haalt eerst de catalogus op en meldt daarna alleen gewijzigde mappen aan Jellyfin.";
    public string Category => "ReelStreamer";

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger },
         new TaskTriggerInfo { Type = TaskTriggerInfoType.IntervalTrigger, IntervalTicks = TimeSpan.FromMinutes(15).Ticks }];

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance;
        if (plugin == null) return;
        var c = plugin.Configuration;
        if (!c.AlleFilms && !c.AlleSeries) return;
        TaakHulp.Controleer(plugin);
        onderhoud.StartZoNodig();
        var taken = new List<(bool Series, string Map, int Max, SyncDatabase Db)>();
        var fouten = new List<Exception>();
        void VoegToe(bool series, string map, int max)
        {
            var bron = new { c.ServerUrl, c.Gebruiker, c.ApiSleutel, series, map, max, c.JellyfinAdres };
            var pad = Path.Combine(paden.DataPath, "reelreciever-sync.db");
            taken.Add((series, map, max, new SyncDatabase(pad, bron, map)));
        }
        try
        {
            if (c.AlleSeries) VoegToe(true, c.Seriemap, c.MaxSeries);
            if (c.AlleFilms) VoegToe(false, c.Filmmap, c.MaxFilms);
            foreach (var (series, map, max, db) in taken)
            {
                try
                {
                    var klok = Stopwatch.StartNew();
                    using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
                    var aantal = await db.SynchroniseerAsync(client, series, max, cancellationToken).ConfigureAwait(false);
                    log.LogInformation("Catalogus {Soort}: {Aantal} titels, {Zip} ZIP-bestanden, {Cache} uit cache, {Api} losse metadata-items, ongewijzigd {Gelijk}, {Ms} ms",
                        series ? "series" : "films", aantal, db.Archieven, db.Gevonden, db.Opgevraagd, db.Overgeslagen, klok.ElapsedMilliseconds);
                }
                catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    fouten.Add(e);
                }
            }
            if (fouten.Count != 0) throw new AggregateException(fouten);
            log.LogInformation("Fase 2 start voor Jellyfin");
            progress.Report(50);
            for (var i = 0; i < taken.Count; i++)
            {
                var (series, map, _, db) = taken[i];
                try
                {
                    var klok = Stopwatch.StartNew();
                    var deel = new Deel(progress, i, taken.Count);
                    var aantal = await db.VerwerkAsync(map, c.JellyfinAdres, c.Geheim, monitor.ReportFileSystemChanged,
                        cancellationToken, deel).ConfigureAwait(false);
                    onderhoud.Nieuw(aantal);
                    log.LogInformation("Aangemeld bij Jellyfin: {Aantal} {Soort} in {Ms} ms",
                        aantal, series ? "series" : "films", klok.ElapsedMilliseconds);
                    deel.Report(100);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    fouten.Add(e);
                }
            }
            await MeldMappenAanAsync(taken.ConvertAll(t => t.Map), cancellationToken).ConfigureAwait(false);
            foreach (var taak in taken) LeesIn(taak.Map, cancellationToken);
            if (fouten.Count == 0 && c.AlleSeries && taken[0].Db.RuimteTekort == null)
            {
                using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
                var extra = await taken[0].Db.PakkettenAsync(client, c.Seriemap, c.JellyfinAdres, c.Geheim,
                    monitor.ReportFileSystemChanged, cancellationToken).ConfigureAwait(false);
                onderhoud.Nieuw(extra);
                log.LogInformation("Uit seizoenspakketten: {Aantal} nieuwe afleveringen", extra);
            }
        }
        finally
        {
            foreach (var taak in taken)
            {
                if (taak.Db.RuimteTekort is { } map)
                    log.LogWarning("Synchronisatie beperkt voor {Map} om 10% vrij te houden. Oudere titels wachten op ruimte.", map);
                taak.Db.Dispose();
            }
        }
        if (fouten.Count != 0) throw new AggregateException(fouten);
    }

    private void LeesIn(string map, CancellationToken ct)
    {
        var klok = Stopwatch.StartNew();
        var aantal = Inlezer.Vul(bibliotheek, bestanden, map, ct);
        if (aantal == 0) return;
        log.LogInformation("In porties ingelezen: {Aantal} titels uit {Map} in {Ms} ms", aantal, map, klok.ElapsedMilliseconds);
        monitor.ReportFileSystemChanged(map);
    }

    // Een map die net aan een bibliotheek is toegevoegd, kent Jellyfin pas na een volledige scan; tot dan gaan alle
    // meldingen daarvoor verloren. Pas na het vullen: Jellyfin slaat een lege bibliotheekmap over.
    private async Task MeldMappenAanAsync(List<string> mappen, CancellationToken ct)
    {
        var onbekend = mappen.FindAll(m => bibliotheek.FindByPath(m, true) == null);
        if (onbekend.Count == 0) return;
        log.LogInformation("Nieuwe bibliotheekmap aanmelden: {Mappen}", string.Join(", ", onbekend));
        await bibliotheek.ValidateTopLibraryFolders(ct).ConfigureAwait(false);
        foreach (var map in onbekend)
        {
            if (bibliotheek.FindByPath(map, true) == null)
                log.LogWarning("{Map} hoort bij geen enkele Jellyfin-bibliotheek; voeg hem daar toe.", map);
            else
                monitor.ReportFileSystemChanged(map);
        }
    }

    private sealed class Deel(IProgress<double> totaal, int index, int aantal) : IProgress<double>
    {
        public void Report(double waarde) => totaal.Report(50 + (100 * index + waarde) / (2 * aantal));
    }
}
