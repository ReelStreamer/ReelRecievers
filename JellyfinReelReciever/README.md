# JellyfinReelReciever

Jellyfin-plugin die films zoekt in ReelStreamer en ze als `.strm` aan een Jellyfin-bibliotheek toevoegt.
Gebaseerd op de aanpak van StartJellyfinStreamer.

## Installeren in Jellyfin

1. Dashboard → **Plug-ins** → **Repositories** → **+**
2. Naam: `ReelStreamer`, URL:
   `https://raw.githubusercontent.com/ReelStreamer/ReelRecievers/main/JellyfinReelReciever/manifest.json`
3. **Catalogus** → **JellyfinReelReciever** → Installeren, daarna Jellyfin herstarten.

## Instellen

1. Zet in ReelStreamer accounts aan en maak een eigen account met de rol gebruiker voor Jellyfin.
2. Maak in Jellyfin een filmbibliotheek met een map waarin Jellyfin mag schrijven.
3. Dashboard -> ReelStreamer: vul adres, account en map in en sla op.

Het wachtwoord staat in de pluginconfiguratie van Jellyfin; de `.strm`-bestanden bevatten een sleutel die alleen die film opent.

## Nog niet

Series, zoeken in de gewone zoekbalk, versiekeuze, intro's en ondertitels (zoals in de Start-plugin).

## Ontwikkelen

`dotnet test tests` test; `pwsh release.ps1` bouwt lokaal, `pwsh release.ps1 -Publiceer` brengt uit.
