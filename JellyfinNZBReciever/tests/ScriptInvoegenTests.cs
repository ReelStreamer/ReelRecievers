using NZBReciever.Core.Bibliotheek;
using NZBReciever.Core.Intro;
using NZBReciever.Core.Nzb;
using JellyfinNZBReciever.Web;
using NUnit.Framework;

namespace JellyfinNZBReciever.Tests;

public sealed class ScriptInvoegenTests
{
    [Test]
    public void ZetHetScriptEenKeerVoorHetEinde()
    {
        var uit = ScriptInvoegen.Voeg(ScriptInvoegen.Voeg("<html><body><div></div></body></html>"));

        Assert.That(uit.Split("wacht.js").Length, Is.EqualTo(2));
        Assert.That(uit, Does.EndWith("</script></body></html>"));
    }
}
