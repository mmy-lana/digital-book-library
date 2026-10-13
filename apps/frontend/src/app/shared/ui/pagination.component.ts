import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Explicit page controls (specs/02 — Pagination). */
@Component({
  selector: 'ui-pagination',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="flex items-center justify-center gap-1" aria-label="Pagination">
      <button type="button" class="ctrl" [disabled]="page() <= 1" (click)="go(1)" aria-label="First page">«</button>
      <button type="button" class="ctrl" [disabled]="page() <= 1" (click)="go(page() - 1)" aria-label="Previous page">‹</button>

      @if (isNarrow()) {
        <span class="px-2 text-sm text-ink-soft">Page {{ page() }} of {{ totalPages() }}</span>
      } @else {
        @for (p of pages(); track p) {
          @if (p === -1) {
            <span class="px-1 text-ink-faint" aria-hidden="true">…</span>
          } @else {
            <button
              type="button"
              class="ctrl num"
              [attr.aria-current]="p === page() ? 'page' : null"
              [class.active]="p === page()"
              (click)="go(p)"
            >{{ p }}</button>
          }
        }
      }

      <button type="button" class="ctrl" [disabled]="page() >= totalPages()" (click)="go(page() + 1)" aria-label="Next page">›</button>
      <button type="button" class="ctrl" [disabled]="page() >= totalPages()" (click)="go(totalPages())" aria-label="Last page">»</button>
    </nav>
  `,
  styles: `
    .ctrl {
      display: inline-flex; align-items: center; justify-content: center;
      min-width: 44px; min-height: 44px; padding: 0 0.5rem;
      border-radius: var(--radius-control); border: 1px solid transparent;
      background: transparent; color: var(--color-ink-soft); font-weight: 500; cursor: pointer;
    }
    .ctrl:hover:not(:disabled) { background: var(--color-paper-sunken); color: var(--color-ink); }
    .ctrl:disabled { opacity: 0.4; cursor: not-allowed; }
    .ctrl.active { background: var(--color-accent); color: #fff; }
    .ctrl:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
  `,
})
export class PaginationComponent {
  page = input.required<number>();
  totalPages = input.required<number>();
  pageSize = input.required<number>();
  totalCount = input.required<number>();
  changed = output<number>();

  isNarrow(): boolean {
    return typeof window !== 'undefined' && window.innerWidth < 768;
  }

  pages(): number[] {
    const total = this.totalPages();
    const current = this.page();
    if (total <= 7) return Array.from({ length: total }, (_, i) => i + 1);
    const window = new Set<number>([1, total, current - 1, current, current + 1]);
    const list: number[] = [];
    let previous = 0;
    for (let p = 1; p <= total; p++) {
      if (window.has(p) || p <= 2 || p >= total - 1) {
        if (previous && p - previous > 1) list.push(-1);
        list.push(p);
        previous = p;
      }
    }
    return list;
  }

  go(page: number): void {
    if (page >= 1 && page <= this.totalPages() && page !== this.page()) this.changed.emit(page);
  }
}
