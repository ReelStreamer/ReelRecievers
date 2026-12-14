using NZBReciever.Core.Bibliotheek;
using NZBReciever.Core.Intro;
using NZBReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using JellyfinNZBReciever.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace JellyfinNZBReciever;

/// <summary>Jellyfin-plugin die NZBstreamer als bron gaat gebruiken.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "JellyfinNZBReciever";

    public override Guid Id => Guid.Parse("ea738ef7-dda3-485e-9b32-3ca31281475c");

    public override string Description => "NZBstreamer als bron in Jellyfin.";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
            // Jellyfin opent met "Settings" de eerste pagina die in het menu staat: dat moet deze zijn.
            EnableInMainMenu = true,
            DisplayName = "NZBstreamer instellingen",
        };
        yield return new PluginPageInfo
        {
            Name = Name + "Web",
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.webPage.html",
            EnableInMainMenu = true,
            DisplayName = "NZBstreamer",
        };
    }
}
