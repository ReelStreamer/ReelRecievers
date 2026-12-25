using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using JellyfinReelReciever.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace JellyfinReelReciever;

/// <summary>Jellyfin-plugin die ReelStreamer als bron gaat gebruiken.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        OudeNaam.NeemInstellingenOver(ConfigurationFilePath, OudeNaam.Jellyfin);
        Instance = this;
        GebruikVoorkeur();
    }

    public override void UpdateConfiguration(BasePluginConfiguration configuration)
    {
        base.UpdateConfiguration(configuration);
        GebruikVoorkeur();
    }

    private void GebruikVoorkeur() => Vervanger.Voorkeur = new(Configuration.MaxResolutie, Configuration.Codec ?? string.Empty);

    public static Plugin? Instance { get; private set; }

    public override string Name => "JellyfinReelReciever";

    public override Guid Id => Guid.Parse("ea738ef7-dda3-485e-9b32-3ca31281475c");

    public override string Description => "ReelStreamer als bron in Jellyfin.";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
            // Jellyfin opent met "Settings" de eerste pagina die in het menu staat: dat moet deze zijn.
            EnableInMainMenu = true,
            DisplayName = "ReelStreamer instellingen",
        };
        yield return new PluginPageInfo
        {
            Name = Name + "Web",
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.webPage.html",
            EnableInMainMenu = true,
            DisplayName = "ReelStreamer",
        };
    }
}
