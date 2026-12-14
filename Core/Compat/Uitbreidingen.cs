// Zonder namespace, zodat deze uitbreidingen overal in Core zichtbaar zijn (alleen netstandard2.0).
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

internal static class TekstUitbreidingen
{
    public static bool Contains(this string tekst, string deel, StringComparison hoe) => tekst.IndexOf(deel, hoe) >= 0;

    public static string[] Split(this string tekst, string tussen) => tekst.Split([tussen], StringSplitOptions.None);

    public static Task<string> ReadAsStringAsync(this HttpContent inhoud, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return inhoud.ReadAsStringAsync();
    }

    public static Task<byte[]> ReadAsByteArrayAsync(this HttpContent inhoud, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return inhoud.ReadAsByteArrayAsync();
    }

    extension(Math)
    {
        public static float Clamp(float w, float min, float max) => w < min ? min : w > max ? max : w;

        public static double Clamp(double w, double min, double max) => w < min ? min : w > max ? max : w;

        public static int Clamp(int w, int min, int max) => w < min ? min : w > max ? max : w;
    }

    extension<T>(Task<T> taak)
    {
        public bool IsCompletedSuccessfully => taak.Status == TaskStatus.RanToCompletion;
    }
}
