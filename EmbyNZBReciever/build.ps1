# Bouwt de Emby-plugin naar dist/; kopieer beide DLL's naar de map plugins/ van Emby en herstart Emby.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
dotnet build "$PSScriptRoot/src/EmbyNZBReciever" -c Release --nologo
$dist = New-Item -ItemType Directory -Force "$PSScriptRoot/dist"
$uit = "$PSScriptRoot/src/EmbyNZBReciever/bin/Release/netstandard2.0"
Copy-Item "$uit/EmbyNZBReciever.dll", "$uit/NZBReciever.Core.dll" $dist
