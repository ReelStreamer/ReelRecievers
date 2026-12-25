using System.IO;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;

namespace JellyfinReelReciever.Intro;

/// <summary>
/// Geeft een nep-introvideo de poster van de echte film, zodat Jellyfin die meteen toont
/// tijdens het navigeren/bufferen in plaats van een zwart scherm (de video zelf heeft pas
/// na enkele seconden een eerste beeld, via de voortgangsvideo-stream).
/// </summary>
public static class PosterOverdracht
{
    public static void Kopieer(BaseItem film, BaseItem intro)
    {
        if (film.GetImagePath(ImageType.Primary, 0) is { } poster && File.Exists(poster))
            intro.SetImagePath(ImageType.Primary, poster);
    }
}
