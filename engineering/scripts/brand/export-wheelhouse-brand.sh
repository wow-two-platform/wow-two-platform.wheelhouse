#!/usr/bin/env bash
# Exports the Wheelhouse artwork from the SVG masters: the four product icons and the two splash logos as
# self-contained SVGs, and the rasters a platform without SVG needs (the favicon PNG fallbacks, the iOS touch icon)
# plus the guide's review sheet.
# Usage: export-wheelhouse-brand.sh [out-root]
# Without out-root it overwrites the committed files; with one it writes the same repository paths under out-root.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
out_root="${1:-$repo}"
mkdir -p "$out_root"

node "$here/render-wheelhouse-brand.mjs" "$repo" "$(cd "$out_root" && pwd)"
