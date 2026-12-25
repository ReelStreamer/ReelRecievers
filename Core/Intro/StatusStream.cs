using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Intro;

/// <summary>De stand van het voorbereiden. Klaar = de film kan beginnen; Mislukt = ophouden.</summary>
public sealed record Stand(string Regel, bool Klaar = false, bool Mislukt = false, Nzb.DownloadStatus? Detail = null, bool Wachtwoord = false);

/// <summary>Een live HLS-video met de voortgang. Hij eindigt zodra de film kan beginnen, dan gaat de speler door.</summary>
public static class StatusStream
{
    private static readonly ConcurrentDictionary<string, (CancellationTokenSource Grens, Task Werk)> Lopend = new();
    private static readonly string[] Lettertypen =
    [
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ];

    public static string? Lettertype() => Array.Find(Lettertypen, File.Exists);

    public static string Afspeellijst(string map) => Path.Combine(map, "status.m3u8");

    /// <summary>Start de video als hij nog niet loopt en wacht tot het eerste stukje er is.</summary>
    public static async Task StartAsync(string ffmpeg, string map, Beeld beeld, Func<CancellationToken, Task<Stand>> stand, CancellationToken ct,
        Func<CancellationToken, Task<IReadOnlyList<Tip>>>? tips = null)
    {
        var grens = new CancellationTokenSource(TimeSpan.FromHours(1));
        if (Lopend.TryAdd(map, (grens, Task.CompletedTask)))
        {
            if (Directory.Exists(map)) Directory.Delete(map, true);
            Directory.CreateDirectory(map);
            var proces = Process.Start(Opdracht(ffmpeg, map)) ?? throw new IOException("ffmpeg start niet.");
            Lopend[map] = (grens, Task.Run(() => VolgAsync(proces, map, beeld, stand, tips, grens), CancellationToken.None));
        }

        for (var i = 0; i < 100 && !File.Exists(Afspeellijst(map)); i++) await Task.Delay(100, ct).ConfigureAwait(false);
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
        try
        {
            using var tekenaar = new Tekenaar(beeld, Lettertype()!);
            var uit = proces.StandardInput.BaseStream;
            var plaatje = tekenaar.Teken(new(Teksten.Laden));
            var vraag = stand(grens.Token);
            var klok = Stopwatch.StartNew();
            var einde = TimeSpan.MaxValue;
            var laatste = new Stand(Teksten.Laden);
            var wissel = new Tipwissel(tekenaar, tips);
            for (long nr = 0; !proces.HasExited && klok.Elapsed < einde; nr++)
            {
                var beeldNu = wissel.Beeld(laatste, klok.Elapsed, grens.Token) ?? plaatje;
                await uit.WriteAsync(beeldNu, 0, beeldNu.Length, grens.Token).ConfigureAwait(false);
                await uit.FlushAsync(grens.Token).ConfigureAwait(false);
                if (einde == TimeSpan.MaxValue && vraag.IsCompleted)
                {
                    var nu = await vraag.ConfigureAwait(false);
                    laatste = nu;
                    plaatje = tekenaar.Teken(nu);
                    // Klaar of mislukt: nog even laten lezen, dan stoppen.
                    if (nu.Klaar || nu.Mislukt) einde = klok.Elapsed + TimeSpan.FromSeconds(nu.Mislukt ? 8 : 3);
                    else
                    {
                        vraag = Later(stand, grens.Token);
                    }
                }

                var wacht = TimeSpan.FromMilliseconds(200 * (nr + 1)) - klok.Elapsed;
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
            Lopend.TryRemove(map, out _);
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
                     "-re", "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo", "-shortest",
                     "-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency", "-pix_fmt", "yuv420p", "-r", "30", "-g", "30",
                     "-c:a", "aac", "-b:a", "64k",
                     // Kleine segmenten: de speler hoeft minder te bufferen voor het eerste beeld.
                     "-f", "hls", "-hls_time", "1", "-hls_list_size", "0", "-hls_playlist_type", "event",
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
