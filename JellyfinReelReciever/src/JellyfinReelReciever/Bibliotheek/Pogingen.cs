using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>
/// Telt hoe vaak Jellyfin een titel vergeefs probeerde. Na drie keer mag hij worden overgeslagen; na een dag, en daarna
/// elke week, krijgt hij weer drie kansen.
/// </summary>
public sealed class Pogingen : IDisposable
{
    public const int Max = 3;
    private readonly SqliteConnection _db;

    public Pogingen(string pad)
    {
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = pad, Pooling = false }.ToString());
        _db.Open();
        Doe("CREATE TABLE IF NOT EXISTS pogingen(id TEXT PRIMARY KEY, bewaard TEXT, aantal INTEGER, ronde INTEGER, tot INTEGER)");
    }

    /// <param name="open">Titels die nog niet klaar zijn, met het moment waarop Jellyfin ze het laatst bewaarde. Elke poging verandert dat.</param>
    /// <returns>Wat nu overgeslagen mag worden, en wat opnieuw geprobeerd mag worden.</returns>
    public (List<Guid> Overslaan, List<Guid> Opnieuw) Tel(IReadOnlyDictionary<Guid, string> open, DateTimeOffset nu)
    {
        var bekend = Lees();
        var overslaan = new List<Guid>();
        var opnieuw = new List<Guid>();
        using var t = _db.BeginTransaction();
        foreach (var (id, bewaard) in open)
        {
            // De eerste keer is nog geen poging: de titel kan ook net zijn aangemaakt.
            var r = bekend.TryGetValue(id, out var oud) ? oud : new Rij(bewaard, 0, 0, null);
            var aantal = r.Bewaard == bewaard ? r.Aantal : r.Aantal + 1;
            if (aantal < Max) { Zet(id, new(bewaard, aantal, r.Ronde, null)); continue; }
            overslaan.Add(id);
            Zet(id, new(bewaard, 0, r.Ronde + 1, nu.AddDays(r.Ronde == 0 ? 1 : 7).ToUnixTimeSeconds()));
        }
        foreach (var (id, r) in bekend.Where(b => !open.ContainsKey(b.Key)))
        {
            if (r.Tot is null) Doe("DELETE FROM pogingen WHERE id = $id", ("$id", id.ToString()));     // alsnog gelukt
            else if (r.Tot <= nu.ToUnixTimeSeconds()) { opnieuw.Add(id); Zet(id, r with { Tot = null }); }
        }
        t.Commit();
        return (overslaan, opnieuw);
    }

    public void Dispose() => _db.Dispose();

    private Dictionary<Guid, Rij> Lees()
    {
        var uit = new Dictionary<Guid, Rij>();
        using var c = _db.CreateCommand();
        c.CommandText = "SELECT id, bewaard, aantal, ronde, tot FROM pogingen";
        using var r = c.ExecuteReader();
        while (r.Read()) uit[Guid.Parse(r.GetString(0))] = new(r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.IsDBNull(4) ? null : r.GetInt64(4));
        return uit;
    }

    private void Zet(Guid id, Rij r) => Doe("INSERT OR REPLACE INTO pogingen VALUES($id, $b, $a, $r, $t)",
        ("$id", id.ToString()), ("$b", r.Bewaard), ("$a", r.Aantal), ("$r", r.Ronde), ("$t", r.Tot ?? (object)DBNull.Value));

    private void Doe(string sql, params (string Naam, object Waarde)[] waarden)
    {
        using var c = _db.CreateCommand();
        c.CommandText = sql;
        foreach (var (naam, waarde) in waarden) c.Parameters.AddWithValue(naam, waarde);
        c.ExecuteNonQuery();
    }

    private sealed record Rij(string Bewaard, int Aantal, int Ronde, long? Tot);
}
