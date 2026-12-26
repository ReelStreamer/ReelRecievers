using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public class VastlopersTests
{
    private static readonly DateTimeOffset Nu = new(2026, 12, 26, 22, 0, 0, TimeSpan.Zero);
    private string _map = "";
    [SetUp] public void Begin() => _map = Directory.CreateTempSubdirectory("vast").FullName;
    [TearDown] public void Eind() => Directory.Delete(_map, true);

    [Test]
    public void Na_drie_pogingen_overslaan_en_na_een_dag_en_dan_elke_week_opnieuw()
    {
        using var p = new Pogingen(Path.Combine(_map, "p.db"));
        var id = Guid.NewGuid();
        var geen = new Dictionary<Guid, string>();
        (int, int) Tel(string? bewaard, double dag)
        {
            var (o, n) = p.Tel(bewaard is null ? geen : new() { [id] = bewaard }, Nu.AddDays(dag));
            return (o.Count, n.Count);
        }
        Assert.That(Tel("0", 0), Is.EqualTo((0, 0)), "net gezien is geen poging");
        Assert.That(Tel("0", 0), Is.EqualTo((0, 0)), "niet geprobeerd telt niet");
        Assert.That(Tel("1", 0), Is.EqualTo((0, 0)));
        Assert.That(Tel("2", 0), Is.EqualTo((0, 0)));
        Assert.That(Tel("3", 0), Is.EqualTo((1, 0)), "derde poging");
        Assert.That(Tel(null, 0.9), Is.EqualTo((0, 0)), "eerst een dag rust");
        Assert.That(Tel(null, 1.1), Is.EqualTo((0, 1)), "dan opnieuw");
        foreach (var b in new[] { "4", "5" }) Assert.That(Tel(b, 1.2), Is.EqualTo((0, 0)));
        Assert.That(Tel("6", 1.3), Is.EqualTo((1, 0)));
        Assert.That(Tel(null, 5), Is.EqualTo((0, 0)), "nu een week rust");
        Assert.That(Tel(null, 8.5), Is.EqualTo((0, 1)));
        Assert.That(Tel(null, 8.6), Is.EqualTo((0, 0)), "gelukt: vergeten");
        Assert.That(Tel("7", 8.7), Is.EqualTo((0, 0)), "begint weer bij nul");
    }

    [Test]
    public async Task Alleen_eigen_titels_krijgen_een_datum()
    {
        var films = Path.Combine(_map, "films");
        var items = new[] { "films/a", "films/b", "films2/c" }.Select(n => new Movie { Id = Guid.NewGuid(), Path = Path.Combine(_map, n.Replace('/', Path.DirectorySeparatorChar)) }).ToList();
        items[1].DateLastRefreshed = Nu.UtcDateTime;
        var bewaard = new List<Guid>();
        var bibliotheek = InlezerTests.Nep.Maak<ILibraryManager>((naam, a) => naam switch
        {
            "GetItemById" => items.FirstOrDefault(i => i.Id == (Guid)a[0]!),
            "UpdateItemAsync" => Bewaar((BaseItem)a[0]!),
            _ => throw new NotSupportedException(naam)
        });
        Task Bewaar(BaseItem i) { bewaard.Add(i.Id); return Task.CompletedTask; }
        for (var ronde = 0; ronde < 4; ronde++)
        {
            Database(items, ronde);
            Assert.That(bewaard, Is.Empty);
            await Vastlopers.VerwerkAsync(bibliotheek, _map, [films], Nu, NullLogger.Instance, CancellationToken.None);
        }
        Assert.That(bewaard, Is.EqualTo(new[] { items[0].Id }));
        Assert.That(items[0].DateLastRefreshed, Is.EqualTo(Nu.UtcDateTime));
        Assert.That(items[2].DateLastRefreshed, Is.EqualTo(DateTime.MinValue), "andere map blijft van Jellyfin");
    }

    private void Database(List<Movie> items, int ronde)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_map, "jellyfin.db")};Pooling=False");
        db.Open();
        using var c = db.CreateCommand();
        c.CommandText = "DROP TABLE IF EXISTS BaseItems; CREATE TABLE BaseItems(Id TEXT, Type TEXT, Path TEXT, DateLastRefreshed TEXT, DateLastSaved TEXT)";
        c.ExecuteNonQuery();
        foreach (var i in items)
        {
            using var v = db.CreateCommand();
            v.CommandText = "INSERT INTO BaseItems VALUES($i, 'MediaBrowser.Controller.Entities.Movies.Movie', $p, $r, $s)";
            v.Parameters.AddWithValue("$i", i.Id.ToString().ToUpperInvariant());
            v.Parameters.AddWithValue("$p", i.Path);
            v.Parameters.AddWithValue("$r", i.DateLastRefreshed == DateTime.MinValue ? DBNull.Value : "2026-12-26 21:00:00");
            v.Parameters.AddWithValue("$s", $"2026-12-26 21:0{ronde}:00");
            v.ExecuteNonQuery();
        }
    }
}
