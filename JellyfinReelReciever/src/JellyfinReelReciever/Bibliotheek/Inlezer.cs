using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>
/// Jellyfin bewaart alle nieuwe titels van een map met één databasevraag. SQLite kan maar 32.766 waarden aan, dus bij
/// een grotere import mislukt dat elke keer ("too many SQL variables") en verschijnt er niets. Daarom maakt de plugin
/// ze bij een grote achterstand zelf aan, in porties en met dezelfde aanroepen als Jellyfin's eigen scan.
/// </summary>
public static class Inlezer
{
    public const int Achterstand = 5000;
    public const int Portie = 10000;

    /// <returns>Het aantal aangemaakte titels; 0 als Jellyfin het zelf aankan.</returns>
    public static int Vul(ILibraryManager bibliotheek, IFileSystem bestanden, string map, CancellationToken ct,
        int achterstand = Achterstand, int portie = Portie)
    {
        if (bibliotheek.FindByPath(map, true) is not Folder folder) return 0;
        var mappen = bestanden.GetDirectories(map).ToList();
        if (mappen.Count - bibliotheek.GetCount(new InternalItemsQuery { ParentId = folder.Id }) < achterstand) return 0;

        var service = new DirectoryService(bestanden);
        var opties = bibliotheek.GetLibraryOptions(folder);
        var soort = bibliotheek.GetContentType(folder);
        var gemaakt = 0;
        foreach (var deel in mappen.Chunk(portie))
        {
            ct.ThrowIfCancellationRequested();
            var nieuw = new List<BaseItem>();
            foreach (var item in bibliotheek.ResolvePaths(deel, service, folder, opties, soort))
            {
                if (bibliotheek.GetItemById(item.Id) != null) continue;
                item.SetParent(folder);
                item.Name = item.Name?.Split(" [tmdbid-")[0];     // tot de metadata binnen is, is dit de titel in beeld
                nieuw.Add(item);
            }
            if (nieuw.Count == 0) continue;
            bibliotheek.CreateItems(nieuw, folder, ct);
            gemaakt += nieuw.Count;
        }
        return gemaakt;
    }
}
