// Wat netstandard2.0 (Emby) mist; met dezelfde namen, zodat de rest van Core niets hoeft te weten.
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO;

internal static class BestandCompat
{
    extension(File)
    {
        public static async Task WriteAllTextAsync(string pad, string tekst, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            using var uit = new StreamWriter(pad, false, new UTF8Encoding(false));
            await uit.WriteAsync(tekst).ConfigureAwait(false);
        }

        public static async Task AppendAllTextAsync(string pad, string tekst, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            using var uit = new StreamWriter(pad, true, new UTF8Encoding(false));
            await uit.WriteAsync(tekst).ConfigureAwait(false);
        }

        public static async Task WriteAllBytesAsync(string pad, byte[] inhoud, CancellationToken ct = default)
        {
            using var uit = new FileStream(pad, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await uit.WriteAsync(inhoud, 0, inhoud.Length, ct).ConfigureAwait(false);
        }

        public static async Task<string> ReadAllTextAsync(string pad, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            using var lezer = new StreamReader(pad);
            return await lezer.ReadToEndAsync().ConfigureAwait(false);
        }

        public static async Task<string[]> ReadAllLinesAsync(string pad, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var regels = new Collections.Generic.List<string>();
            using var lezer = new StreamReader(pad);
            while (await lezer.ReadLineAsync().ConfigureAwait(false) is { } regel) regels.Add(regel);
            return [.. regels];
        }
    }
}
