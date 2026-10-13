import { ChangeDetectionStrategy, Component, computed, input, model, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import type { ReadingItemStatus, ReviewDto } from '@db/shared';
import { RatingStarsComponent } from './rating-stars.component';

/** Review display card (ui-review-card, specs/02). */
@Component({
  selector: 'ui-review-card',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RatingStarsComponent],
  template: `
    <article class="rounded-card bg-paper-raised border border-line p-4">
      <div class="flex items-center justify-between gap-2">
        <div class="flex items-center gap-2">
          <ui-rating-stars [value]="review().rating" size="sm" />
          <span class="text-sm font-medium text-ink">{{ review().user.displayName }}</span>
        </div>
        <time class="text-xs text-ink-faint" [attr.datetime]="review().createdAt">{{ dateLabel() }}</time>
      </div>
      @if (review().title) {
        <h4 class="mt-2 font-display text-base font-semibold text-ink">{{ review().title }}</h4>
      }
      @if (review().body) {
        <p class="mt-1 text-sm leading-relaxed text-ink-soft">{{ review().body }}</p>
      }
      @if (!review().isPublished) {
        <p class="mt-2 text-xs text-ink-faint">Unpublished — visible to moderators only.</p>
      }
    </article>
  `,
})
export class ReviewCardComponent {
  review = input.required<ReviewDto>();
  edited = output<void>();

  dateLabel(): string {
    return new Date(this.review().createdAt).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' });
  }
}

const ITEM_STATUSES: ReadingItemStatus[] = ['WantToRead', 'Reading', 'Finished', 'Paused'];

/** Reading-item status changer (ui-status-select, specs/02). */
@Component({
  selector: 'ui-status-select',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    <label class="sr-only" [for]="'status-' + label()">Reading status</label>
    <select
      [id]="'status-' + label()"
      class="select"
      [ngModel]="status()"
      (ngModelChange)="statusChanged.emit($event)"
    >
      @for (s of itemStatuses; track s) {
        <option [value]="s">{{ s }}</option>
      }
    </select>
  `,
  styles: `
    .select {
      min-height: 44px; border-radius: var(--radius-control); border: 1px solid var(--color-line);
      background: var(--color-paper-raised); color: var(--color-ink); padding: 0 0.5rem; font-size: 0.875rem;
    }
    .select:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  `,
})
export class StatusSelectComponent {
  status = model.required<ReadingItemStatus>();
  label = input('');
  statusChanged = output<ReadingItemStatus>();

  readonly itemStatuses = ITEM_STATUSES;
}
