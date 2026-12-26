using System.Collections.Generic;

namespace ReelReciever.Core.Nzb;

/// <summary>Met een API-sleutel is geen naam en wachtwoord nodig.</summary>
public sealed record Verbinding(string ServerUrl, string Gebruiker, string Wachtwoord, string ApiSleutel = "");

public sealed record Spot(string MessageId, string Titel, long Grootte, int Versies);

public sealed record SpotLijst(int Totaal, List<Spot> Spots);

public sealed record FilmInfo(long TmdbId, string Titel, int? Jaar, string? Overzicht = null,
    string? Poster = null, string? Achtergrond = null, string? ImdbId = null, double? Waardering = null,
    int? Stemmen = null, string[]? Genres = null, string? Trailer = null, double? RottenTomatoes = null);

public sealed record SpotInfo(string MessageId, FilmInfo? Info);

public sealed record NzbAntwoord(string Id, string? Video, bool Wachtwoord = false);

public sealed record StreamSleutel(string Sleutel);

/// <summary>Fout met een melding die de beheerder mag zien.</summary>
public sealed class NzbFout(string melding) : System.Exception(melding);

public sealed record Weigering(bool WachtwoordNodig, string? Melding = null);

/// <summary>Speelbaar: de film kan al beginnen terwijl ReelStreamer nog downloadt en uitpakt.</summary>
public sealed record DownloadStatus(string Fase, string? Melding, string? Video, long Gedaan, long Totaal, double Snelheid, int Ontbrekend = 0, long? RestSeconden = null, long Grootte = 0, bool Speelbaar = false);

public sealed record DownloadBestand(int Nr, string Naam);

public sealed record NzbInhoud(List<NzbInhoudBestand> Bestanden);

public sealed record NzbInhoudBestand(string Naam);

public sealed record OndertitelAanbod(string? Bestand, string? Taal, string Url);

public sealed record SerieRij(string Sleutel, string Titel, int Afleveringen, int Spots, string MessageId);

public sealed record SerieLijst(int Totaal, List<SerieRij> Series);

/// <summary>De release die ReelStreamer voor een aflevering koos.</summary>
public sealed record AfleveringSpot(string MessageId, string Titel, int? Seizoen, int? Aflevering, string? Resolutie)
{
    public System.DateTimeOffset Datum { get; init; }

    /// <summary>Komt de aflevering uit een seizoenspakket: het bestand in dat pakket.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Bestand { get; init; }
}

public sealed record Trailer(string Youtube, string Titel, string Soort);

public sealed record TrailerAntwoord(List<Trailer> Trailers);

public sealed record Versie(string MessageId, string Titel = "");

/// <summary>Uitslag van de steekproef; Alternatief is de beste andere versie als er gaten zijn.</summary>
public sealed record Beschikbaarheid(bool Compleet, Versie? Alternatief = null);
