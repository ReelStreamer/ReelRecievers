using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Intro;

/// <summary>De stand van het voorbereiden. Klaar = de film kan beginnen; Mislukt = ophouden.</summary>
public sealed record Stand(string Regel, bool Klaar = false, bool Mislukt = false);

/// <summary>Een live HLS-video met de voortgang. Hij eindigt zodra de film kan beginnen, dan gaat de speler door.</summary>
public static class StatusStream
{
    private static readonly ConcurrentDictionary<string, bool> Lopend = new();
    private static readonly string[] Lettertypen =
    [
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ];

    public static string? Lettertype() => Array.Find(Lettertypen, File.Exists);

    public static string Afspeellijst(string map) => Path.Combine(map, "status.m3u8");

    /// <summary>Start de video als hij nog niet loopt en wacht tot het eerste stukje er is.</summary>
    public static async Task StartAsync(string ffmpeg, string map, string titel, Func<CancellationToken, Task<Stand>> stand, CancellationToken ct)
    {
        if (Lopend.TryAdd(map, true))
        {
            if (Directory.Exists(map)) Directory.Delete(map, true);
            Directory.CreateDirectory(map);
            await SchrijfAsync(map, "titel", titel).ConfigureAwait(false);
            await SchrijfAsync(map, "stand", "Voorbereiden…").ConfigureAwait(false);
            var proces = Process.Start(Opdracht(ffmpeg, map)) ?? throw new IOException("ffmpeg start niet.");
            _ = Task.Run(() => VolgAsync(proces, map, stand), CancellationToken.None);
        }

        for (var i = 0; i < 100 && !File.Exists(Afspeellijst(map)); i++) await Task.Delay(100, ct).ConfigureAwait(false);
    }

    private static async Task VolgAsync(Process proces, string map, Func<CancellationToken, Task<Stand>> stand)
    {
        using var grens = new CancellationTokenSource(TimeSpan.FromHours(1));
        try
        {
            while (!proces.HasExited)
            {
                var nu = await stand(grens.Token).ConfigureAwait(false);
                await SchrijfAsync(map, "stand", nu.Regel).ConfigureAwait(false);
                if (nu.Klaar || nu.Mislukt)
                {
                    // Even laten lezen; daarna netjes stoppen, zodat de afspeellijst een einde krijgt.
                    await Task.Delay(TimeSpan.FromSeconds(nu.Mislukt ? 8 : 3), grens.Token).ConfigureAwait(false);
                    break;
                }

                await Task.Delay(TimeSpan.FromSeconds(2), grens.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Na een uur houdt het op.
        }
        finally
        {
            if (!proces.HasExited)
            {
                await proces.StandardInput.WriteAsync('q').ConfigureAwait(false);
                proces.StandardInput.Close();
                if (!proces.WaitForExit(10000)) proces.Kill();
            }

            proces.Dispose();
            Lopend.TryRemove(map, out _);
        }
    }

    // drawtext herleest het bestand elk beeld; daarom in één keer vervangen.
    private static async Task SchrijfAsync(string map, string naam, string tekst)
    {
        var pad = Path.Combine(map, naam + ".txt");
        await File.WriteAllTextAsync(pad + ".tmp", tekst).ConfigureAwait(false);
        File.Move(pad + ".tmp", pad, true);
    }

    private static ProcessStartInfo Opdracht(string ffmpeg, string map)
    {
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, WorkingDirectory = map };
        var letter = Lettertype()!.Replace(":", "\\:");
        string Tekst(string bestand, int grootte, int y) =>
            $"drawtext=fontfile='{letter}':textfile={bestand}.txt:reload=1:expansion=none:fontcolor=white:fontsize={grootte}:x=(w-text_w)/2:y={y}";
        foreach (var a in new[]
                 {
                     "-v", "error", "-re", "-f", "lavfi", "-i", "color=c=0x111827:s=1280x720:r=5",
                     "-re", "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo",
                     "-vf", Tekst("titel", 46, 250) + "," + Tekst("stand", 32, 380),
                     "-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency", "-pix_fmt", "yuv420p", "-g", "10",
                     "-c:a", "aac", "-b:a", "64k",
                     "-f", "hls", "-hls_time", "2", "-hls_list_size", "0", "-hls_playlist_type", "event",
                     "-hls_segment_filename", "deel%05d.ts", "status.m3u8",
                 })
        {
            info.ArgumentList.Add(a);
        }

        return info;
    }
}
