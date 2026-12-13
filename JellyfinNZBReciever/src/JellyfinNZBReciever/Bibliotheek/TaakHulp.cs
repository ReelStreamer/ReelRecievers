using System;
using System.Security.Cryptography;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

internal static class TaakHulp
{
    /// <summary>Controleert het Jellyfin-adres en maakt eenmalig het geheim voor de afspeeladressen.</summary>
    public static void Controleer(Plugin plugin)
    {
        var c = plugin.Configuration;
        if (!Uri.TryCreate(c.JellyfinAdres.Trim(), UriKind.Absolute, out _))
            throw new NzbFout("Vul het adres van Jellyfin in bij de plugininstellingen.");
        lock (plugin)
        {
            if (c.Geheim.Length > 0) return;
            c.Geheim = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            plugin.SaveConfiguration();
        }
    }
}
