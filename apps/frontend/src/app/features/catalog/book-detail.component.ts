import { Component, effect, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import type { BookStatus } from '@db/shared';
import {
  CoverComponent, RatingStarsComponent, StatusBadgeComponent, ReviewCardComponent,
  SkeletonComponent, EmptyStateComponent, ButtonComponent, ModalComponent, DrawerComponent,
} from '../../shared/ui';
import { BookDetailStore } from './book-detail.store';

/** Book detail: cover, meta, availability state machine, reviews (specs/03). */
@Component({
  selector: 'app-book-detail',
  standalone: true,
  imports: [CoverComponent, RatingStarsComponent, StatusBadgeComponent, ReviewCardComponent, SkeletonComponent, EmptyStateComponent, ButtonComponent, ModalComponent, DrawerComponent],
  template: `
    @if (store.loading() && !store.book()) {
      <div class="flex flex-col gap-4 md:flex-row">
        <ui-skeleton shape="cover" />
        <div class="flex-1"><ui-skeleton shape="text" [lines]="6" /></div>
      </div>
    } @else if (store.notFound()) {
      <ui-empty-state icon="book" title="This book has been withdrawn"
        description="It may have been retired from the catalog. Browse the collection for something else."
        actionLabel="Back to catalog" (actioned)="back()" />
    } @else if (store.error()) {
      <ui-empty-state icon="info" title="Something went wrong" [description]="store.error()!" actionLabel="Retry" (actioned)="reload()" />
    } @else if (store.book(); as book) {
      <div class="grid gap-6 py-2 md:grid-cols-[280px_1fr]">
        <div class="md:sticky md:top-20 md:self-start">
          <div class="mx-auto max-w-[280px] overflow-hidden rounded-card shadow-book">
            <ui-cover [title]="book.title" [src]="book.coverUrl" />
          </div>
          <dl class="mt-4 space-y-1 text-sm text-ink-soft">
            @if (book.authors.length) {<div><dt class="inline font-medium text-ink">Authors: </dt><dd class="inline">{{ authorLine(book) }}</dd></div>}
            @if (book.isbn) {<div><dt class="inline font-medium text-ink">ISBN: </dt><dd class="inline">{{ book.isbn }}</dd></div>}
            @if (book.publishedYear) {<div><dt class="inline font-medium text-ink">Published: </dt><dd class="inline">{{ book.publishedYear }}</dd></div>}
            @if (book.pageCount) {<div><dt class="inline font-medium text-ink">Pages: </dt><dd class="inline">{{ book.pageCount }}</dd></div>}
            <div><dt class="inline font-medium text-ink">Language: </dt><dd class="inline">{{ book.language }}</dd></div>
            @if (book.genres.length) {<div><dt class="inline font-medium text-ink">Genres: </dt><dd class="inline">{{ book.genres.map(g => g.name).join(', ') }}</dd></div>}
          </dl>
        </div>

        <div class="min-w-0">
          <h1 class="font-display text-2xl font-semibold text-ink md:text-3xl">{{ book.title }}</h1>
          @if (book.subtitle) { <p class="mt-1 text-lg text-ink-soft">{{ book.subtitle }}</p> }
          <div class="mt-3 flex flex-wrap items-center gap-3">
            <ui-status-badge [status]="book.status" />
            @if (book.averageRating; as rating) {
              <ui-rating-stars [value]="rating" />
              <span class="text-sm text-ink-faint">{{ book.averageRating }} · {{ book.reviewCount }} review(s)</span>
            }
          </div>

          @if (book.description) {
            <p class="mt-4 max-w-prose leading-relaxed text-ink-soft">{{ book.description }}</p>
          }

          <!-- Availability state machine (specs/03 §1) -->
          @if (store.availability(); as av) {
            <section class="mt-6 rounded-card border border-line bg-paper-raised p-4" data-testid="availability">
              <h2 class="font-display text-lg font-semibold text-ink">Availability</h2>
              <p class="mt-1 text-sm text-ink-soft">
                @if (av.status === 'Retired') {
                  Retired books can no longer be loaned (terminal state).
                } @else {
                  {{ av.available }} of {{ av.copiesTotal }} cop{{ av.copiesTotal === 1 ? 'y' : 'ies' }} available
                  ({{ av.copiesOnLoan }} on loan).
                }
              </p>
              @if (store.isAdmin()) {
                <div class="mt-3 flex flex-wrap gap-2" data-testid="availability-transitions">
                  @for (t of av.transitions; track t.to) {
                    @if (t.legal) {
                      <ui-button variant="secondary" size="sm" [disabled]="store.savingAvailability()"
                        (clicked)="askTransition(t.to, t.label)">{{ t.label }}</ui-button>
                    }
                  }
                </div>
              }
            </section>
          }

          <section class="mt-8" data-testid="reviews">
            <h2 class="font-display text-lg font-semibold text-ink">Reviews ({{ store.reviewsTotal() }})</h2>
            @if (store.reviewsLoading()) {
              <div class="mt-3 space-y-3"><ui-skeleton shape="rect" /><ui-skeleton shape="rect" /></div>
            } @else if (store.reviews().length === 0) {
              <p class="mt-3 text-sm text-ink-soft">No published reviews yet.</p>
            } @else {
              <div class="mt-3 space-y-3">
                @for (review of store.reviews(); track review.id) {
                  <ui-review-card [review]="review" />
                }
              </div>
            }
          </section>
        </div>
      </div>

      <ui-drawer [open]="confirmOpen()" side="bottom" [title]="confirmTitle()" (closed)="confirmOpen.set(false)">
        <p class="text-sm text-ink-soft">This changes the book's availability state. Continue?</p>
        <div class="mt-4 flex justify-end gap-2">
          <ui-button variant="secondary" (clicked)="confirmOpen.set(false)">Cancel</ui-button>
          <ui-button (clicked)="confirmTransition()">Confirm</ui-button>
        </div>
      </ui-drawer>
    }
  `,
})
export class BookDetailComponent {
  private readonly router = inject(Router);
  readonly store = inject(BookDetailStore);

  /** Bound via withComponentInputBinding from /books/:id. */
  id = input.required<string>();

  readonly confirmOpen = signal(false);
  readonly confirmTitle = signal('');
  private pendingTransition: BookStatus | null = null;

  constructor() {
    effect(() => {
      const id = this.id();
      if (id) void this.store.load(id);
    });
  }

  reload(): void {
    void this.store.load(this.id());
  }

  back(): void {
    void this.router.navigate(['/']);
  }

  askTransition(to: BookStatus, label: string): void {
    this.pendingTransition = to;
    this.confirmTitle.set(label);
    this.confirmOpen.set(true);
  }

  async confirmTransition(): Promise<void> {
    const book = this.store.book();
    const to = this.pendingTransition;
    if (!book || !to) return;
    this.confirmOpen.set(false);
    await this.store.transitionAvailability(book.id, to, book.copiesTotal, book.copiesOnLoan);
  }

  authorLine(book: { authors: Array<{ fullName: string }> }): string {
    return book.authors.map(a => a.fullName).join(', ');
  }
}
