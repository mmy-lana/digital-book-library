import { Component, effect, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import type { BookStatus } from '@db/shared';
import {
  CoverComponent, RatingStarsComponent, StatusBadgeComponent, ReviewCardComponent,
  SkeletonComponent, EmptyStateComponent, ButtonComponent, DrawerComponent,
} from '../../shared/ui';
import { BookDetailStore } from './book-detail.store';
import { ReadingListsStore } from '../reading/reading-lists.store';
import { ToastService } from '../../core/toast.service';
import { AuthService } from '../../core/auth.service';

/** Book detail: cover, meta, availability state machine, reviews (specs/03). */
@Component({
  selector: 'app-book-detail',
  standalone: true,
  imports: [CoverComponent, RatingStarsComponent, StatusBadgeComponent, ReviewCardComponent, SkeletonComponent, EmptyStateComponent, ButtonComponent, DrawerComponent, FormsModule],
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
      <div class="grid gap-6 py-2 md:grid-cols-[280px_1fr] md:grid-rows-[auto_1fr]">
        <!-- Mobile: title block first, then the cover, then the details.
             From md up the cover sits in the left column spanning both rows and the
             title block is the top of the right column. -->
        <header class="min-w-0 md:col-start-2 md:row-start-1">
          <h1 class="font-display text-2xl font-semibold text-ink md:text-3xl">{{ book.title }}</h1>
          @if (book.subtitle) { <p class="mt-1 text-lg text-ink-soft">{{ book.subtitle }}</p> }
          @if (book.authors.length) { <p class="mt-1 text-base text-ink-soft">{{ authorLine(book) }}</p> }
          <div class="mt-3 flex flex-wrap items-center gap-3">
            <ui-status-badge [status]="book.status" />
            @if (book.averageRating; as rating) {
              <ui-rating-stars [value]="rating" />
              <span class="text-sm text-ink-faint">{{ book.averageRating }} · {{ book.reviewCount }} review(s)</span>
            }
          </div>
        </header>

        <div class="md:sticky md:top-20 md:col-start-1 md:row-span-2 md:row-start-1 md:self-start">
          <div class="mx-auto max-w-[280px] overflow-hidden rounded-card shadow-book">
            <ui-cover [title]="book.title" [src]="book.coverUrl" />
          </div>
          <dl class="mt-4 space-y-1 text-sm text-ink-soft">
            @if (book.isbn) {<div><dt class="inline font-medium text-ink">ISBN: </dt><dd class="inline">{{ book.isbn }}</dd></div>}
            @if (book.publishedYear) {<div><dt class="inline font-medium text-ink">Published: </dt><dd class="inline">{{ book.publishedYear }}</dd></div>}
            @if (book.pageCount) {<div><dt class="inline font-medium text-ink">Pages: </dt><dd class="inline">{{ book.pageCount }}</dd></div>}
            <div><dt class="inline font-medium text-ink">Language: </dt><dd class="inline">{{ book.language }}</dd></div>
            @if (book.genres.length) {<div><dt class="inline font-medium text-ink">Genres: </dt><dd class="inline">{{ book.genres.map(g => g.name).join(', ') }}</dd></div>}
          </dl>
        </div>

        <div class="min-w-0 md:col-start-2 md:row-start-2">
          @if (book.description) {
            <p class="mt-4 max-w-prose leading-relaxed text-ink-soft">{{ book.description }}</p>
          }

          <div class="mt-5 flex flex-wrap gap-2">
            <ui-button (clicked)="openAddToList()">Add to list</ui-button>
            <ui-button variant="secondary" (clicked)="openReviewForm()">
              {{ store.myReview() ? 'Edit your review' : 'Write a review' }}
            </ui-button>
          </div>
          @if (!auth.isAuthenticated()) {
            <p class="mt-2 text-xs text-ink-soft">Reading lists and reviews need an account — you will be asked to sign in.</p>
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

      <!-- Add-to-list drawer: user's lists + create-new inline (specs/03 §5) -->
      <ui-drawer [open]="listDrawerOpen()" side="bottom" title="Add to list" (closed)="listDrawerOpen.set(false)">
        @if (lists.lists().length === 0) {
          <p class="text-sm text-ink-soft">You have no lists yet — create one below.</p>
        } @else {
          <ul class="space-y-2" data-testid="add-to-list-options">
            @for (list of lists.lists(); track list.id) {
              <li>
                <button type="button" class="w-full min-h-[44px] rounded-control border border-line bg-paper-raised px-3 py-2 text-left text-ink hover:bg-paper-sunken"
                  (click)="addToList(list.id)">{{ list.name }} ({{ list.itemCount }})</button>
              </li>
            }
          </ul>
        }
        <div class="mt-4 flex gap-2">
          <input class="min-h-[44px] flex-1 rounded-control border border-line bg-paper-raised px-3 text-ink"
            placeholder="New list name" maxlength="120" [ngModel]="newListName()" (ngModelChange)="newListName.set($event)" />
          <ui-button [disabled]="!newListName()" (clicked)="createAndAdd()">Create & add</ui-button>
        </div>
      </ui-drawer>

      <!-- Review form drawer with star picker (specs/04 §3) -->
      <ui-drawer [open]="reviewDrawerOpen()" side="bottom" [title]="reviewEditing() ? 'Edit your review' : 'Write a review'" (closed)="reviewDrawerOpen.set(false)">
        <div class="flex flex-col gap-3">
          <ui-rating-stars [value]="reviewRating()" [interactive]="true" (changed)="reviewRating.set($event)" />
          <input class="min-h-[44px] rounded-control border border-line bg-paper-raised px-3 text-ink" maxlength="140"
            placeholder="Title (optional)" [ngModel]="reviewTitle()" (ngModelChange)="reviewTitle.set($event)" />
          <textarea class="min-h-[110px] rounded-control border border-line bg-paper-raised px-3 py-2 text-ink" maxlength="4000"
            placeholder="What did you think? (optional)" [ngModel]="reviewBody()" (ngModelChange)="reviewBody.set($event)"></textarea>
          <ui-button [loading]="store.savingReview()" (clicked)="submitReview()">
            {{ reviewEditing() ? 'Save review' : 'Publish review' }}
          </ui-button>
        </div>
      </ui-drawer>
    }
  `,
})
export class BookDetailComponent {
  private readonly router = inject(Router);
  readonly store = inject(BookDetailStore);
  readonly lists = inject(ReadingListsStore);
  readonly toast = inject(ToastService);
  readonly auth = inject(AuthService);

  /** Bound via withComponentInputBinding from /books/:id. */
  id = input.required<string>();

  readonly confirmOpen = signal(false);
  readonly confirmTitle = signal('');
  private pendingTransition: BookStatus | null = null;

  // Add-to-list drawer (specs/03 §5): lists + create-new inline
  readonly listDrawerOpen = signal(false);
  readonly newListName = signal('');

  // Review form state (specs/04 §3): one review per user per book, optimistic UI
  readonly reviewDrawerOpen = signal(false);
  readonly reviewRating = signal(0);
  readonly reviewTitle = signal('');
  readonly reviewBody = signal('');
  readonly reviewEditing = signal(false);

  constructor() {
    effect(() => {
      const id = this.id();
      if (id) void this.store.load(id);
    });
  }

  reload(): void {
    void this.store.load(this.id());
  }

  openAddToList(): void {
    if (!this.auth.isAuthenticated()) {
      void this.router.navigate(['/login'], { queryParams: { returnUrl: `/books/${this.id()}` } });
      return;
    }
    void this.lists.loadLists();
    this.listDrawerOpen.set(true);
  }

  async addToList(listId: string): Promise<void> {
    await this.lists.addBook(listId, this.id());
    this.listDrawerOpen.set(false);
  }

  async createAndAdd(): Promise<void> {
    const created = await this.lists.createList(this.newListName(), '', false);
    if (created) {
      this.newListName.set('');
      await this.addToList(created.id);
    }
  }

  openReviewForm(): void {
    if (!this.auth.isAuthenticated()) {
      void this.router.navigate(['/login'], { queryParams: { returnUrl: `/books/${this.id()}` } });
      return;
    }
    const mine = this.store.myReview();
    this.reviewEditing.set(mine !== null);
    this.reviewRating.set(mine?.rating ?? 0);
    this.reviewTitle.set(mine?.title ?? '');
    this.reviewBody.set(mine?.body ?? '');
    this.reviewDrawerOpen.set(true);
  }

  async submitReview(): Promise<void> {
    const bookId = this.id();
    const rating = this.reviewRating();
    if (rating < 1 || rating > 5) { this.toast.error('Pick a rating from 1 to 5 stars.'); return; }
    try {
      const mine = this.store.myReview();
      if (mine) await this.store.updateReview(bookId, mine.id, rating, this.reviewTitle(), this.reviewBody());
      else await this.store.submitReview(bookId, rating, this.reviewTitle(), this.reviewBody());
      this.reviewDrawerOpen.set(false);
      this.toast.success(mine ? 'Review updated.' : 'Review published.');
    } catch (err) {
      this.toast.error((err as Error).message); // REVIEW_EXISTS etc. (specs/04 §6)
    }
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
