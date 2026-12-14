using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

public sealed record GevondenServer(string Naam, string Adres, string Versie);

/// <summary>Zoekt ReelStreamer in het eigen netwerk: roept "ReelStreamer?" over UDP en verzamelt de antwoorden.</summary>
public static class ServerZoeker
{
    private const int UdpPoort = 8101;

    public static async Task<IReadOnlyList<GevondenServer>> ZoekAsync(CancellationToken ct, TimeSpan? wachten = null)
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        var vraag = Encoding.ASCII.GetBytes("ReelStreamer?");
        foreach (var doel in Doelen())
        {
            try { await udp.SendAsync(vraag, vraag.Length, new IPEndPoint(doel, UdpPoort)).ConfigureAwait(false); }
            catch (SocketException) { }     // een netwerkkaart zonder broadcast; de andere gaan door
        }

        var gevonden = new Dictionary<string, GevondenServer>(StringComparer.Ordinal);
        var einde = Task.Delay(wachten ?? TimeSpan.FromSeconds(2), ct);
        while (true)
        {
            var ontvang = udp.ReceiveAsync();
            if (await Task.WhenAny(ontvang, einde).ConfigureAwait(false) == einde) break;
            var bericht = await ontvang.ConfigureAwait(false);
            if (Lees(bericht.Buffer, bericht.RemoteEndPoint.Address) is { } server) gevonden[server.Adres] = server;
        }

        ct.ThrowIfCancellationRequested();
        return gevonden.Values.OrderBy(s => s.Naam, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Null als het antwoord niet van een ReelStreamer is. Het adres komt van de afzender, niet uit het bericht.</summary>
    public static GevondenServer? Lees(byte[] bericht, IPAddress afzender)
    {
        try
        {
            using var json = JsonDocument.Parse(bericht);
            var r = json.RootElement;
            if (r.GetProperty("dienst").GetString() != "ReelStreamer") return null;
            var poort = r.GetProperty("poort").GetInt32();
            if (poort is < 1 or > 65535) return null;
            return new(r.GetProperty("naam").GetString() ?? "ReelStreamer", $"http://{afzender}:{poort}", r.GetProperty("versie").GetString() ?? "");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }

    private static IEnumerable<IPAddress> Doelen() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && a.IPv4Mask is not null)
        .Select(a => new IPAddress(a.Address.GetAddressBytes().Zip(a.IPv4Mask.GetAddressBytes(), (ip, m) => (byte)(ip | ~m)).ToArray()))
        .Append(IPAddress.Broadcast)
        .Distinct();
}
