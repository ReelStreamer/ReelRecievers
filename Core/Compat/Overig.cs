using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System
{
    internal static class TekstCompat
    {
        extension(Convert)
        {
            public static string ToHexString(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", string.Empty);
        }
    }

    internal static class AnnulerenCompat
    {
        public static Task CancelAsync(this CancellationTokenSource bron)
        {
            bron.Cancel();
            return Task.CompletedTask;
        }
    }
}

namespace System.Text
{
    internal static class BouwerCompat
    {
        public static StringBuilder AppendJoin(this StringBuilder bouwer, char tussen, IEnumerable<string> delen) =>
            bouwer.Append(string.Join(tussen.ToString(), delen));
    }
}

namespace System.Collections.Generic
{
    internal static class WoordenboekCompat
    {
        public static TValue? GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> lijst, TKey sleutel)
            where TValue : class => lijst.TryGetValue(sleutel, out var waarde) ? waarde : null;

        public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> lijst, TKey sleutel, TValue anders)
            => lijst.TryGetValue(sleutel, out var waarde) ? waarde : anders;
    }
}

namespace System.Security.Cryptography
{
    internal static class CryptographicOperations
    {
        public static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var verschil = 0;
            for (var i = 0; i < a.Length; i++) verschil |= a[i] ^ b[i];
            return verschil == 0;
        }
    }

    internal static class HmacCompat
    {
        extension(HMACSHA256)
        {
            public static byte[] HashData(byte[] sleutel, byte[] inhoud)
            {
                using var hmac = new HMACSHA256(sleutel);
                return hmac.ComputeHash(inhoud);
            }
        }
    }
}
