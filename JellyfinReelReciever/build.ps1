# Bouwt de plugin en zet DLL + meta.json in dist/. Kopieer die map naar <jellyfin-data>/plugins/JellyfinReelReciever.
$ErrorActionPreference = 'Stop'
dotnet build "$PSScriptRoot/src/JellyfinReelReciever" -c Release -nologo
if ($LASTEXITCODE -ne 0) { throw "Build mislukt ($LASTEXITCODE)." }
$dist = New-Item -ItemType Directory -Force "$PSScriptRoot/dist/JellyfinReelReciever"
Copy-Item "$PSScriptRoot/src/JellyfinReelReciever/bin/Release/net10.0/JellyfinReelReciever.dll", "$PSScriptRoot/src/JellyfinReelReciever/bin/Release/net10.0/ReelReciever.Core.dll", "$PSScriptRoot/meta.json" $dist
