using System;
using System.Linq;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public class VersieTests
{
    /// <summary>Jellyfin levert SQLite zelf; vraagt de plugin een nieuwere versie, dan start de synchronisatie niet.</summary>
    [Test]
    public void SqliteVraagtDeOudsteVersie()
    {
        var sqlite = typeof(Plugin).Assembly.GetReferencedAssemblies().Single(a => a.Name == "Microsoft.Data.Sqlite");
        Assert.That(sqlite.Version, Is.LessThanOrEqualTo(new Version(10, 0, 0, 0)));
    }
}
