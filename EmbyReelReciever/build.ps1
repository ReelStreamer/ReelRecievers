# Bouwt de Emby-plugin naar dist/; kopieer beide DLL's naar de map plugins/ van Emby en herstart Emby.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
dotnet build "$PSScriptRoot/src/EmbyReelReciever" -c Release --nologo
$dist = New-Item -ItemType Directory -Force "$PSScriptRoot/dist"
$uit = "$PSScriptRoot/src/EmbyReelReciever/bin/Release/netstandard2.0"
Copy-Item "$uit/EmbyReelReciever.dll", "$uit/ReelReciever.Core.dll" $dist
