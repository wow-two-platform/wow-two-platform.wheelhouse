<script lang="ts">
/** Sizes the Wheelhouse logo and picks its form. */
export interface BrandLogoProps {
  /** Shows the symbol alone, where the lettering does not fit: the icon rail and the phone's top bar. */
  readonly compact?: boolean;
  /** The rendered height in CSS pixels; the symbol's frame and the lettering share it. */
  readonly height?: number;
}

/** The symbol frame's width over its height (308 x 163 units), so a host can place the symbol before it renders. */
export const BrandSymbolAspect = 308 / 163;
</script>
<script setup lang="ts">
import lockup from '../assets/wheelhouse-lockup.svg?raw';
import symbol from '../assets/wheelhouse-symbol.svg?raw';

/**
 * The Wheelhouse logo, drawn inline from the vector masters: the Soft folds boat and, unless `compact`, the lettering
 * beside it. The symbol is one element in one frame in both forms, so the sidebar's rail and its open header draw it
 * unmoved and opening only reveals the lettering (shell.md § Bar). Both frames come from the lockup's 1,173 x 163
 * units at one scale: the symbol is its first 308 units and the lettering the rest, so the pair keeps the lockup's
 * spacing. The root sets `--wh-logo-ink` per theme; the gray fold stays in both. Artwork and sizes:
 * `product/brand/brand.md`.
 */
defineOptions({ name: 'BrandLogo' });
const props = withDefaults(defineProps<BrandLogoProps>(), { compact: false, height: 24 });
defineSlots<{}>();

/** Each `<path>` of an SVG source: its fill role (`ink` or `fold`) and its outline. */
function pathsOf(svg: string) {
  return [...svg.matchAll(/<path class="(\w+)" d="([^"]+)"/g)].map(([, role, d]) => ({
    fill: `var(--wh-logo-${role})`,
    d,
  }));
}

const symbolPaths = pathsOf(symbol);
const letteringPaths = pathsOf(lockup.slice(lockup.indexOf('<g id="lettering"')));
</script>
<template>
  <span class="inline-flex shrink-0 [--wh-logo-fold:#8A8A89] [--wh-logo-ink:#0A0B09] dark:[--wh-logo-ink:#FFFFFF]">
    <svg
      viewBox="0 0 308 163"
      :width="Math.round(props.height * BrandSymbolAspect * 100) / 100"
      :height="props.height"
      :role="props.compact ? 'img' : undefined"
      :aria-label="props.compact ? 'Wheelhouse' : undefined"
      :aria-hidden="props.compact ? undefined : 'true'"
    >
      <path v-for="path in symbolPaths" :key="path.fill" :d="path.d" :style="{ fill: path.fill }" />
    </svg>
    <svg
      v-if="!props.compact"
      viewBox="308 0 865 163"
      :width="Math.round(((props.height * 865) / 163) * 100) / 100"
      :height="props.height"
      role="img"
      aria-label="Wheelhouse"
    >
      <path v-for="path in letteringPaths" :key="path.d" :d="path.d" :style="{ fill: path.fill }" />
    </svg>
  </span>
</template>
