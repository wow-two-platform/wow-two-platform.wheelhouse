// Exports the Wheelhouse artwork from the SVG masters: the product icons and the splash logos as self-contained SVGs
// with each theme's fills written in, and every raster rendered in Playwright Chromium at its repository path and
// pixel size.
// Usage: node render-wheelhouse-brand.mjs <repo> <out-root>       each file lands at <out-root>/<its repository path>
//        node render-wheelhouse-brand.mjs <repo> --overlay <png>   the lockup on the raster's 1,173 x 163 frame
// Playwright resolves from apps/web; set BRAND_PLAYWRIGHT_FROM to another package directory that has it.
import { createRequire } from 'node:module';
import { mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

const [repo, outRoot, overlayPng] = process.argv.slice(2);
if (!repo || !outRoot || (outRoot === '--overlay' && !overlayPng)) {
  console.error('Usage: node render-wheelhouse-brand.mjs <repo> <out-root> | <repo> --overlay <png>');
  process.exit(2);
}

const web = 'engineering/codebase/wheelhouse.frontend-services/apps/web';
const from = process.env.BRAND_PLAYWRIGHT_FROM || join(repo, web);
const { chromium } = createRequire(join(from, 'package.json'))('@playwright/test');

const masters = {
  symbol: `${web}/src/presentation/shell/assets/wheelhouse-symbol.svg`,
  lockup: `${web}/src/presentation/shell/assets/wheelhouse-lockup.svg`,
  favicon: `${web}/public/favicon.svg`,
};
const read = (master) => readFileSync(join(repo, masters[master]), 'utf8');

// Palettes: the SVG fill falls back to the light one; a host sets the dark one through the custom property.
const light = '';
const dark = '--wh-logo-ink:#FFFFFF';
const fills = {
  light: { ink: '#0A0B09', fold: '#8A8A89' },
  dark: { ink: '#FFFFFF', fold: '#8A8A89' },
};

// Inline, as the console draws it: the host's custom properties pick the palette.
const inline = (master, width, height, palette, at = [0, 0]) =>
  `<div style="position:absolute;left:${at[0]}px;top:${at[1]}px;${palette}">` +
  read(master).replace('<svg ', `<svg width="${width}" height="${height}" `) +
  '</div>';

// As an image, as a browser tab draws a favicon: the file's own prefers-color-scheme block picks the palette.
const image = (master, size) =>
  `<img src="data:image/svg+xml;base64,${Buffer.from(read(master)).toString('base64')}" ` +
  `width="${size}" height="${size}" style="position:absolute;left:0;top:0">`;

// A themed copy: the master's geometry unchanged, its style block dropped and each class replaced by the theme's
// fill, so the file reads the same in any host and never consults prefers-color-scheme or a custom property.
const themed = (master, theme) => {
  const svg = read(master)
    .replace(/<style>[^<]*<\/style>/, '')
    .replace(/class="(ink|fold)"/g, (_, role) => `fill="${fills[theme][role]}"`);
  if (/<style|class=|var\(|<script|href=/.test(svg)) throw new Error(`${master} (${theme}) is not self-contained`);
  return svg;
};
const svgs = [
  { file: 'product/brand/icons/short-colored-light.svg', svg: themed('symbol', 'light') },
  { file: 'product/brand/icons/short-colored-dark.svg', svg: themed('symbol', 'dark') },
  { file: 'product/brand/icons/full-colored-light.svg', svg: themed('lockup', 'light') },
  { file: 'product/brand/icons/full-colored-dark.svg', svg: themed('lockup', 'dark') },
  // The first-load splash in index.html draws before any script, so it shows one file per theme.
  { file: `${web}/public/lockup-light.svg`, svg: themed('lockup', 'light') },
  { file: `${web}/public/lockup-dark.svg`, svg: themed('lockup', 'dark') },
];

const tile = (colour, width, height, top = 0) =>
  `<div style="position:absolute;left:0;top:${top}px;width:${width}px;height:${height}px;background:${colour}"></div>`;

// The guide's review: the lockup 22 px high, and the symbol at 12, 16, 20 and 24 px high, on both surfaces.
const reviewRow = (surface, palette, top) =>
  tile(surface, 460, 60, top) +
  inline('lockup', 158.3, 22, palette, [16, top + 19]) +
  [[12, 200, 24], [16, 236, 22], [20, 280, 20], [24, 334, 18]]
    .map(([size, x, y]) => inline('symbol', (size * 308) / 163, size, palette, [x, top + y]))
    .join('');

const rasters = [
  { file: `${web}/public/favicon.png`, size: [64, 64], scheme: 'light', html: image('favicon', 64) },
  { file: `${web}/public/favicon-dark.png`, size: [64, 64], scheme: 'dark', html: image('favicon', 64) },
  {
    file: `${web}/public/apple-touch-icon.png`,
    size: [180, 180],
    opaque: true,
    html: tile('#2B5442', 180, 180) + inline('symbol', 144, (144 * 163) / 308, dark, [18, 90 - (72 * 163) / 308]),
  },
  {
    file: 'product/brand/review/wheelhouse-review.png',
    size: [460, 120],
    opaque: true,
    html: reviewRow('#FFFFFF', light, 0) + reviewRow('#121917', dark, 60),
  },
];
const overlay = [{ file: overlayPng, size: [1173, 163], html: inline('lockup', 1173, 163, light) }];

if (outRoot !== '--overlay') {
  for (const { file, svg } of svgs) {
    const out = join(outRoot, file);
    mkdirSync(dirname(out), { recursive: true });
    writeFileSync(out, svg);
    console.log(`${file}\tsvg\t${statSync(out).size} bytes`);
  }
}

const browser = await chromium.launch();
try {
  for (const { file, size: [width, height], scheme = 'light', opaque = false, html } of
    outRoot === '--overlay' ? overlay : rasters) {
    const out = outRoot === '--overlay' ? file : join(outRoot, file);
    mkdirSync(dirname(out), { recursive: true });
    const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: 1, colorScheme: scheme });
    await page.setContent(
      '<!doctype html><html><head><style>svg{display:block}</style></head>' +
        `<body style="margin:0;background:transparent">${html}</body></html>`,
    );
    await page.screenshot({ path: out, omitBackground: !opaque, clip: { x: 0, y: 0, width, height } });
    await page.close();
    console.log(`${file}\t${width}x${height}\t${statSync(out).size} bytes`);
  }
} finally {
  await browser.close();
}
