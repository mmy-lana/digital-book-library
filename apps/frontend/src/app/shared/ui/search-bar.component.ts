import { ChangeDetectionStrategy, Component, computed, input, model, output } from '@angular/core';
import { FormsModule } from '@angular/forms';

/** Debounced full-text search input (specs/02 — SearchBar). */
@Component({
  selector: 'ui-search-bar',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    <div class="relative w-full">
      <svg class="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-ink-faint" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true">
        <path fill-rule="evenodd" d="M9 3.5a5.5 5.5 0 1 0 0 11 5.5 5.5 0 0 0 0-11ZM2 9a7 7 0 1 1 12.45 4.39l3.08 3.08a1 1 0 0 1-1.41 1.41l-3.08-3.08A7 7 0 0 1 2 9Z" clip-rule="evenodd"/>
      </svg>
      <input
        type="search"
        class="h-[44px] w-full rounded-control border border-line bg-paper-raised pl-9 pr-10 text-ink placeholder:text-ink-faint focus-visible:outline-2 focus-visible:outline-accent focus-visible:outline-offset-2"
        [placeholder]="placeholder()"
        [ngModel]="query()"
        (ngModelChange)="onInput($event)"
        (keyup.enter)="submitted.emit(query())"
        [attr.aria-label]="placeholder()"
      />
      @if (query()) {
        <button
          type="button"
          class="absolute right-1 top-1/2 flex h-[38px] w-[38px] -translate-y-1/2 items-center justify-center rounded-pill text-ink-faint hover:text-ink"
          (click)="clear()"
          aria-label="Clear search"
        >
          ×
        </button>
      }
    </div>
  `,
})
export class SearchBarComponent {
  query = model<string>('');
  placeholder = input('Search titles, authors, descriptions…');
  debounceMs = input(300);
  submitted = output<string>();
  cleared = output<void>();

  private timer: ReturnType<typeof setTimeout> | null = null;

  onInput(value: string): void {
    this.query.set(value);
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => this.submitted.emit(this.query()), this.debounceMs());
  }

  clear(): void {
    if (this.timer) clearTimeout(this.timer);
    this.query.set('');
    this.cleared.emit();
    this.submitted.emit('');
  }
}
