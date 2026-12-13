using System;
using System.Globalization;
using System.IO;
using JellyfinNZBReciever.Nzb;
using SkiaSharp;

namespace JellyfinNZBReciever.Intro;

/// <summary>Wat er vast op het scherm staat.</summary>
public sealed record Beeld(string Titel, string? Poster);

/// <summary>Tekent één beeld: poster, titel en de vier stappen met een voortgangsbalk (1280x720).</summary>
public sealed partial class Tekenaar : IDisposable
{
    private static readonly SKColor Oranje = new(0xF5, 0x9E, 0x0B);
    private static readonly SKColor Groen = new(0x4A, 0xDE, 0x80);
    private static readonly SKColor Grijs = new(0x6B, 0x72, 0x80);
    private static readonly string[] Stappen = ["Downloaden", "Repareren", "Uitpakken", "Afspelen"];

    private readonly SKTypeface _gewoon;
    private readonly SKTypeface _vet;
    private readonly SKBitmap? _poster;
    private readonly string _titel;

    public Tekenaar(Beeld beeld, string lettertype)
    {
        _titel = beeld.Titel;
        _gewoon = SKTypeface.FromFile(lettertype);
        var vet = lettertype.Replace("DejaVuSans.ttf", "DejaVuSans-Bold.ttf").Replace("arial.ttf", "arialbd.ttf");
        _vet = SKTypeface.FromFile(File.Exists(vet) ? vet : lettertype);
        _poster = beeld.Poster is not null && File.Exists(beeld.Poster) ? SKBitmap.Decode(beeld.Poster) : null;
    }

    public byte[] Teken(Stand stand)
    {
        using var vlak = SKSurface.Create(new SKImageInfo(1280, 720));
        var doek = vlak.Canvas;
        Achtergrond(doek);
        var x = _poster is null ? 90f : 525f;
        Tekst(doek, _titel, x, 265, 38, _vet, SKColors.White, 1230 - x);
        Tekst(doek, stand.Mislukt ? "Helaas…" : stand.Klaar ? "De film start" : "Wordt voorbereid…", x, 315, 30, _vet, Oranje, 1230 - x);

        var actief = stand.Klaar ? 3 : stand.Detail?.Fase switch { "downloaden" or "wachten" => 0, "herstellen" => 1, "uitpakken" => 2, _ => -1 };
        var y = 360f;
        if (actief < 0)
        {
            y = Alinea(doek, stand.Regel, x, y, SKColors.White);
        }
        else
        {
            if (!stand.Klaar) y = Alinea(doek, "⚠ " + Teksten.Gecomprimeerd, x, y, Oranje) + 10;
            for (var i = 0; i < Stappen.Length; i++) y = Stap(doek, i, actief, stand.Detail, x, y);
        }

        if (stand.Wachtwoord && !stand.Klaar) Alinea(doek, Teksten.Wachtwoord, x, y + 8, SKColors.White);

        using var plaatje = vlak.Snapshot();
        using var data = plaatje.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }

    private float Stap(SKCanvas doek, int i, int actief, DownloadStatus? s, float x, float y)
    {
        var kleur = i < actief ? Groen : i == actief ? Oranje : Grijs;
        using var verf = new SKPaint { Color = kleur, IsAntialias = true, StrokeWidth = 2.5f, Style = SKPaintStyle.Stroke };
        if (i < actief)
        {
            doek.DrawLine(x, y - 7, x + 4, y - 2, verf);
            doek.DrawLine(x + 4, y - 2, x + 13, y - 13, verf);
        }
        else
        {
            if (i == actief) verf.Style = SKPaintStyle.Fill;
            doek.DrawCircle(x + 6, y - 6, 5, verf);
        }

        var breed = Tekst(doek, Stappen[i], x + 20, y, 18, _gewoon, kleur, 300);
        var uitleg = Teksten.Uitleg(i, actief, s);
        var erbij = uitleg.Length > 0 ? "— " + uitleg : string.Empty;
        Tekst(doek, erbij, x + 28 + breed, y, 18, _gewoon, new SKColor(0xD1, 0xD5, 0xDB), 1230 - x - breed - 28);
        if (i != actief || s is not { Totaal: > 0 }) return y + 34;

        using var balk = new SKPaint { Color = new SKColor(0x33, 0x41, 0x55), IsAntialias = true };
        var vol = 1230 - 90 - x + 30;
        doek.DrawRoundRect(x, y + 14, vol, 7, 3, 3, balk);
        balk.Color = Oranje;
        doek.DrawRoundRect(x, y + 14, vol * Math.Clamp((float)s.Gedaan / s.Totaal, 0, 1), 7, 3, 3, balk);
        return y + 52;
    }

    // Langere meldingen over meer regels; geeft de hoogte voor wat eronder komt.
    private float Alinea(SKCanvas doek, string tekst, float x, float y, SKColor kleur)
    {
        using var font = new SKFont(_gewoon, 18);
        foreach (var regel in Teksten.Regels(tekst, 1230 - x, t => font.MeasureText(t)))
        {
            Tekst(doek, regel, x, y, 18, _gewoon, kleur, 1230 - x);
            y += 26;
        }

        return y + 8;
    }

    private void Achtergrond(SKCanvas doek)
    {
        doek.Clear(new SKColor(0x11, 0x18, 0x27));
        if (_poster is null) return;
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        using var bron = SKImage.FromBitmap(_poster);
        var hoog = 1280f * _poster.Height / _poster.Width;
        using var waas = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(28, 28, SKShaderTileMode.Clamp) };
        doek.DrawImage(bron, SKRect.Create(0, (720 - hoog) / 2, 1280, hoog), sampling, waas);
        using var donker = new SKPaint { Color = new SKColor(0, 0, 0, 165) };
        doek.DrawRect(0, 0, 1280, 720, donker);
        var breed = Math.Min(430f, 620f * _poster.Width / _poster.Height);
        doek.DrawImage(bron, SKRect.Create(45, 50, breed, breed * _poster.Height / _poster.Width), sampling, null);
    }

    // Tekent de tekst, zo nodig verkleind tot hij past, en geeft de breedte terug.
    private static float Tekst(SKCanvas doek, string tekst, float x, float y, float grootte, SKTypeface letter, SKColor kleur, float ruimte)
    {
        using var font = new SKFont(letter, grootte);
        var breed = font.MeasureText(tekst);
        if (breed > ruimte && breed > 0) font.Size = grootte * ruimte / breed;
        using var verf = new SKPaint { Color = kleur, IsAntialias = true };
        doek.DrawText(tekst, x, y, font, verf);
        return Math.Min(breed, ruimte);
    }

    public void Dispose()
    {
        _gewoon.Dispose();
        _vet.Dispose();
        _poster?.Dispose();
    }
}
