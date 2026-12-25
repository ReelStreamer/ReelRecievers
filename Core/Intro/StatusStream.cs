using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Intro;

/// <summary>De stand van het voorbereiden. Klaar = de film kan beginnen; Mislukt = ophouden.</summary>
public sealed record Stand(string Regel, bool Klaar = false, bool Mislukt = false, Nzb.DownloadStatus? Detail = null, bool Wachtwoord = false);

/// <summary>Een live HLS-video met de voortgang. Hij eindigt zodra de film kan beginnen, dan gaat de speler door.</summary>
public static class StatusStream
{
    private static readonly ConcurrentDictionary<string, (CancellationTokenSource Grens, Task Werk)> Lopend = new();
    private static readonly ConcurrentDictionary<string, DateTime> Bekeken = new();

    // Jellyfin geeft pas beeld als het drie stukjes van drie seconden heeft omgezet. Zoveel video staat daarom
    // meteen klaar; daarna loopt hij op echte snelheid door en blijft dit de voorsprong op de kijker.
    private static readonly TimeSpan Voorsprong = TimeSpan.FromSeconds(10.4);
    private static readonly TimeSpan Stukje = TimeSpan.FromSeconds(3.4);
    private static readonly string[] Lettertypen =
    [
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ];

    public static string? Lettertype() => Array.Find(Lettertypen, File.Exists);

    public static string Afspeellijst(string map) => Path.Combine(map, "status.m3u8");

    /// <summary>Onthoudt dat iemand de video nog leest.</summary>
    public static void Kijkt(string map) => Bekeken[map] = DateTime.UtcNow;

    /// <summary>Lopende video's die niemand meer leest.</summary>
    public static IReadOnlyList<string> Verlaten(TimeSpan stil) =>
        [.. Lopend.Keys.Where(m => !Bekeken.TryGetValue(m, out var toen) || DateTime.UtcNow - toen > stil)];

    /// <summary>Start de video als hij nog niet loopt en wacht tot de hele voorsprong er is.</summary>
    public static async Task StartAsync(string ffmpeg, string map, Beeld beeld, Func<CancellationToken, Task<Stand>> stand, CancellationToken ct,
        Func<CancellationToken, Task<IReadOnlyList<Tip>>>? tips = null)
    {
        Kijkt(map);
        var grens = new CancellationTokenSource(TimeSpan.FromHours(1));
        if (Lopend.TryAdd(map, (grens, Task.CompletedTask)))
        {
            if (Directory.Exists(map)) Directory.Delete(map, true);
            Directory.CreateDirectory(map);
            var proces = Process.Start(Opdracht(ffmpeg, map)) ?? throw new IOException("ffmpeg start niet.");
            Lopend[map] = (grens, Task.Run(() => VolgAsync(proces, map, beeld, stand, tips, grens), CancellationToken.None));
        }

        await WachtAsync(map, ct).ConfigureAwait(false);
    }

    /// <summary>Wacht (hooguit tien seconden) tot er genoeg video is om Jellyfin meteen beeld te laten geven.</summary>
    public static async Task WachtAsync(string map, CancellationToken ct)
    {
        for (var i = 0; i < 200 && !VoorsprongKlaar(map); i++) await Task.Delay(50, ct).ConfigureAwait(false);
    }

