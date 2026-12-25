# JellyfinReelReciever

Jellyfin-plugin die films zoekt in ReelStreamer en ze als `.strm` aan een Jellyfin-bibliotheek toevoegt.
Gebaseerd op de aanpak van StartJellyfinStreamer.

## Installeren in Jellyfin

1. Dashboard → **Plug-ins** → **Repositories** → **+**
2. Naam: `ReelStreamer`, URL:
   `https://raw.githubusercontent.com/ReelStreamer/ReelRecievers/main/JellyfinReelReciever/manifest.json`
3. **Catalogus** → **JellyfinReelReciever** → Installeren, daarna Jellyfin herstarten.

## Instellen

1. Maak voor Jellyfin een eigen API-sleutel in ReelStreamer.
2. Maak in Jellyfin een film- of seriebibliotheek met een map waarin Jellyfin mag schrijven.
3. Vul onder Dashboard → ReelStreamer het interne serveradres, de sleutel, de mappen en het Jellyfin-adres voor de spelers in. Kies **Opslaan en verbinding testen**.
4. Schakel de gewenste import in. De standaardlimieten zijn 500 films en 100 series. Kies 0 voor alle beschikbare titels.

## Synchronisatie

Onder Dashboard → Geplande taken → ReelStreamer staat **Films en series synchroniseren**. De taak draait standaard elk kwartier en vervangt de twee oude imports. Stel eventuele eigen tijden opnieuw in.

ReelStreamer levert via `GET /api/spots/catalogus.zip?soort=films&pagina=1&aantal=500` maximaal 500 titels per ZIP. Voor series gebruik je `soort=series`. Het bestand `catalogus.json` bevat per titel de NFO, de spot-ID en de beschikbare metadata met afbeeldingsadressen. Bij ontbrekende metadata gebruikt de server de spottitel. Oudere servers zonder ZIP-route gebruiken de bestaande zoek- en metadata-API.

De plugin bewaart de wachtrij in `reelreciever-sync.db` in de Jellyfin-datamap. Daarna schrijft hij in groepen van 25 de bestanden en meldt gewijzigde mappen aan Jellyfin. De plugin maakt de afspeeladressen zelf. Bewaar de API-sleutel en streambestanden privé. Afleveringen verschijnen bij het openen van een serie.

Bij een ongewijzigd eerste blok slaat de plugin de overige blokken over. Eenmaal per dag controleert hij alle blokken binnen je limiet. Wijzigingen verderop kunnen dus later zichtbaar worden. Reeds toegevoegde titels worden niet automatisch verwijderd. De taakduur in het log meet de overdracht en het aanmelden van mappen. Jellyfin kan daarna nog bezig zijn met indexeren.

## Ontwikkelen

`dotnet test tests` test; `pwsh release.ps1` bouwt lokaal, `pwsh release.ps1 -Publiceer` brengt uit.
