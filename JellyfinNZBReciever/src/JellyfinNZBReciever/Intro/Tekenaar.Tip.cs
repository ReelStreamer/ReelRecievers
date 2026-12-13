using System;
using SkiaSharp;

namespace JellyfinNZBReciever.Intro;

/// <summary>Het beeld met een bioscooptip; onderaan blijft de voortgang van de eigen film staan.</summary>
public sealed partial class Tekenaar
{
    public byte[] TekenTip(Tip tip, Stand stand)
    {
        using var vlak = SKSurface.Create(new SKImageInfo(1280, 720));
        var doek = vlak.Canvas;
        doek.Clear(new SKColor(0x11, 0x18, 0x27));
        var x = 90f;
        using (var poster = tip.Poster is null ? null : SKBitmap.Decode(tip.Poster))
        {
            if (poster is not null)
            {
                var breed = Math.Min(380f, 570f * poster.Width / poster.Height);
                using var bron = SKImage.FromBitmap(poster);
                doek.DrawImage(bron, SKRect.Create(60, 50, breed, breed * poster.Height / poster.Width), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), null);
                x = 500;
            }
        }

        Tekst(doek, tip.Soort, x, 120, 26, _vet, Oranje, 1220 - x);
        Tekst(doek, tip.Titel, x, 175, 40, _vet, SKColors.White, 1220 - x);
        using (var font = new SKFont(_gewoon, 20))
        {
            var y = 225f;
            var nr = 0;
            foreach (var regel in Teksten.Regels(tip.Beschrijving ?? string.Empty, 1220 - x, t => font.MeasureText(t)))
            {
                if (++nr > 10) break;
                Tekst(doek, nr == 10 ? regel + " …" : regel, x, y, 20, _gewoon, new SKColor(0xD1, 0xD5, 0xDB), 1220 - x);
                y += 30;
            }
        }

        var actief = stand.Detail?.Fase switch { "herstellen" => 1, "uitpakken" => 2, _ => 0 };
        Tekst(doek, $"{_titel} — {Stappen[actief].ToLowerInvariant()}: {Teksten.Uitleg(actief, actief, stand.Detail)}", 60, 665, 20, _gewoon, SKColors.White, 1160);
        if (stand.Detail is { Totaal: > 0 } d)
        {
            using var balk = new SKPaint { Color = new SKColor(0x33, 0x41, 0x55), IsAntialias = true };
            doek.DrawRoundRect(60, 682, 1160, 7, 3, 3, balk);
            balk.Color = Oranje;
            doek.DrawRoundRect(60, 682, 1160 * Math.Clamp((float)d.Gedaan / d.Totaal, 0, 1), 7, 3, 3, balk);
        }

        using var plaatje = vlak.Snapshot();
        using var data = plaatje.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }
}
