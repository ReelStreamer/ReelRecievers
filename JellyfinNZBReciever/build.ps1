# Bouwt de plugin en zet DLL + meta.json in dist/. Kopieer die map naar <jellyfin-data>/plugins/JellyfinNZBReciever.
$ErrorActionPreference = 'Stop'
dotnet build "$PSScriptRoot/src/JellyfinNZBReciever" -c Release -nologo
if ($LASTEXITCODE -ne 0) { throw "Build mislukt ($LASTEXITCODE)." }
$dist = New-Item -ItemType Directory -Force "$PSScriptRoot/dist/JellyfinNZBReciever"
Copy-Item "$PSScriptRoot/src/JellyfinNZBReciever/bin/Release/net10.0/JellyfinNZBReciever.dll", "$PSScriptRoot/src/JellyfinNZBReciever/bin/Release/net10.0/NZBReciever.Core.dll", "$PSScriptRoot/meta.json" $dist
