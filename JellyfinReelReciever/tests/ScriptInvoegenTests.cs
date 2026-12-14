using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Web;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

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
