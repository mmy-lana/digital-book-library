import { Injectable, computed, inject, signal } from '@angular/core';
import { ApiClient } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import type { BookDto, BookStatus, PagedResult, ReviewDto } from '@db/shared';

/**
 * Book detail store: fetches the book and its published reviews; exposes the
 * availability state machine view (specs/03 §1) and admin availability transitions.
 */
@Injectable({ providedIn: 'root' })
export class BookDetailStore {
  private readonly api = inject(ApiClient);
  private readonly auth = inject(AuthService);

  private readonly _book = signal<BookDto | null>(null);
  readonly book = this._book.asReadonly();

  readonly loading = signal(false);
  readonly notFound = signal(false);
  readonly error = signal<string | null>(null);

  // Reviews are a separate store per specs/03 §5
  readonly reviews = signal<ReviewDto[]>([]);
  readonly reviewsLoading = signal(false);
  readonly reviewsTotal = signal(0);

  readonly savingAvailability = signal(false);

  // Own review (one per user per book) + review form state
  readonly myReview = signal<ReviewDto | null>(null);
  readonly savingReview = signal(false);

  readonly isAdmin = this.auth.isAdmin;

  readonly averageRating = computed(() => this._book()?.averageRating ?? null);
  readonly reviewCount = computed(() => this._book()?.reviewCount ?? 0);

  /** Availability state machine edges rendered on the detail page (specs/03 §1). */
  readonly availability = computed(() => {
    const book = this._book();
    if (!book) return null;
    const available = Math.max(0, book.copiesTotal - book.copiesOnLoan);
    const transitions: Array<{ to: BookStatus; label: string; legal: boolean }> = [
      { to: 'Available', label: 'Mark available', legal: book.status !== 'Retired' },
      { to: 'OnLoan', label: 'Record loan', legal: book.status !== 'Retired' && available > 0 },
      { to: 'InCataloguing', label: 'Send to cataloguing', legal: book.status !== 'Retired' && book.status !== 'InCataloguing' },
      { to: 'Retired', label: 'Withdraw', legal: book.status !== 'Retired' },
    ];
    return {
      status: book.status,
      copiesTotal: book.copiesTotal,
      copiesOnLoan: book.copiesOnLoan,
      available,
      transitions,
      terminal: book.status === 'Retired',
    };
  });

  async load(id: string): Promise<void> {
    this.loading.set(true);
    this.notFound.set(false);
    this.error.set(null);
    try {
      const { data } = await this.api.get<BookDto>(`/api/books/${id}`);
      this._book.set(data);
    } catch (err) {
      const code = (err as { code?: string }).code;
      if (code === 'NOT_FOUND') this.notFound.set(true);
      else this.error.set((err as Error).message);
    } finally {
      this.loading.set(false);
    }
    void this.loadReviews(id);
    void this.loadMyReview(id);
  }

  async loadMyReview(bookId: string): Promise<void> {
    if (!this.auth.isAuthenticated()) { this.myReview.set(null); return; }
    try {
      const { data } = await this.api.get<ReviewDto | null>(`/api/books/${bookId}/reviews/me`);
      this.myReview.set(data ?? null);
    } catch {
      this.myReview.set(null);
    }
  }

  /** Submit a review; on success the reviews list is refreshed (optimistic insert). */
  async submitReview(bookId: string, rating: number, title: string, body: string): Promise<boolean> {
    this.savingReview.set(true);
    try {
      const { data } = await this.api.post<ReviewDto>(`/api/books/${bookId}/reviews`, {
        rating, title: title || undefined, body: body || undefined,
      });
      this.myReview.set(data);
      this.reviews.update(list => [data, ...list]);
      this.reviewsTotal.update(n => n + 1);
      return true;
    } finally {
      this.savingReview.set(false);
    }
  }

  /** Full replace of the caller's own review (PUT). */
  async updateReview(bookId: string, reviewId: string, rating: number, title: string, body: string): Promise<boolean> {
    this.savingReview.set(true);
    try {
      const { data } = await this.api.put<ReviewDto>(`/api/books/${bookId}/reviews/${reviewId}`, {
        rating, title: title || undefined, body: body || undefined,
      });
      this.myReview.set(data);
      this.reviews.update(list => list.map(r => (r.id === reviewId ? data : r)));
      return true;
    } finally {
      this.savingReview.set(false);
    }
  }

  async loadReviews(bookId: string, page = 1): Promise<void> {
    this.reviewsLoading.set(true);
    try {
      const { data } = await this.api.get<PagedResult<ReviewDto>>(`/api/books/${bookId}/reviews`, { page, pageSize: 10 });
      this.reviews.set(data.items);
      this.reviewsTotal.set(data.totalCount);
    } catch {
      this.reviews.set([]);
    } finally {
      this.reviewsLoading.set(false);
    }
  }

  /** Admin availability transition (PATCH /api/books/{id}/availability). */
  async transitionAvailability(bookId: string, to: BookStatus, copiesTotal: number, copiesOnLoan: number): Promise<void> {
    this.savingAvailability.set(true);
    try {
      const { data } = await this.api.patch<BookDto>(`/api/books/${bookId}/availability`, {
        status: to, copiesTotal, copiesOnLoan,
      });
      this._book.set(data);
    } finally {
      this.savingAvailability.set(false);
    }
  }
}
