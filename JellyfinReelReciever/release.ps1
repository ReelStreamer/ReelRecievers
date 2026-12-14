<#
  pwsh release.ps1              testen en bouwen in dist/release/<versie>; er gaat niets naar GitHub
  pwsh release.ps1 -Publiceer   ook uitbrengen in de openbare Jellyfin-pluginrepository (alleen DLL + meta.json)

Versie: jjjj.mm.dd.n (n = volgnummer van die dag). De broncode blijft in de privérepo.
#>
param([switch]$Publiceer, [string]$Notities)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot
$repo = 'strammermax/jellyfin-plugins'
$naam = 'JellyfinReelReciever'

if ($Publiceer) {
    if (git status --porcelain) { throw 'Commit eerst alles.' }
    git push --quiet
}
git fetch --quiet --tags
$vandaag = Get-Date -Format 'yyyy.MM.dd'
$gebruikt = @(git tag -l "jellyfin-v$vandaag.*" | ForEach-Object { $_ -replace '^jellyfin-v' }) +
    @(Get-ChildItem dist/release -Directory -ErrorAction SilentlyContinue | Where-Object Name -like "$vandaag.*" | ForEach-Object Name)
$nummer = 1 + (@($gebruikt | ForEach-Object { [int]($_ -split '\.')[-1] }) + 0 | Measure-Object -Maximum).Maximum
$versie = "$vandaag.$nummer"
if (-not $Notities) { $Notities = git log -1 --pretty=%s }

dotnet test tests -c Release --nologo
dotnet build "src/$naam" -c Release --nologo "-p:AssemblyVersion=$versie" "-p:FileVersion=$versie"
$uit = New-Item -ItemType Directory -Force "dist/release/$versie/$naam"
Copy-Item "src/$naam/bin/Release/net10.0/$naam.dll", "src/$naam/bin/Release/net10.0/ReelReciever.Core.dll" $uit
$meta = Get-Content meta.json -Raw | ConvertFrom-Json
$meta.version = $versie
$meta | ConvertTo-Json | Set-Content (Join-Path $uit 'meta.json')
$zipNaam = "$($naam.ToLower())_$versie.zip"
$zip = Join-Path $uit.Parent.FullName $zipNaam
Compress-Archive -Path "$uit/*" -DestinationPath $zip
Write-Host "Gebouwd: $zip" -ForegroundColor Green
if (-not $Publiceer) { Write-Host 'Niets naar GitHub gestuurd.'; return }

$tag = "$($naam.ToLower())-v$versie"
gh release create $tag $zip -R $repo -t "$naam $versie" -n $Notities
$werk = Join-Path ([IO.Path]::GetTempPath()) "nzbr-manifest-$([guid]::NewGuid().ToString('N'))"
git clone --quiet "https://github.com/$repo.git" $werk
$pad = Join-Path $werk 'manifest.json'
$manifest = @(Get-Content $pad -Raw | ConvertFrom-Json -DateKind String)
$plugin = $manifest | Where-Object guid -eq $meta.guid
if (-not $plugin) { throw 'De plugin staat niet in het manifest.' }
$plugin.name = $meta.name
$plugin.description = $meta.description
$plugin.overview = $meta.overview
$regel = [ordered]@{
    version = $versie; changelog = $Notities; targetAbi = $meta.targetAbi
    sourceUrl = "https://github.com/$repo/releases/download/$tag/$zipNaam"
    checksum = (Get-FileHash $zip -Algorithm MD5).Hash.ToLower()
    timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
}
$plugin.versions = @($regel) + @($plugin.versions)
ConvertTo-Json -InputObject $manifest -Depth 6 | Set-Content $pad
git -C $werk add manifest.json
git -C $werk commit --quiet -m "$naam $versie"
git -C $werk push --quiet origin HEAD:main
Remove-Item $werk -Recurse -Force
git tag "jellyfin-v$versie"
git push --quiet origin "jellyfin-v$versie"
Write-Host "Gepubliceerd: $versie" -ForegroundColor Green