    // Ziet Jellyfins ffmpeg bij het openen te weinig stukjes, dan kijkt hij pas een heel stukje later weer.
    private static bool VoorsprongKlaar(string map)
    {
        try
        {
            if (!File.Exists(Afspeellijst(map))) return false;
            using var lezer = new StreamReader(new FileStream(Afspeellijst(map), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            var regels = lezer.ReadToEnd().Split('\n');
            return regels.Count(r => r.StartsWith("#EXTINF:", StringComparison.Ordinal)) >= Voorsprong.Ticks / Stukje.Ticks
                || regels.Any(r => r.StartsWith("#EXT-X-ENDLIST", StringComparison.Ordinal));
        }
        catch (IOException) { return false; }        // ffmpeg vervangt hem net
    }

    /// <summary>Stopt de video en het navragen (dat de download anders weer zou starten) en gooit hem weg.</summary>
    public static async Task StopAsync(string map)
    {
        if (!Lopend.TryGetValue(map, out var lopend)) return;
        await lopend.Grens.CancelAsync().ConfigureAwait(false);
        await lopend.Werk.ConfigureAwait(false);
        if (Directory.Exists(map)) Directory.Delete(map, true);
    }

    // Uit op 30 beelden per seconde: bij minder loopt Jellyfins bitrateberekening over (OverflowException).
    // Vijf beelden per seconde naar ffmpeg; de stand wordt elke twee seconden opnieuw gevraagd.
    private static async Task VolgAsync(Process proces, string map, Beeld beeld, Func<CancellationToken, Task<Stand>> stand,
        Func<CancellationToken, Task<IReadOnlyList<Tip>>>? tips, CancellationTokenSource grens)
    {
        var vraag = Task.FromResult(new Stand(Teksten.Laden));
        try
        {
            using var tekenaar = new Tekenaar(beeld, Lettertype()!);
            var uit = proces.StandardInput.BaseStream;
            var plaatje = tekenaar.Teken(new(Teksten.Laden));
            vraag = stand(grens.Token);
            var klok = Stopwatch.StartNew();
            // Alles rekent in videotijd: door de voorsprong loopt die voor op de klok.
            var einde = TimeSpan.MaxValue;
            var laatste = new Stand(Teksten.Laden);
            var wissel = new Tipwissel(tekenaar, tips);
            for (long nr = 0; !proces.HasExited && TimeSpan.FromMilliseconds(200 * nr) < einde; nr++)
            {
                var tijd = TimeSpan.FromMilliseconds(200 * nr);
                var beeldNu = wissel.Beeld(laatste, tijd, grens.Token) ?? plaatje;
                await uit.WriteAsync(beeldNu, 0, beeldNu.Length, grens.Token).ConfigureAwait(false);
                await uit.FlushAsync(grens.Token).ConfigureAwait(false);
                if (einde == TimeSpan.MaxValue && vraag.IsCompleted)
                {
                    var nu = await vraag.ConfigureAwait(false);
                    laatste = nu;
                    plaatje = tekenaar.Teken(nu);
                    // Klaar of mislukt: nog even laten lezen, dan stoppen.
                    if (nu.Klaar || nu.Mislukt) einde = tijd + TimeSpan.FromSeconds(nu.Mislukt ? 8 : 1);
                    else
                    {
                        vraag = Later(stand, grens.Token);
                    }
                }

                var wacht = tijd - Voorsprong - klok.Elapsed;
                if (wacht > TimeSpan.Zero) await Task.Delay(wacht, grens.Token).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
            // Na een uur houdt het op, of ffmpeg is weg.
        }
        finally
        {
            if (!proces.HasExited)
            {
                // Einde van de invoer: ffmpeg sluit de afspeellijst netjes af.
                proces.StandardInput.Close();
                if (!proces.WaitForExit(10000)) proces.Kill();
            }

            proces.Dispose();
            // Pas klaar als de laatste vraag klaar is: die kan een zojuist gewiste download anders weer starten.
            await grens.CancelAsync().ConfigureAwait(false);
            await vraag.ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            Lopend.TryRemove(map, out _);
            Bekeken.TryRemove(map, out _);
        }
    }

    private static async Task<Stand> Later(Func<CancellationToken, Task<Stand>> stand, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
        return await stand(ct).ConfigureAwait(false);
    }

    private static ProcessStartInfo Opdracht(string ffmpeg, string map)
    {
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, WorkingDirectory = map };
        foreach (var a in new[]
                 {
                     "-v", "error", "-probesize", "32", "-analyzeduration", "0", "-f", "image2pipe", "-framerate", "5", "-c:v", "mjpeg", "-i", "pipe:0",
                     "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo", "-shortest",
                     "-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency", "-pix_fmt", "yuv420p", "-r", "30", "-g", $"{30 * Stukje.TotalSeconds:0}",
                     // Verdelen over kernen kost hier dubbel zoveel rekentijd; op een drukke server is een kern sneller klaar.
                     "-threads", "1",
                     "-c:a", "aac", "-b:a", "64k",
                     "-f", "hls", "-hls_time", Stukje.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture), "-hls_list_size", "0", "-hls_playlist_type", "event",
                     "-hls_segment_filename", "deel%05d.ts", "status.m3u8",
                 })
        {
            #if NET
            info.ArgumentList.Add(a);
#else
            info.Arguments += "\"" + a.Replace("\"", "\\\"") + "\" ";
#endif
        }

        return info;
    }
}
