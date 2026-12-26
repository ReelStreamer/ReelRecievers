using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using JellyfinReelReciever.Bibliotheek;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.IO;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public class InlezerTests
{
    // Beantwoordt alleen de aanroepen die de inlezer doet.
    public class Nep : DispatchProxy
    {
        public Func<string, object?[], object?> Antwoord = (_, _) => null;
        protected override object? Invoke(MethodInfo? m, object?[]? a) => Antwoord(m!.Name, a ?? []);
        public static T Maak<T>(Func<string, object?[], object?> antwoord) where T : class
        {
            var nep = Create<T, Nep>();
            ((Nep)(object)nep).Antwoord = antwoord;
            return nep;
        }
    }

    private static (int Aantal, List<int> Porties, HashSet<string> Paden) Draai(int mappen, int bekend, int achterstand, int portie)
    {
        var folder = new Folder { Id = Guid.NewGuid(), Path = "/films" };
        var alles = Enumerable.Range(0, mappen).Select(i => new FileSystemMetadata { FullName = $"/films/{i}", IsDirectory = true }).ToList();
        var ids = alles.ToDictionary(m => m.FullName, _ => Guid.NewGuid());
        var items = alles.Take(bekend).ToDictionary(m => ids[m.FullName], m => (BaseItem)new Movie { Id = ids[m.FullName], Path = m.FullName });
        var porties = new List<int>();
        var paden = new HashSet<string>();
        var bestanden = Nep.Maak<IFileSystem>((naam, _) => naam == "GetDirectories" ? alles : throw new NotSupportedException(naam));
        var bibliotheek = Nep.Maak<ILibraryManager>((naam, a) =>
        {
            switch (naam)
            {
                case "FindByPath": return folder;
                case "GetCount": return items.Count;
                case "GetLibraryOptions": return new LibraryOptions();
                case "GetContentType": return null;
                case "GetItemById": return items.GetValueOrDefault((Guid)a[0]!);
                case "ResolvePaths":
                    return ((IEnumerable<FileSystemMetadata>)a[0]!).Select(m => (BaseItem)new Movie { Id = ids[m.FullName], Path = m.FullName }).ToList();
                case "CreateItems":
                    var nieuw = (IReadOnlyList<BaseItem>)a[0]!;
                    porties.Add(nieuw.Count);
                    foreach (var item in nieuw)
                    {
                        Assert.That(item.ParentId, Is.EqualTo(folder.Id));
                        Assert.That(paden.Add(item.Path), "dubbel aangemaakt");
                    }
                    return null;
                default: throw new NotSupportedException(naam);
            }
        });
        return (Inlezer.Vul(bibliotheek, bestanden, "/films", CancellationToken.None, achterstand, portie), porties, paden);
    }

    [Test]
    public void Een_grote_achterstand_gaat_in_porties_en_slaat_bekende_titels_over()
    {
        var (aantal, porties, paden) = Draai(25, 3, 10, 10);
        Assert.That(aantal, Is.EqualTo(22));
        Assert.That(porties, Is.EqualTo(new[] { 7, 10, 5 }));
        Assert.That(paden, Has.Count.EqualTo(22).And.Not.Contain("/films/0"));
    }

    [Test]
    public void Een_gewone_bijwerking_blijft_aan_jellyfin()
    {
        var (aantal, porties, _) = Draai(25, 20, 10, 10);
        Assert.That(aantal, Is.Zero);
        Assert.That(porties, Is.Empty);
    }

    [Test]
    public void Een_portie_past_ruim_in_een_databasevraag() => Assert.That(Inlezer.Portie, Is.LessThan(32766));
}
