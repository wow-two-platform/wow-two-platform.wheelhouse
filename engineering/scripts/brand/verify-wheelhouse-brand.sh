#!/usr/bin/env bash
# Replays the Wheelhouse artwork into a temporary directory and checks it against the repository: the SVG build and the
# exported SVGs byte for byte, every raster export by its decoded RGBA pixels. Exits non-zero on any difference.
# Then reports, as a sanity check only, the overlay IoU of the lockup against the approved Soft folds raster.
# Usage: verify-wheelhouse-brand.sh
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
web=engineering/codebase/wheelhouse.frontend-services/apps/web
work="$(mktemp -d "${TMPDIR:-/tmp}/wheelhouse-brand.XXXXXX")"
trap 'rm -rf -- "$work"' EXIT
status=0

python3 "$here/build-wheelhouse-svg.py" "$work/svg" > /dev/null
for master in "$web/src/presentation/shell/assets/wheelhouse-symbol.svg" \
  "$web/src/presentation/shell/assets/wheelhouse-lockup.svg" "$web/public/favicon.svg"; do
  if cmp -s "$work/svg/$(basename "$master")" "$repo/$master"; then
    echo "same bytes   $master"
  else
    echo "DIFFERS      $master"
    status=1
  fi
done

node "$here/render-wheelhouse-brand.mjs" "$repo" "$work/export" > /dev/null
node "$here/render-wheelhouse-brand.mjs" "$repo" --overlay "$work/overlay.png" > /dev/null
python3 - "$repo" "$work/export" "$work/overlay.png" << 'PY' || status=1
import os
import sys
from PIL import Image

repo, replay, overlay = sys.argv[1:4]
failed = False
for root, _, names in sorted(os.walk(replay)):
    for name in sorted(names):
        path = os.path.relpath(os.path.join(root, name), replay)
        if not os.path.exists(os.path.join(repo, path)):
            failed = True
            print(f'MISSING      {path}')
            continue
        if name.endswith('.svg'):
            with open(os.path.join(replay, path), 'rb') as a, open(os.path.join(repo, path), 'rb') as b:
                same = a.read() == b.read()
            failed = failed or not same
            print(f'{"same bytes" if same else "DIFFERS":<13}{path}')
            continue
        fresh = Image.open(os.path.join(replay, path)).convert('RGBA')
        committed = Image.open(os.path.join(repo, path)).convert('RGBA')
        if fresh.size == committed.size and fresh.tobytes() == committed.tobytes():
            print(f'same pixels  {path}  {fresh.size[0]}x{fresh.size[1]}')
            continue
        failed = True
        if fresh.size != committed.size:
            print(f'DIFFERS      {path}  size {committed.size} -> {fresh.size}')
            continue
        deltas = [max(abs(a - b) for a, b in zip(p, q)) for p, q in zip(fresh.getdata(), committed.getdata())]
        print(f'DIFFERS      {path}  {sum(d > 0 for d in deltas)} pixels, max channel delta {max(deltas)}')

# Sanity check, never a gate: the redraw reads as the raster mark, so the opaque areas overlap closely.
raster = Image.open(os.path.join(repo, 'product/brand/soft-folds/wheelhouse-wordmark.png')).getchannel('A')
drawn = Image.open(overlay).convert('RGBA').getchannel('A')
for part, box in (('symbol', (0, 0, 306, 163)), ('lettering', (306, 0, 1173, 163))):
    a, b = [ch > 127 for ch in raster.crop(box).getdata()], [ch > 127 for ch in drawn.crop(box).getdata()]
    both, either = sum(p and q for p, q in zip(a, b)), sum(p or q for p, q in zip(a, b))
    print(f'overlay IoU  {part}  {both / either:.3f}')
sys.exit(1 if failed else 0)
PY

exit "$status"
