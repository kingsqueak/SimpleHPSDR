#!/usr/bin/env bash
# Build the Windows program folder: SimpleHPSDR.exe with station-engine in
# engine\. The installer (scripts/windows-installer.iss) is made from it.
# Usage: scripts/make-windows.sh   (Git Bash on Windows; also runs on a Mac or
# Linux box to check the contents, but only Windows gives the .exe its icon)
# Output: artifacts/win/SimpleHPSDR-<version>
#
# win-x64 only: the engine ships its ASIO and audio libraries for x64, not arm64.
# Self-contained (no .NET install needed). Not signed, so Windows warns on first run.
set -euo pipefail
cd "$(dirname "$0")/.."
rid=win-x64
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/SimpleHPSDR/SimpleHPSDR.csproj | tr -d '\r')
out=artifacts/win
app="$out/SimpleHPSDR-$version"

rm -rf "$out"
mkdir -p "$app/engine"

echo "== app ($rid)"
dotnet publish src/SimpleHPSDR/SimpleHPSDR.csproj -c Release -r "$rid" --self-contained true \
  -p:UseAppHost=true -o "$app"
rm -f "$app"/onnxruntime*.lib   # import libraries, not needed at run time
scripts/build-drm.sh "$rid" "$app"   # the optional DRM decoder

echo "== engine ($rid)"
engine_version=$(scripts/engine-version.sh)
# The simplersp driver for RSPs (MinGW's gcc); NO_SIMPLERSP=1 leaves it out, and so does a box that isn't Windows.
simplersp=true
[ -z "${NO_SIMPLERSP:-}" ] && [ -d /c/Windows/System32 ] || simplersp=false
[ "$simplersp" = false ] || sh external/station-engine/native/simplersp/build.sh
dotnet publish external/station-engine/StationEngine/StationEngine.csproj -c Release -r "$rid" -p:Version="$engine_version" \
  -p:IncludeSimpleRsp="$simplersp" --self-contained true -o "$app/engine"
if [ "$simplersp" = true ] && [ -d /c/Windows/System32 ] && [ ! -f "$app/engine/simplersp.dll" ]; then
  echo "simplersp.dll is missing from the program folder" >&2; exit 1
fi
# Drop other platforms' native libraries.
for d in "$app/engine/runtimes/"*; do
  [ "$(basename "$d")" = "$rid" ] || rm -rf "$d"
done
find "$app" -name '*.pdb' -delete

# wdsp and miniaudio need the Visual C++ runtime, which a fresh Windows may
# not have; Microsoft allows shipping these beside the app.
if [ -d /c/Windows/System32 ]; then
  for dll in vcruntime140.dll vcruntime140_1.dll msvcp140.dll; do
    cp "/c/Windows/System32/$dll" "$app/engine/"
  done
fi

cp LICENSE "$app/"
scripts/copy-licenses.sh "$app/licenses"   # the engine's and its libraries' too

du -sh "$app"
echo "folder -> $app"
