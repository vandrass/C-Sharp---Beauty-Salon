/** Pure helpers for the bar chart (kept out of the component so they are easy to unit test). */

/** Clean y-axis ticks from 0 to at least `max`: steps of 1, 2, 2.5 or 5 × 10ⁿ, about `count` of them. */
export function niceTicks(max: number, count = 4): number[] {
  if (!(max > 0)) {
    return [0, 1];
  }
  const rough = max / count;
  const magnitude = 10 ** Math.floor(Math.log10(rough));
  const step =
    [1, 2, 2.5, 5, 10].map((m) => m * magnitude).find((s) => s >= rough) ?? 10 * magnitude;
  const top = Math.ceil(max / step) * step;
  const ticks: number[] = [];
  for (let v = 0; v <= top + step / 2; v += step) {
    ticks.push(Math.round(v * 100) / 100);
  }
  return ticks;
}

/** Axis label: in full under 10,000, compact above (10K, 1.5M). One style per axis, decided by the top tick. */
export function axisLabel(value: number, top: number, locale = 'en-US'): string {
  if (top < 10_000) {
    return value.toLocaleString(locale);
  }
  return new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 1 }).format(
    value,
  );
}

/** Show every n-th x label so they never collide (each needs about `minLabelWidth` px). */
export function labelEvery(count: number, plotWidth: number, minLabelWidth = 56): number {
  if (count <= 0) {
    return 1;
  }
  const fits = Math.max(1, Math.floor(plotWidth / minLabelWidth));
  return Math.max(1, Math.ceil(count / fits));
}

/** SVG path for a column with a rounded top (data end) and a square base. */
export function columnPath(
  x: number,
  y: number,
  width: number,
  height: number,
  radius = 4,
): string {
  if (height <= 0) {
    return '';
  }
  const r = Math.min(radius, width / 2, height);
  const bottom = y + height;
  return [
    `M${x},${bottom}`,
    `V${y + r}`,
    `Q${x},${y} ${x + r},${y}`,
    `H${x + width - r}`,
    `Q${x + width},${y} ${x + width},${y + r}`,
    `V${bottom}`,
    'Z',
  ].join(' ');
}
