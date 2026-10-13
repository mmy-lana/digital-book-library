import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

/** Read-only display or interactive rating input (specs/02 — RatingStars). */
@Component({
  selector: 'ui-rating-stars',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (interactive()) {
      <div class="flex" role="radiogroup" [attr.aria-label]="ariaLabel()">
        @for (star of stars(); track star.value) {
          <button
            type="button"
            role="radio"
            [attr.aria-checked]="star.filled"
            [attr.aria-label]="star.value + ' star' + (star.value === 1 ? '' : 's')"
            class="flex h-[44px] w-[44px] items-center justify-center"
            (click)="changed.emit(star.value)"
          >
            <span class="star text-[var(--color-gold)]" [class.filled]="star.filled">{{ star.glyph }}</span>
          </button>
        }
      </div>
    } @else {
      <span class="inline-flex items-center gap-0.5" [attr.aria-label]="displayLabel()">
        @for (star of stars(); track $index) {
          <span class="text-[var(--color-gold)]" [class.filled]="star.filled" aria-hidden="true">{{ star.glyph }}</span>
        }
      </span>
    }
  `,
  styles: `
    .star, span:not(:last-child) { font-size: 1rem; line-height: 1; }
    .star { color: var(--color-line); }
    .star.filled { color: var(--color-gold); }
    .interactive span { min-width: 44px; min-height: 44px; }
  `,
})
export class RatingStarsComponent {
  value = input.required<number>();
  interactive = input(false);
  size = input<'sm' | 'md'>('sm');
  changed = output<number>();

  readonly ariaLabel = 'Rate from 1 to 5 stars';

  stars = computed(() => {
    const value = Math.max(0, Math.min(5, this.value()));
    return Array.from({ length: 5 }, (_, i) => {
      const starValue = i + 1;
      const filled = value >= starValue - 0.25;
      return { value: starValue, filled, glyph: filled ? '★' : '☆' };
    });
  });

  displayLabel(): string {
    return `${this.value()} out of 5 stars`;
  }
}
