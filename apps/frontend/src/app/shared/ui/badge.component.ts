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
    .success { background: color-mix(in srgb, var(--color-spine-green) 14%, transparent); color: var(--color-spine-green); }
    .danger { background: color-mix(in srgb, var(--color-spine-red) 14%, transparent); color: var(--color-spine-red); }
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
  template: `<ui-badge [tone]="tone()" [label]="status()" />`,
  imports: [BadgeComponent],
})
export class StatusBadgeComponent {
  status = input.required<BookStatus>();
  tone = computed(() => statusTone(this.status()));
}
