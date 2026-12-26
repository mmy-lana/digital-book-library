import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { BookStatus } from '@db/shared';

export type BadgeTone = 'neutral' | 'success' | 'danger' | 'accent';

@Component({
  selector: 'ui-badge',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [class]="toneClass()" role="status">{{ label() }}</span>`,
  styles: `
    span {
      display: inline-flex; align-items: center; padding: 0.125rem 0.625rem;
      border-radius: var(--radius-pill); font-size: 0.75rem; font-weight: 600; line-height: 1.4;
      letter-spacing: 0.01em;
    }
    .neutral { background: var(--color-paper-sunken); color: var(--color-ink-soft); }
    .success { background: #E8EDEA; color: #2F533C; }
    .danger { background: #F4E7E6; color: #8A2F23; }
    .accent { background: var(--color-accent-soft); color: var(--color-accent); }
  `,
})
export class BadgeComponent {
  tone = input<BadgeTone>('neutral');
  label = input.required<string>();
  toneClass(): string {
    return this.tone();
  }
}

/** Maps a BookStatus to its badge tone per specs/02 (Available=green, OnLoan=red, others faint). */
/** Human-readable label for a book status (the API enum is `OnLoan`, the UI says "On loan"). */
export function statusLabel(status: BookStatus): string {
  switch (status) {
    case 'Available': return 'Available';
    case 'OnLoan': return 'On loan';
    case 'InCataloguing': return 'In cataloguing';
    case 'Retired': return 'Retired';
  }
}

export function statusTone(status: BookStatus): BadgeTone {
  switch (status) {
    case 'Available': return 'success';
    case 'OnLoan': return 'danger';
    default: return 'neutral';
  }
}

@Component({
  selector: 'ui-status-badge',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ui-badge [tone]="tone()" [label]="label()" />`,
  imports: [BadgeComponent],
})
export class StatusBadgeComponent {
  status = input.required<BookStatus>();
  tone = computed(() => statusTone(this.status()));
  label = computed(() => statusLabel(this.status()));
}
