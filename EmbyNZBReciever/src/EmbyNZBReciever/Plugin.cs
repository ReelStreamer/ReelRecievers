using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using EmbyNZBReciever.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using NZBReciever.Core.Bibliotheek;
using NZBReciever.Core.Nzb;

namespace EmbyNZBReciever;

/// <summary>Emby-plugin die NZBstreamer als bron gebruikt.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
        SpeelAdres.Route = "EmbyNZBReciever";
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "EmbyNZBReciever";

    public override Guid Id => Guid.Parse("5b0e6c1a-2f4d-4c8e-9a51-7d3f2b9c8e14");

    public override string Description => "NZBstreamer als bron in Emby.";

    public static PluginConfiguration Instellingen =>
        Instance?.Configuration ?? throw new NzbFout("De plugin is niet geladen.");

    public static NzbClient Client()
    {
        var c = Instellingen;
        return new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
    }

    /// <summary>Controleert het Emby-adres en maakt eenmalig het geheim voor de afspeeladressen.</summary>
    public void Controleer()
    {
        var c = Configuration;
        if (!Uri.TryCreate(c.EmbyAdres.Trim(), UriKind.Absolute, out _))
            throw new NzbFout("Vul het adres van Emby in bij de plugininstellingen.");
        lock (this)
        {
            if (c.Geheim.Length > 0) return;
            var bytes = new byte[32];
            using (var toeval = RandomNumberGenerator.Create()) toeval.GetBytes(bytes);
            c.Geheim = BitConverter.ToString(bytes).Replace("-", string.Empty);
            SaveConfiguration();
        }
    }

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = "EmbyNZBReciever.Configuration.config.html",
            EnableInMainMenu = true,
            DisplayName = "NZBstreamer",
        };
        yield return new PluginPageInfo
        {
            Name = Name + "js",
            EmbeddedResourcePath = "EmbyNZBReciever.Configuration.config.js",
        };
    }
}
