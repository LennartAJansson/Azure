import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Reading } from '../core/reading-store';

interface Point { x: number; y: number }

/**
 * Enkelt linjediagram i ren SVG - inga diagrambibliotek, så det går att läsa och förklara på lektionen.
 * X = mättid, Y = valt värde. Y-axeln skalas efter data med lite luft.
 */
@Component({
  selector: 'app-line-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <figure>
      <figcaption>
        <span class="title" [style.color]="color()">{{ title() }}</span>
        @if (last(); as v) {
          <span class="value">{{ v }} {{ unit() }}</span>
        }
      </figcaption>
      <svg [attr.viewBox]="'0 0 ' + w + ' ' + h" preserveAspectRatio="none" role="img" [attr.aria-label]="title()">
        @for (t of yTicks(); track t.y) {
          <line [attr.x1]="padL" [attr.x2]="w - padR" [attr.y1]="t.y" [attr.y2]="t.y" class="grid" />
          <text [attr.x]="padL - 6" [attr.y]="t.y + 4" class="tick" text-anchor="end">{{ t.label }}</text>
        }
        @for (t of xTicks(); track t.x) {
          <text [attr.x]="t.x" [attr.y]="h - 6" class="tick" text-anchor="middle">{{ t.label }}</text>
        }
        @if (path(); as d) {
          <path [attr.d]="d" fill="none" [attr.stroke]="color()" stroke-width="2" stroke-linejoin="round" />
        } @else {
          <text [attr.x]="w / 2" [attr.y]="h / 2" class="tick" text-anchor="middle">Väntar på data…</text>
        }
      </svg>
    </figure>
  `,
  styles: `
    figure { margin: 0; background: var(--panel); border-radius: 8px; padding: 12px 14px; }
    figcaption { display: flex; justify-content: space-between; align-items: baseline; margin-bottom: 4px; }
    .title { font-weight: 600; }
    .value { font-variant-numeric: tabular-nums; color: var(--text); font-size: 1.25rem; }
    svg { width: 100%; height: 190px; display: block; }
    .grid { stroke: #2b3643; stroke-width: 1; }
    .tick { fill: var(--muted); font-size: 11px; }
  `,
})
export class LineChart {
  readonly title = input.required<string>();
  readonly unit = input('');
  readonly color = input('#4cc9f0');
  readonly readings = input.required<readonly Reading[]>();
  readonly value = input.required<(r: Reading) => number>();
  readonly decimals = input(1);

  protected readonly w = 600;
  protected readonly h = 190;
  protected readonly padL = 46;
  protected readonly padR = 10;
  private readonly padT = 8;
  private readonly padB = 22;

  private readonly series = computed(() => {
    const f = this.value();
    return this.readings().map((r) => ({ t: Date.parse(r.measuredAt), v: f(r) }));
  });

  private readonly bounds = computed(() => {
    const s = this.series();
    if (s.length === 0) return null;
    let minV = Infinity, maxV = -Infinity;
    for (const p of s) { minV = Math.min(minV, p.v); maxV = Math.max(maxV, p.v); }
    const span = Math.max(maxV - minV, 0.5);
    const pad = span * 0.15;
    return { minT: s[0].t, maxT: Math.max(s[s.length - 1].t, s[0].t + 1), minV: minV - pad, maxV: maxV + pad };
  });

  private readonly points = computed<Point[]>(() => {
    const b = this.bounds();
    if (!b) return [];
    const plotW = this.w - this.padL - this.padR;
    const plotH = this.h - this.padT - this.padB;
    return this.series().map((p) => ({
      x: this.padL + ((p.t - b.minT) / (b.maxT - b.minT)) * plotW,
      y: this.padT + (1 - (p.v - b.minV) / (b.maxV - b.minV)) * plotH,
    }));
  });

  protected readonly path = computed(() => {
    const pts = this.points();
    if (pts.length === 0) return '';
    return pts.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ');
  });

  protected readonly last = computed(() => {
    const s = this.series();
    return s.length ? s[s.length - 1].v.toFixed(this.decimals()) : null;
  });

  protected readonly yTicks = computed(() => {
    const b = this.bounds();
    if (!b) return [];
    const plotH = this.h - this.padT - this.padB;
    return [0, 0.5, 1].map((f) => ({
      y: this.padT + (1 - f) * plotH,
      label: (b.minV + f * (b.maxV - b.minV)).toFixed(this.decimals()),
    }));
  });

  protected readonly xTicks = computed(() => {
    const b = this.bounds();
    if (!b) return [];
    const plotW = this.w - this.padL - this.padR;
    return [0, 0.5, 1].map((f) => ({
      x: this.padL + f * plotW,
      label: new Date(b.minT + f * (b.maxT - b.minT)).toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' }),
    }));
  });
}
