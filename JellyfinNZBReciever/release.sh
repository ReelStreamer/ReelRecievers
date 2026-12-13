#!/usr/bin/env bash
# Publiceert JellyfinNZBReciever als Jellyfin-pluginrepository op GitHub (alleen de release, broncode blijft privé).
#   - bouwt de plugin, maakt jellyfinnzbreciever_<versie>.zip (dll + meta.json)
#   - zet de zip als GitHub Release in strammermax/jellyfin-plugins (openbaar)
#   - werkt manifest.json in die repo bij en pusht hem
# In Jellyfin: Dashboard -> Plug-ins -> Repositories -> +
#   https://raw.githubusercontent.com/strammermax/jellyfin-plugins/main/manifest.json
# Gebruik: ./release.sh "wat er veranderd is"
set -euo pipefail
cd "$(dirname "$0")"

REPO=${REPO:-strammermax/jellyfin-plugins}
GUID=ea738ef7-dda3-485e-9b32-3ca31281475c
ABI=12.2.0.0
notities=${1:-"Nieuwe versie"}

versie=$(sed -n 's:.*<AssemblyVersion>\(.*\)</AssemblyVersion>.*:\1:p' src/JellyfinNZBReciever/JellyfinNZBReciever.csproj)
dotnet build src/JellyfinNZBReciever -c Release -nologo -v q
dll=src/JellyfinNZBReciever/bin/Release/net10.0/JellyfinNZBReciever.dll

werk=$(mktemp -d)
trap 'rm -rf "$werk"' EXIT
nu=$(date -u +%Y-%m-%dT%H:%M:%SZ)
cat > "$werk/meta.json" <<EOF
{
  "category": "MoviesAndShows",
  "description": "NZBstreamer als bron in Jellyfin.",
  "guid": "$GUID",
  "name": "JellyfinNZBReciever",
  "overview": "NZBstreamer in Jellyfin",
  "owner": "strammermax",
  "targetAbi": "$ABI",
  "version": "$versie",
  "changelog": "$notities",
  "timestamp": "$nu",
  "status": "Active",
  "autoUpdate": true,
  "assemblies": []
}
EOF
cp "$dll" "$werk/"
zip_naam="jellyfinnzbreciever_${versie}.zip"
(cd "$werk" && python -c "import zipfile,sys; z=zipfile.ZipFile(sys.argv[1],'w',zipfile.ZIP_DEFLATED); [z.write(f) for f in sys.argv[2:]]; z.close()" "$zip_naam" JellyfinNZBReciever.dll meta.json)
md5=$(python -c "import hashlib,sys; print(hashlib.md5(open(sys.argv[1],'rb').read()).hexdigest())" "$werk/$zip_naam")

# Repo met het manifest ophalen
git clone -q "https://github.com/$REPO.git" "$werk/repo"
manifest="$werk/repo/manifest.json"
[[ -f $manifest ]] || echo "[]" > "$manifest"

url="https://github.com/$REPO/releases/download/jellyfinnzbreciever-v$versie/$zip_naam"
python - "$manifest" "$GUID" "$versie" "$ABI" "$url" "$md5" "$nu" "$notities" <<'PY'
import json, sys
pad, guid, versie, abi, url, md5, nu, notities = sys.argv[1:]
data = json.load(open(pad, encoding="utf-8"))
plugin = next((p for p in data if p.get("guid") == guid), None)
if plugin is None:
    plugin = {"guid": guid, "name": "JellyfinNZBReciever",
              "description": "NZBstreamer als bron in Jellyfin.",
              "overview": "NZBstreamer in Jellyfin", "owner": "strammermax",
              "category": "MoviesAndShows", "versions": []}
    data.append(plugin)
plugin["versions"] = [v for v in plugin["versions"] if v.get("version") != versie]
plugin["versions"].insert(0, {"version": versie, "changelog": notities, "targetAbi": abi,
                              "sourceUrl": url, "checksum": md5, "timestamp": nu})
json.dump(data, open(pad, "w", encoding="utf-8"), indent=2, ensure_ascii=False)
PY

# Release (bestaande versie: zip vervangen)
if gh release view "jellyfinnzbreciever-v$versie" -R "$REPO" >/dev/null 2>&1; then
  gh release upload "jellyfinnzbreciever-v$versie" "$werk/$zip_naam" -R "$REPO" --clobber
else
  gh release create "jellyfinnzbreciever-v$versie" "$werk/$zip_naam" -R "$REPO" -t "JellyfinNZBReciever $versie" -n "$notities"
fi

cd "$werk/repo"
git add manifest.json
if ! git diff --cached --quiet; then
  git -c user.name='github-actions[bot]' \
      -c user.email='41898282+github-actions[bot]@users.noreply.github.com' \
      commit -qm "JellyfinNZBReciever $versie"
  git push -q origin HEAD:main
fi
echo "Gepubliceerd: $versie"
echo "Manifest: https://raw.githubusercontent.com/$REPO/main/manifest.json"
