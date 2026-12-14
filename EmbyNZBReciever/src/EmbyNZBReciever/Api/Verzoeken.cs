using System.Collections.Generic;
using MediaBrowser.Model.Services;

namespace EmbyNZBReciever.Api;

[Route("/EmbyNZBReciever/Speel", "GET,HEAD")]
public class Speel
{
    public string Id { get; set; } = string.Empty;

    public string? K { get; set; }

    public string? Bestand { get; set; }
}

[Route("/EmbyNZBReciever/Test", "GET")]
public class Test
{
}

[Route("/EmbyNZBReciever/Search", "GET")]
public class Zoek
{
    public string? Q { get; set; }

    public string? Soort { get; set; }
}

[Route("/EmbyNZBReciever/Poster", "GET")]
public class Poster
{
    public string Id { get; set; } = string.Empty;
}

[Route("/EmbyNZBReciever/Add", "POST")]
public class Toevoeg
{
    public string MessageId { get; set; } = string.Empty;

    public string Titel { get; set; } = string.Empty;

    public string? Soort { get; set; }
}

public class Antwoord
{
    public bool Klaar { get; set; }

    public string Melding { get; set; } = string.Empty;
}

public class Treffer
{
    public string MessageId { get; set; } = string.Empty;

    public string Titel { get; set; } = string.Empty;

    public long Grootte { get; set; }

    public int Versies { get; set; }

    public string? Naam { get; set; }

    public int? Jaar { get; set; }
}

public class Treffers
{
    public int Totaal { get; set; }

    public List<Treffer> Films { get; set; } = [];
}
