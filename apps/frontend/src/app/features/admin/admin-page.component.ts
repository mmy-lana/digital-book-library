import { Component, inject, signal } from '@angular/core';
import { ApiClient } from '../../core/api';
import { ToastService } from '../../core/toast.service';
import { ButtonComponent, EmptyStateComponent, SkeletonComponent } from '../../shared/ui';
import type { AdminStatsDto, PagedResult, ReviewDto } from '@db/shared';

/** Admin dashboard: library stats card + review moderation queue (specs/04 §5). */
@Component({
  selector: 'app-admin-page',
  standalone: true,
  imports: [ButtonComponent, EmptyStateComponent, SkeletonComponent],
  template: `
    <div class="py-2">
      <h1 class="font-display text-2xl font-semibold text-ink">Admin</h1>

      <section class="mt-4 grid grid-cols-2 gap-3 md:grid-cols-3" data-testid="admin-stats">
        @if (stats(); as s) {
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.totalBooks }}</p><p class="text-xs text-ink-faint">Books</p></div>
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.totalReviews }}</p><p class="text-xs text-ink-faint">Reviews</p></div>
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.totalReadingLists }}</p><p class="text-xs text-ink-faint">Lists</p></div>
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.totalListItems }}</p><p class="text-xs text-ink-faint">List items</p></div>
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.reviewsLast7Days }}</p><p class="text-xs text-ink-faint">Reviews (7d)</p></div>
          <div class="rounded-card bg-paper-raised p-4 shadow-book"><p class="font-display text-2xl">{{ s.itemsAddedLast7Days }}</p><p class="text-xs text-ink-faint">Items added (7d)</p></div>
        } @else {
          <ui-skeleton shape="rect" /><ui-skeleton shape="rect" /><ui-skeleton shape="rect" />
        }
      </section>

      <section class="mt-8" data-testid="moderation-queue">
        <h2 class="font-display text-lg font-semibold text-ink">Review moderation</h2>
        @if (loading()) {
          <div class="mt-3 space-y-3"><ui-skeleton shape="rect" /><ui-skeleton shape="rect" /></div>
        } @else if (reviews().length === 0) {
          <ui-empty-state title="Nothing to moderate" description="No reviews match the current filter." />
        } @else {
          <ul class="mt-3 space-y-3">
            @for (review of reviews(); track review.id) {
              <li class="rounded-card bg-paper-raised p-4 shadow-book">
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div class="min-w-0">
                    <p class="text-sm font-medium text-ink">{{ review.user.displayName }} · ★{{ review.rating }}</p>
                    @if (review.title) { <p class="truncate text-sm text-ink-soft">{{ review.title }}</p> }
                    <p class="text-xs" [class.text-spine-red]="!review.isPublished" [class.text-ink-faint]="review.isPublished">
                      {{ review.isPublished ? 'Published' : 'Unpublished' }}
                    </p>
                  </div>
                  <div class="flex gap-2">
                    <ui-button size="sm" variant="secondary" (clicked)="togglePublish(review)">
                      {{ review.isPublished ? 'Unpublish' : 'Publish' }}
                    </ui-button>
                    <ui-button size="sm" variant="danger" (clicked)="remove(review.id)">Delete</ui-button>
                  </div>
                </div>
              </li>
            }
          </ul>
        }
      </section>
    </div>
  `,
})
export class AdminPageComponent {
  private readonly api = inject(ApiClient);
  private readonly toast = inject(ToastService);

  readonly stats = signal<AdminStatsDto | null>(null);
  readonly reviews = signal<ReviewDto[]>([]);
  readonly loading = signal(true);

  constructor() {
    void this.load();
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      const [statsRes, reviewsRes] = await Promise.all([
        this.api.get<AdminStatsDto>('/api/admin/stats'),
        this.api.get<PagedResult<ReviewDto>>('/api/admin/reviews', { page: 1, pageSize: 50 }),
      ]);
      this.stats.set(statsRes.data);
      this.reviews.set(reviewsRes.data.items);
    } catch (err) {
      this.toast.error((err as Error).message);
    } finally {
      this.loading.set(false);
    }
  }

  async togglePublish(review: ReviewDto): Promise<void> {
    try {
      const { data } = await this.api.patch<ReviewDto>(`/api/admin/reviews/${review.id}/publish`, { isPublished: !review.isPublished });
      this.reviews.update(list => list.map(r => (r.id === data.id ? data : r)));
      this.toast.show(data.isPublished ? 'Review published.' : 'Review unpublished.');
    } catch (err) {
      this.toast.error((err as Error).message);
    }
  }

  async remove(id: string): Promise<void> {
    try {
      await this.api.delete(`/api/admin/reviews/${id}`);
      this.reviews.update(list => list.filter(r => r.id !== id));
      this.toast.success('Review deleted.');
    } catch (err) {
      this.toast.error((err as Error).message);
    }
  }
}
