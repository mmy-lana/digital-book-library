import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Zero-result / first-run state (specs/02 — EmptyState). */
@Component({
  selector: 'ui-empty-state',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-col items-center gap-3 py-12 text-center">
      <div class="icon" aria-hidden="true">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" class="h-10 w-10">
          @if (icon() === 'book') {
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 6.04A7.5 7.5 0 0 0 4.5 3v13.5A7.5 7.5 0 0 1 12 21a7.5 7.5 0 0 1 7.5-4.5V3a7.5 7.5 0 0 0-7.5 3.04Zm0 0V21" />
          } @else if (icon() === 'search') {
            <circle cx="10" cy="9" r="5.5" />
            <path stroke-linecap="round" d="m14.5 13.5 5 5" />
          } @else {
            <circle cx="12" cy="12" r="8" />
            <path stroke-linecap="round" d="M12 8v4m0 4h.01" />
          }
        </svg>
      </div>
      <h3 class="font-display text-lg font-semibold text-ink">{{ title() }}</h3>
      @if (description()) {
        <p class="max-w-sm text-sm text-ink-soft">{{ description() }}</p>
      }
      @if (actionLabel()) {
        <button type="button" class="action" (click)="actioned.emit()">{{ actionLabel() }}</button>
      }
    </div>
  `,
  styles: `
    .icon { color: var(--color-ink-faint); }
    .action {
      min-height: 44px; padding: 0 1.25rem; margin-top: 0.25rem;
      border-radius: var(--radius-control); border: 1px solid var(--color-accent);
      background: var(--color-accent-soft); color: var(--color-accent); font-weight: 600; cursor: pointer;
    }
    .action:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
  `,
})
export class EmptyStateComponent {
  icon = input('book');
  title = input.required<string>();
  description = input('');
  actionLabel = input('');
  actioned = output<void>();
}
