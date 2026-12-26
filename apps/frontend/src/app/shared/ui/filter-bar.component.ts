import { ChangeDetectionStrategy, Component, input, model, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import type { BookStatus, GenreDto } from '@db/shared';
import { statusLabel } from './badge.component';

const STATUSES: BookStatus[] = ['Available', 'OnLoan', 'InCataloguing', 'Retired'];

/** Genre chips + status select (ui-filter-bar, specs/02). */
@Component({
  selector: 'ui-filter-bar',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-wrap items-center gap-2">
      <div class="chips" role="group" aria-label="Filter by genre">
        <button
          type="button"
          class="chip"
          [class.active]="!genre()"
          (click)="genre.set(''); genreChanged.emit('')"
        >All</button>
        @for (g of genres(); track g.id) {
          <button
            type="button"
            class="chip"
            [class.active]="genre() === g.name"
            (click)="genre.set(g.name); genreChanged.emit(g.name)"
          >{{ g.name }}</button>
        }
      </div>
      <label class="sr-only" for="status-filter">Filter by status</label>
      <select
        id="status-filter"
        class="select"
        [ngModel]="status()"
        (ngModelChange)="status.set($event); statusChanged.emit($event)"
      >
        <option value="">Any status</option>
        @for (s of statuses; track s) {
          <option [value]="s">{{ label(s) }}</option>
        }
      </select>
    </div>
  `,
  styles: `
    .chip {
      min-height: 44px; padding: 0 0.875rem; border-radius: var(--radius-pill);
      border: 1px solid var(--color-line); background: var(--color-paper-raised);
      color: var(--color-ink-soft); font-size: 0.8125rem; font-weight: 500; cursor: pointer;
    }
    .chip.active { background: var(--color-accent-soft); border-color: var(--color-accent); color: var(--color-accent); }
    .chip:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
    .select {
      min-height: 44px; border-radius: var(--radius-control); border: 1px solid var(--color-line);
      background: var(--color-paper-raised); color: var(--color-ink); padding: 0 0.5rem;
    }
    .select:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  `,
  imports: [FormsModule],
})
export class FilterBarComponent {
  /** Human status label for the option text ("On loan", not the enum value). */
  label(status: BookStatus): string {
    return statusLabel(status);
  }

  genres = input.required<GenreDto[]>();
  genre = model<string>('');
  status = model<BookStatus | ''>('');
  genreChanged = output<string>();
  statusChanged = output<BookStatus | ''>();

  readonly statuses = STATUSES;
}
