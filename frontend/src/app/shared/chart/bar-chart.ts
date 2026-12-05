import { translate } from '../../core/i18n/i18n';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  LOCALE_ID,
} from '@angular/core';
import { axisLabel, columnPath, labelEvery, niceTicks } from './chart-scale';

export interface BarDatum {
  key: string;
  /** Short x-axis label. */
  label: string;
  /** Tooltip heading (e.g. the full date). */
  title: string;
  value: number;
  /** Extra tooltip line (e.g. "3 invoices"). */
  detail?: string;
}

const MARGIN = { top: 12, right: 8, bottom: 26, left: 52 };

/**
 * Single-series column chart in plain SVG (no chart library): thin columns with rounded tops, hairline grid,
 * clean ticks, a tooltip on hover/focus. One series, so the page title names it and there is no legend.
 */
@Component({
  selector: 'app-bar-chart',
  template: `
    <div class="chart" [style.height.px]="height()">
      @if (width() > 0) {
        <svg
          [attr.width]="width()"
          [attr.height]="height()"
          role="group"
          [attr.aria-label]="ariaLabel()"
        >
          @for (t of geometry().ticks; track t.value) {
            <line
              aria-hidden="true"
              class="grid"
              [attr.x1]="m.left"
              [attr.x2]="width() - m.right"
              [attr.y1]="t.y"
              [attr.y2]="t.y"
            />
            <text
              aria-hidden="true"
              class="axis"
              [attr.x]="m.left - 8"
              [attr.y]="t.y"
              text-anchor="end"
              dominant-baseline="middle"
            >
              {{ t.label }}
            </text>
          }
          @for (b of geometry().bars; track b.key; let i = $index) {
            <g
              class="bar"
              [class.bar--dim]="active() !== null && active() !== i"
              tabindex="0"
              role="img"
              [attr.aria-label]="b.title + ': ' + format()(b.value)"
              (mouseenter)="active.set(i)"
              (mouseleave)="active.set(null)"
              (focus)="active.set(i)"
              (blur)="active.set(null)"
            >
              <rect
                class="hit"
                [attr.x]="b.bandX"
                [attr.y]="m.top"
                [attr.width]="b.bandWidth"
                [attr.height]="geometry().plotHeight"
              />
              <path class="mark" [attr.d]="b.path" />
            </g>
            @if (b.showLabel) {
              <text
                class="axis"
                aria-hidden="true"
                [attr.x]="b.cx"
                [attr.y]="height() - 6"
                text-anchor="middle"
              >
                {{ b.label }}
              </text>
            }
          }
        </svg>
        @if (tooltip(); as t) {
          <div class="tooltip" [style.left.px]="t.x" [style.top.px]="t.y" role="status">
            <div class="tooltip__title">{{ t.title }}</div>
            <div class="tooltip__value">{{ t.value }}</div>
            @if (t.detail) {
              <div class="tooltip__detail">{{ t.detail }}</div>
            }
          </div>
        }
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    .chart {
      position: relative;
      width: 100%;
    }
    svg {
      display: block;
      overflow: visible;
    }
    .grid {
      stroke: var(--mat-sys-outline-variant);
      stroke-width: 1;
      shape-rendering: crispEdges;
    }
    .axis {
      fill: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-label-small);
    }
    .mark {
      fill: var(--mat-sys-primary);
      transition: opacity 120ms;
    }
    .hit {
      fill: transparent;
    }
    .bar {
      outline: none;
      cursor: default;
    }
    .bar:focus-visible .hit {
      fill: color-mix(in srgb, var(--mat-sys-primary) 8%, transparent);
    }
    .bar--dim .mark {
      opacity: 0.45;
    }
    .tooltip {
      position: absolute;
      transform: translate(-50%, calc(-100% - 8px));
      pointer-events: none;
      padding: 6px 10px;
      border-radius: 8px;
      background: var(--mat-sys-inverse-surface);
      color: var(--mat-sys-inverse-on-surface);
      font: var(--mat-sys-body-small);
      white-space: nowrap;
      z-index: 1;
    }
    .tooltip__title {
      opacity: 0.8;
    }
    .tooltip__value {
      font: var(--mat-sys-title-small);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarChart {
  private readonly locale = inject(LOCALE_ID);
  readonly data = input.required<BarDatum[]>();
  readonly format = input<(value: number) => string>((v) => v.toLocaleString(this.locale));
  readonly height = input(220);
  readonly ariaLabel = input(translate('chart.label'));

  protected readonly m = MARGIN;
  protected readonly width = signal(0);
  protected readonly active = signal<number | null>(null);

  protected readonly geometry = computed(() => {
    const data = this.data();
    const width = this.width();
    const plotWidth = Math.max(0, width - MARGIN.left - MARGIN.right);
    const plotHeight = Math.max(0, this.height() - MARGIN.top - MARGIN.bottom);
    const ticksValues = niceTicks(Math.max(0, ...data.map((d) => d.value)));
    const top = ticksValues.at(-1) ?? 1;
    const y = (v: number) => MARGIN.top + plotHeight - (v / top) * plotHeight;
    const band = data.length ? plotWidth / data.length : 0;
    // Thin marks: at most 24px, never the whole slot; 2px of air between touching bars at minimum.
    const barWidth = Math.max(2, Math.min(24, band * 0.6, band - 2));
    const every = labelEvery(data.length, plotWidth);

    return {
      plotHeight,
      ticks: ticksValues.map((value) => ({
        value,
        y: y(value),
        label: axisLabel(value, top, this.locale),
      })),
      bars: data.map((d, i) => {
        const bandX = MARGIN.left + i * band;
        const cx = bandX + band / 2;
        const barTop = y(Math.max(0, d.value));
        return {
          ...d,
          bandX,
          bandWidth: band,
          cx,
          top: barTop,
          path: columnPath(cx - barWidth / 2, barTop, barWidth, MARGIN.top + plotHeight - barTop),
          showLabel: i % every === 0,
        };
      }),
    };
  });

  protected readonly tooltip = computed(() => {
    const index = this.active();
    const bar = index === null ? undefined : this.geometry().bars[index];
    if (!bar) {
      return null;
    }
    // Keep the tooltip inside the chart horizontally.
    const x = Math.min(Math.max(bar.cx, 70), Math.max(70, this.width() - 70));
    return {
      x,
      y: Math.min(bar.top, this.height() - MARGIN.bottom),
      title: bar.title,
      value: this.format()(bar.value),
      detail: bar.detail,
    };
  });

  constructor() {
    const host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      this.width.set(host.clientWidth);
      if (typeof ResizeObserver !== 'undefined') {
        const observer = new ResizeObserver(() => this.width.set(host.clientWidth));
        observer.observe(host);
        destroyRef.onDestroy(() => observer.disconnect());
      }
    });
  }
}
