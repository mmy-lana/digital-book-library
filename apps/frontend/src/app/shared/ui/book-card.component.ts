import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { BookSummaryDto } from '@db/shared';
import { StatusBadgeComponent } from './badge.component';
import { RatingStarsComponent } from './rating-stars.component';
import { CoverComponent } from './cover.component';

/** The signature primitive: cover, serif title, authors, status badge, rating (specs/02). */
@Component({
  selector: 'ui-book-card',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, StatusBadgeComponent, RatingStarsComponent, CoverComponent],
  template: `
    <article class="group relative flex h-full flex-col overflow-hidden rounded-card bg-paper-raised shadow-book transition-shadow duration-base hover:shadow-book-hover">
      <!-- The card's clickable surface is a real link: it carries an href, opens the
           book with the keyboard, supports middle-click / "open in new tab" and is
           announced as a link. It used to be a <button> that called router.navigate. -->
      <a class="card-link" [routerLink]="linkCommands()" [queryParams]="queryParams()" (click)="opened.emit(book().id)">
        <div class="cover-area">
          <ui-cover [title]="book().title" [src]="book().coverUrl" />
        </div>
        <div class="meta">
          <h3 class="font-display text-sm font-semibold leading-snug text-ink sm:text-base">{{ book().title }}</h3>
          @if (book().subtitle) {
            <p class="mt-0.5 line-clamp-1 text-xs text-ink-soft">{{ book().subtitle }}</p>
          }
          <p class="mt-1 line-clamp-1 text-xs text-ink-faint">
            {{ authorsLine() }}@if (book().publishedYear) { · {{ book().publishedYear }} }
          </p>
          <div class="mt-2 flex flex-wrap items-center gap-x-2 gap-y-1">
            <ui-status-badge [status]="book().status" />
            @if (book().averageRating; as rating) {
              <ui-rating-stars [value]="rating" size="sm" />
              <span class="text-xs text-ink-faint">({{ book().reviewCount }})</span>
            }
          </div>
        </div>
      </a>
      @if (showQuickActions()) {
        <button
          type="button"
          class="quick-add"
          (click)="addedToList.emit({ bookId: book().id, listId: '' })"
          aria-label="Add to reading list"
        >
          + List
        </button>
      }
    </article>
  `,
  styles: `
    .card-link {
      display: flex; flex-direction: column; height: 100%; width: 100%;
      text-align: left; background: transparent; border: 0; padding: 0; cursor: pointer;
      color: inherit; text-decoration: none;
    }
    .card-link:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; border-radius: var(--radius-card); }
    .cover-area { background: var(--color-paper-sunken); }
    .meta { display: flex; flex-direction: column; gap: 0.125rem; padding: 0.625rem 0.75rem 0.875rem; flex: 1; }
    @media (min-width: 640px) { .meta { padding: 0.75rem 0.875rem 1rem; } }
    .quick-add {
      position: absolute; top: 0.5rem; right: 0.5rem;
      min-height: 44px; padding: 0 0.75rem; border-radius: var(--radius-control);
      background: var(--color-paper-raised); color: var(--color-accent);
      border: 1px solid var(--color-line); font-weight: 600; font-size: 0.8125rem;
      opacity: 0; transition: opacity 120ms var(--ease-paper, ease); cursor: pointer;
    }
    article:hover .quick-add, .quick-add:focus-visible { opacity: 1; }
    @media (prefers-reduced-motion: reduce) { article { transition: none; } }
  `,
})
export class BookCardComponent {
  book = input.required<BookSummaryDto>();
  showQuickActions = input(false);
  /** Query string carried onto the book page (catalog search/filter context). */
  queryParams = input<Record<string, string>>({});
  opened = output<string>();
  addedToList = output<{ bookId: string; listId: string }>();

  linkCommands = computed<unknown[]>(() => ['/books', this.book().id]);

  authorsLine(): string {
    return this.book().authors.map(a => a.fullName).join(', ') || 'Unknown author';
  }
}
