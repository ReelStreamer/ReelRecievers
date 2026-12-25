using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

// Het overzicht wacht niet op de netwerkverbinding. Bij snel bladeren krijgen de laatste pagina's voorrang.
public sealed class OverzichtPosters(ILibraryManager library, ILibraryMonitor monitor, IApplicationPaths paths,
    ILogger<OverzichtPosters> log) : BackgroundService, IAsyncResultFilter
{
    private Verbinding? verbinding;
    private NzbClient? client;
    private DateTime geldig;

    public override void Dispose()
    {
        base.Dispose();
        client?.Dispose();
    }

    private readonly Channel<Guid> rij = Channel.CreateBounded<Guid>(new BoundedChannelOptions(256)
        { FullMode = BoundedChannelFullMode.DropOldest });

    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult resultaat)
        {
            IEnumerable<BaseItemDto>? items = resultaat.Value switch
            {
                QueryResult<BaseItemDto> lijst => lijst.Items,
                IEnumerable<BaseItemDto> reeks => reeks,
                BaseItemDto item => [item],
                _ => null
            };
            if (items != null)
                foreach (var item in items.Take(200))
                    if (item.Type.ToString() is "Movie" or "Series" && item.ImageTags?.ContainsKey(ImageType.Primary) != true)
                        rij.Writer.TryWrite(item.Id);
        }
        return next();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var recent = new Dictionary<Guid, DateTime>();
        await foreach (var id in rij.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (recent.TryGetValue(id, out var tot) && tot > DateTime.UtcNow) continue;
            if (recent.Count >= 4096) recent.Clear();
            recent[id] = DateTime.UtcNow.AddMinutes(30);
            try
            {
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                stop.CancelAfter(TimeSpan.FromSeconds(15));
                await VulAsync(id, stop.Token).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                geldig = default;
                log.LogDebug("Poster niet beschikbaar voor {Id}: {Type}", id, e.GetType().Name);
            }
        }
    }

    private async Task VulAsync(Guid id, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        var item = library.GetItemById(id);
        if (c == null || item == null || string.IsNullOrEmpty(item.Path) || item.HasImage(ImageType.Primary, 0)) return;
        var serie = item is MediaBrowser.Controller.Entities.TV.Series;
        if (serie ? !c.AlleSeries : !c.AlleFilms) return;
        var map = serie ? c.Seriemap : c.Filmmap;
        var pad = serie ? item.Path : Path.GetDirectoryName(item.Path);
        if (string.IsNullOrEmpty(map) || string.IsNullOrEmpty(pad) || !Directory.Exists(pad) ||
            Path.GetRelativePath(map, pad) != Path.GetFileName(pad)) return;
        if (Directory.EnumerateFiles(pad, "poster.*").Any())
        {
            monitor.ReportFileSystemChanged(pad);
            return;
        }
        var spot = serie ? SerieSpot(pad) : (await SpeelVerwijzing.LeesAsync(item.Path).ConfigureAwait(false))?.Id;
        if (string.IsNullOrWhiteSpace(spot)) return;
        var instellingen = new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel);
        if (client == null || verbinding != instellingen || geldig < DateTime.UtcNow)
        {
            client?.Dispose();
            verbinding = instellingen;
            client = new NzbClient(instellingen);
            geldig = DateTime.UtcNow.AddMinutes(10);
        }
        if (await SyncDatabase.VulPosterAsync(map, Path.GetFileName(pad), spot, client, ct).ConfigureAwait(false))
        {
            monitor.ReportFileSystemChanged(pad);
            log.LogInformation("Overzichtsposter toegevoegd voor {Id}", id);
        }
    }

    private string? SerieSpot(string pad)
    {
        var sleutel = Path.Combine(pad, AlleSeries.Sleutelbestand);
        if (!File.Exists(sleutel)) return null;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(paths.DataPath, "reelreciever-sync.db"), Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT json_extract(data,'$.Id') FROM verwerkt WHERE naam=$key AND json_extract(data,'$.Naam')=$naam ORDER BY rowid DESC LIMIT 1";
        cmd.Parameters.AddWithValue("$key", File.ReadLines(sleutel).FirstOrDefault() ?? "");
        cmd.Parameters.AddWithValue("$naam", Path.GetFileName(pad));
        return cmd.ExecuteScalar() as string;
    }
}
