# scripts/brand/

The scripts that rebuild Wheelhouse's SVG masters, export the product icons, the splash logos and every raster from
them, and verify all of them. The artwork, its sizes and its usage live in the brand guide, `product/brand/brand.md`.
Each script runs from anywhere in the repository.

| Script | Does |
|---|---|
| `build-wheelhouse-svg.py <out-dir>` | builds the three SVG masters, `wheelhouse-symbol.svg`, `wheelhouse-lockup.svg` and `favicon.svg`, into `out-dir`, from constructed geometry: the boat's filleted polygons and the lettering's stems and bowls |
| `export-wheelhouse-brand.sh [out-root]` | exports from the masters the four product icons in `product/brand/icons/`, the splash logos `public/lockup-{light,dark}.svg`, and the rasters: the favicon PNG fallbacks, the iOS touch icon and the review sheet. Without `out-root` it overwrites the committed files; with one it writes the same repository paths under `out-root` |
| `render-wheelhouse-brand.mjs <repo> <out-root>` | the exporter the export calls: each themed SVG as the master's paths with its theme's fills written in and no style block, and one Chromium page per raster, at the file's path, pixel size, palette and background. `--overlay <png>` renders the lockup on the raster's frame instead |
| `verify-wheelhouse-brand.sh` | replays the build and the export into a temporary directory and compares them with the repository: SVGs byte for byte, rasters by decoded RGBA pixels; exits non-zero on any difference or missing file. It then prints the overlay IoU against `product/brand/soft-folds/wheelhouse-wordmark.png`, a sanity check and never a gate |

## Run

```sh
python3 engineering/scripts/brand/build-wheelhouse-svg.py /tmp/wheelhouse-svg   # then copy the masters to their app paths
bash engineering/scripts/brand/export-wheelhouse-brand.sh                        # rewrite icons, splash logos, rasters
bash engineering/scripts/brand/verify-wheelhouse-brand.sh                        # replay and compare
```

The masters live in `apps/web/src/presentation/shell/assets/` (`wheelhouse-symbol.svg`, `wheelhouse-lockup.svg`) and
`apps/web/public/favicon.svg`. After a master changes, run the export, then the verify, and record the new hashes in
the brand guide. Icons, logos and illustrations ship as SVG; a raster is exported only where a platform reads no SVG.
`export-app-icons.py` and `export-icon-set.py` one folder up wrote the retired PNG files and are superseded by these.

## Runtime dependencies

- Python 3, standard library for the build; Pillow for the verify's pixel comparison and IoU.
- Node with `@playwright/test` and Playwright's Chromium. The renderer resolves Playwright from `apps/web`; that app
  does not depend on it, so point `BRAND_PLAYWRIGHT_FROM` at a package directory that does (any app with
  `@playwright/test` installed, such as harvest's `apps/web`).
- A raster is identical only from the same Chromium build: after a Playwright upgrade, the verify can report pixel
  deltas until the export runs again.
