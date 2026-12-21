#!/usr/bin/env bash
# Build SimpleHPSDR.app (with station-engine inside) and a DMG for macOS.
# Usage: scripts/make-dmg.sh [rid]   (default osx-arm64)
# Output: artifacts/mac/SimpleHPSDR.app and artifacts/SimpleHPSDR-<version>-<arch>.dmg
#
# Both the app and the engine are self-contained (no .NET install needed).
# The engine goes in Contents/Resources/engine, where EngineHost looks for it;
# only this runtime's native libraries are kept. The Ulanzi Dial's helper is built
# here too and goes beside the app. Ad-hoc signed (not notarized).
set -euo pipefail
cd "$(dirname "$0")/.."
# Homebrew's dotnet bundles its own runtime, linked to Homebrew's brotli, which
# wouldn't run on other Macs. Use Microsoft's when it's installed.
[ -x /usr/local/share/dotnet/dotnet ] && export PATH="/usr/local/share/dotnet:$PATH"
rid="${1:-osx-arm64}"
arch="${rid#osx-}"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/SimpleHPSDR/SimpleHPSDR.csproj)
out=artifacts/mac
app="$out/SimpleHPSDR.app"
stage="$out/stage"

rm -rf "$out"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources/engine" "$stage"

echo "== app ($rid)"
dotnet publish src/SimpleHPSDR/SimpleHPSDR.csproj -c Release -r "$rid" --self-contained true \
  -p:UseAppHost=true -o "$app/Contents/MacOS"
# The ONNX Runtime package also drops its Windows DLLs here; DeepCW uses the dylib.
# There is no osx-x64 dylib: DeepCW says it's unavailable on Intel Macs.
rm -f "$app/Contents/MacOS/onnxruntime.dll" "$app/Contents/MacOS/onnxruntime_providers_shared.dll"

echo "== engine ($rid)"
engine_version=$(scripts/engine-version.sh)
# The simplersp driver for RSPs; NO_SIMPLERSP=1 leaves it out, and RSPs then need SDRplay's API.
simplersp=true
[ -n "${NO_SIMPLERSP:-}" ] && simplersp=false
[ "$simplersp" = false ] || sh external/station-engine/native/simplersp/build.sh > /dev/null
dotnet publish external/station-engine/StationEngine/StationEngine.csproj -c Release -r "$rid" -p:Version="$engine_version" \
  -p:IncludeSimpleRsp="$simplersp" --self-contained true -o "$app/Contents/Resources/engine"
[ "$simplersp" = false ] || [ -f "$app/Contents/Resources/engine/libsimplersp.dylib" ] || { echo "libsimplersp.dylib is missing from the app" >&2; exit 1; }
# Drop other platforms' native libraries.
for d in "$app/Contents/Resources/engine/runtimes/"*; do
  [ "$(basename "$d")" = "$rid" ] || rm -rf "$d"
done
find "$app/Contents" -name '*.pdb' -delete

# The optional DRM decoder (see scripts/build-drm.sh). DRM_LIB=path/to/libsimpledream_native.dylib
# uses a ready-built one instead.
if [ -n "${DRM_LIB:-}" ]; then
  cp "$DRM_LIB" "$app/Contents/MacOS/"
  install_name_tool -id "@rpath/$(basename "$DRM_LIB")" "$app/Contents/MacOS/$(basename "$DRM_LIB")"
else
  scripts/build-drm.sh "$rid" "$app/Contents/MacOS"
fi

# The Ulanzi Dial's helper (tools/dial-helper), beside the app where DialLink
# looks for it. Swift's runtime is part of macOS, so nothing else comes with it.
echo "== dial helper ($rid)"
case "$arch" in x64) swift_arch=x86_64 ;; *) swift_arch="$arch" ;; esac
xcrun swiftc -O -target "$swift_arch-apple-macos14.0" tools/dial-helper/dial-helper.swift \
  -o "$app/Contents/MacOS/dial-helper"

cp src/SimpleHPSDR/Assets/AppIcon.icns "$app/Contents/Resources/"
cp LICENSE "$app/Contents/Resources/"
scripts/copy-licenses.sh "$app/Contents/Resources/licenses"   # the engine's and its libraries' too

cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>SimpleHPSDR $version</string>
  <key>CFBundleDisplayName</key><string>SimpleHPSDR</string>
  <key>CFBundleIdentifier</key><string>com.kc2rgw.simplehpsdr</string>
  <key>CFBundleExecutable</key><string>SimpleHPSDR</string>
  <key>CFBundleIconFile</key><string>AppIcon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$version</string>
  <key>CFBundleVersion</key><string>$version</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSMicrophoneUsageDescription</key>
  <string>SimpleHPSDR uses the microphone for transmit audio.</string>
  <key>NSLocalNetworkUsageDescription</key>
  <string>SimpleHPSDR finds and talks to your radio over the local network.</string>
</dict>
</plist>
EOF

echo "== check"
scripts/check-mac-bundle.sh "$app"

echo "== sign (ad-hoc)"
codesign --force --deep --sign - "$app"
codesign --verify --deep --strict "$app"

echo "== dmg"
ditto "$app" "$stage/SimpleHPSDR.app"
ln -s /Applications "$stage/Applications"
dmg="artifacts/SimpleHPSDR-$version-$arch.dmg"
rm -f "$dmg"
# On GitHub's Macs this fails now and then with "Resource busy", so it gets a few tries.
for try in 1 2 3 4 5; do
  hdiutil create -volname "SimpleHPSDR $version" -srcfolder "$stage" -format UDZO -ov "$dmg" >/dev/null && break
  [ "$try" -lt 5 ] || { echo "hdiutil failed $try times" >&2; exit 1; }
  sleep 10
done
rm -rf "$stage"
du -sh "$app" "$dmg"
echo "dmg -> $dmg"
