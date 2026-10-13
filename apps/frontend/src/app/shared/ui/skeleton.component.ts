import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Loading placeholder shapes (specs/02 — Skeleton). */
@Component({
  selector: 'ui-skeleton',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (shape() === 'cover') {
      <div class="cover shimmer rounded-card bg-paper-sunken" aria-hidden="true"></div>
    } @else if (shape() === 'rect') {
      <div class="rect shimmer rounded-control bg-paper-sunken" aria-hidden="true"></div>
    } @else {
      <div class="flex flex-col gap-2" aria-hidden="true">
        @for (i of lineIndexes(); track i) {
          <div class="text shimmer h-3 rounded-pill bg-paper-sunken" [style.width.%]="i % 2 === 0 ? 100 : 70"></div>
        }
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    .cover { aspect-ratio: 2 / 3; width: 100%; }
    .rect { height: 8rem; width: 100%; }
    .shimmer {
      position: relative; overflow: hidden;
    }
    .shimmer::after {
      content: ''; position: absolute; inset: 0;
      background: linear-gradient(90deg, transparent, rgb(255 255 255 / 0.45), transparent);
      animation: shimmer 1.4s infinite;
    }
    @keyframes shimmer { from { transform: translateX(-100%); } to { transform: translateX(100%); } }
    @media (prefers-reduced-motion: reduce) { .shimmer::after { animation: none; } }
  `,
})
export class SkeletonComponent {
  shape = input<'text' | 'rect' | 'cover'>('text');
  lines = input(1);
  lineIndexes(): number[] {
    return Array.from({ length: this.lines() }, (_, i) => i);
  }
}
