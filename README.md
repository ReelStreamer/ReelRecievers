# ReelRecievers

Plugins/add-ons die ReelStreamer-content beschikbaar maken in *andere* mediaservers en clients: Jellyfin, Emby en Kodi. Dit is iets anders dan de plugins in [ReelStreamer](https://github.com/ReelStreamer/ReelStreamer) zelf, die ReelStreamer uitbreiden — deze draaien juist in het andere programma en spreken ReelStreamer van daaruit aan.

| Plugin | Doelprogramma | Status |
|---|---|---|
| JellyfinReelReciever | Jellyfin | Werkend, releases via eigen [manifest](JellyfinReelReciever/manifest.json) |
| EmbyReelReciever | Emby | Lokaal bouwbaar, nog niet op een echte Emby-server getest |
| KodiReelReciever | Kodi | Nog niet gestart |

## Indeling

`ReelReciever.slnx` bevat `Core/` (praat met ReelStreamer, bouwt de bibliotheek en tekent het wachtbeeld) en een project per plugin.
