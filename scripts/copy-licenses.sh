#!/bin/sh
# Put the licence texts that must travel with every package into one folder:
# SimpleHPSDR's own licence, and Station Engine's licence, attributions and
# third-party notices and licence texts. Every packaging script calls this, so
# all five packages (deb, rpm, Arch, Mac, Windows) carry the same set. The DRM
# decoder's licences are separate (drm-licenses, from scripts/build-drm.sh).
# Usage: scripts/copy-licenses.sh <folder>
set -eu
cd "$(dirname "$0")/.."
out="$1"
eng=external/station-engine
rm -rf "$out"
mkdir -p "$out/engine/THIRD-PARTY-LICENSES"
cp LICENSE "$out/SimpleHPSDR-LICENSE"
for f in LICENSE LICENSE.GPL-2.0 ATTRIBUTIONS.md THIRD-PARTY-NOTICES.md RADE-LGPL-SECTION-3-NOTICE.md; do
  cp "$eng/$f" "$out/engine/"
done
cp "$eng"/THIRD-PARTY-LICENSES/* "$out/engine/THIRD-PARTY-LICENSES/"
cat > "$out/README.txt" << 'TXT'
Licences of SimpleHPSDR and what it comes with

SimpleHPSDR-LICENSE
    SimpleHPSDR itself: GNU General Public License, version 3 or later.
engine/LICENSE
    Station Engine, which SimpleHPSDR runs: what covers which part, then the
    GNU General Public License, version 3.
engine/LICENSE.GPL-2.0
    Version 2, for the engine files that are under version 2 or later.
engine/ATTRIBUTIONS.md
    Where the engine's code comes from.
engine/THIRD-PARTY-NOTICES.md and engine/THIRD-PARTY-LICENSES/
    The libraries that come with the engine (WDSP, FFTW, miniaudio, Codec2,
    RADE, libusb and others) and their licence texts.
engine/RADE-LGPL-SECTION-3-NOTICE.md
    The notice for the FreeDV RADE parts.

The DRM decoder's licences are in the drm-licenses folder beside the program;
the DeepCW model's licence is in its DeepCw folder.

Source code: https://github.com/kingsqueak/SimpleHPSDR and
https://github.com/kingsqueak/station-engine
TXT
find "$out" -type f -exec chmod 0644 {} +
find "$out" -type d -exec chmod 0755 {} +
# A package without these is not one to publish.
for f in SimpleHPSDR-LICENSE engine/LICENSE engine/LICENSE.GPL-2.0 engine/THIRD-PARTY-NOTICES.md \
         engine/RADE-LGPL-SECTION-3-NOTICE.md engine/THIRD-PARTY-LICENSES/WDSP-LICENSE; do
  [ -s "$out/$f" ] || { echo "licence file missing: $out/$f" >&2; exit 1; }
done
