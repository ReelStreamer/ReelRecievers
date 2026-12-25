using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using System.IO;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Eén lokale database per Jellyfin-server. Alleen de import leest en schrijft deze tabellen.</summary>
public sealed partial class SyncDatabase : IDisposable
{
    private readonly SqliteConnection db;
    private readonly string bron;
    private readonly string? bibliotheek;
    // De server levert per bibliotheek nieuwste eerst. Bewaar ook bij onderbreking de volgorde van deze ronde.
    private long positie = -DateTime.UtcNow.Ticks;
    private bool controleerBestanden;
    private string? eerste;
    private readonly long nu = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private const int Dag = 86400;

    public int Gevonden { get; private set; }
    public int Opgevraagd { get; private set; }
    public bool Overgeslagen { get; private set; }

    public SyncDatabase(string pad, object instellingen, string? bibliotheek = null,
        Func<string, (long Grootte, long Vrij)>? meting = null)
    {
        this.bibliotheek = bibliotheek;
        datamap = Path.GetDirectoryName(Path.GetFullPath(pad))!;
        meet = meting ?? MeetSchijf;
        if (Budget(datamap) == 0) throw new IOException($"Onvoldoende ruimte voor de synchronisatiedatabase in {datamap}.");
        bron = Afdruk(instellingen);
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = pad, Pooling = false }.ToString());
        db.Open();
        using var start = db.CreateCommand();
        start.CommandText = """
            CREATE TABLE IF NOT EXISTS info(bron TEXT, id TEXT, data TEXT, tijd INTEGER, PRIMARY KEY(bron,id));
            CREATE TABLE IF NOT EXISTS wachtrij(bron TEXT, naam TEXT, data TEXT, PRIMARY KEY(bron,naam));
            CREATE TABLE IF NOT EXISTS verwerkt(bron TEXT, naam TEXT, data TEXT, PRIMARY KEY(bron,naam));
            CREATE TABLE IF NOT EXISTS posters(bron TEXT, naam TEXT, beeld BLOB, PRIMARY KEY(bron,naam));
            CREATE TABLE IF NOT EXISTS pakketten(bron TEXT, id TEXT, map TEXT, data TEXT, tijd INTEGER DEFAULT 0, PRIMARY KEY(bron,id));
            CREATE TABLE IF NOT EXISTS controle(bron TEXT PRIMARY KEY, eerste TEXT, tijd INTEGER);
            DELETE FROM info WHERE tijd < $grens;
            DELETE FROM controle WHERE tijd < $grens;
            """;
        start.Parameters.AddWithValue("$grens", nu - 7 * Dag);
        start.ExecuteNonQuery();
        start.CommandText = "SELECT COUNT(*) FROM pragma_table_info('wachtrij') WHERE name='positie'";
        if (Convert.ToInt32(start.ExecuteScalar()) == 0)
        {
            start.CommandText = "ALTER TABLE wachtrij ADD COLUMN positie INTEGER NOT NULL DEFAULT 0";
            start.ExecuteNonQuery();
        }
        start.CommandText = "CREATE INDEX IF NOT EXISTS nieuwste ON wachtrij(bron,positie)";
        start.ExecuteNonQuery();
    }

    private static string Afdruk(object waarde) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(waarde)));

    // De API heeft geen wijzigingscursor. Controleer ook oudere pagina's minstens eens per dag.
    public bool Ongewijzigd(object eerstePagina)
    {
        eerste = Afdruk(eerstePagina);
        using var check = db.CreateCommand();
        check.CommandText = "SELECT eerste FROM controle WHERE bron=$bron AND tijd>$grens";
        check.Parameters.AddWithValue("$bron", bron);

        check.Parameters.AddWithValue("$grens", nu - Dag);
        var bekend = check.ExecuteScalar() as string;
        controleerBestanden = bekend == null;
        Overgeslagen = bekend == eerste;
        return Overgeslagen;
    }

    public void Voltooid()
    {
        if (RuimteTekort != null || Overgeslagen || eerste == null) return;
        using var klaar = db.CreateCommand();
        // Een veranderde kop mag de dagelijkse controle niet uitstellen.
        klaar.CommandText = """
            INSERT INTO controle VALUES ($bron,$eerste,$nu)
            ON CONFLICT(bron) DO UPDATE SET eerste=$eerste,
                tijd=CASE WHEN tijd <= $grens THEN $nu ELSE tijd END
            """;
        klaar.Parameters.AddWithValue("$bron", bron);
        klaar.Parameters.AddWithValue("$eerste", eerste);
        klaar.Parameters.AddWithValue("$nu", nu);
        klaar.Parameters.AddWithValue("$grens", nu - Dag);
        klaar.ExecuteNonQuery();
    }



    public async Task<IReadOnlyDictionary<string, FilmInfo>> InfoAsync(NzbClient client, IEnumerable<string> ids, CancellationToken ct)
    {
        var resultaat = new Dictionary<string, FilmInfo>();
        var uniek = ids.Distinct().ToArray();
        // Alleen de HTTP-aanvragen lopen parallel. De SQLite-verbinding wordt nooit gedeeld tijdens een await.
        lock (db)
        {
            using var lees = db.CreateCommand();
            lees.CommandText = "SELECT data FROM info WHERE bron=$bron AND id=$id AND tijd>$grens";
            lees.Parameters.AddWithValue("$bron", bron);
            lees.Parameters.AddWithValue("$grens", nu - Dag);
            var id = lees.Parameters.Add("$id", SqliteType.Text);
            foreach (var sleutel in uniek)
            {
                id.Value = sleutel;
                if (lees.ExecuteScalar() is string json)
                    resultaat[sleutel] = JsonSerializer.Deserialize<FilmInfo>(json)!;
            }
            Gevonden += resultaat.Count;
            Opgevraagd += uniek.Length - resultaat.Count;
        }
        if (resultaat.Count == uniek.Length) return resultaat;
        var nieuw = await client.InfoAsync(uniek.Except(resultaat.Keys).ToArray(), ct, strikt: true).ConfigureAwait(false);
        lock (db)
        {
            using var tx = db.BeginTransaction();
            using var schrijf = db.CreateCommand();
            schrijf.Transaction = tx;
            schrijf.CommandText = "INSERT OR REPLACE INTO info VALUES ($bron,$id,$data,$nu)";
            schrijf.Parameters.AddWithValue("$bron", bron);
            schrijf.Parameters.AddWithValue("$nu", nu);
            var id = schrijf.Parameters.Add("$id", SqliteType.Text);
            var data = schrijf.Parameters.Add("$data", SqliteType.Text);
            foreach (var (sleutel, film) in nieuw)
            {
                id.Value = sleutel;
                data.Value = JsonSerializer.Serialize(film);
                schrijf.ExecuteNonQuery();
                resultaat[sleutel] = film;
            }
            tx.Commit();
        }
        return resultaat;
    }

    public void Dispose() => db.Dispose();
}
