import { Injectable, inject, signal, computed } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ApiClient } from '../../core/api';
import type { BookQuery, BookSummaryDto, GenreDto, PagedResult } from '@db/shared';

/** Catalog store: page, filters, query, sort — URL-synced by the catalog page. */
@Injectable({ providedIn: 'root' })
export class CatalogStore {
  private readonly api = inject(ApiClient);

  readonly page = signal(1);
  readonly query = signal('');
  readonly genre = signal('');
  readonly status = signal<BookSummaryDto['status'] | ''>('');
  readonly authorId = signal('');
  readonly sortBy = signal<BookQuery['sortBy']>('title');
  readonly sortDir = signal<'asc' | 'desc'>('asc');

  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  private readonly _result = signal<PagedResult<BookSummaryDto> | null>(null);
  readonly result = this._result.asReadonly();

  readonly books = computed(() => this._result()?.items ?? []);
  readonly totalPages = computed(() => this._result()?.totalPages ?? 0);
  readonly totalCount = computed(() => this._result()?.totalCount ?? 0);

  async refresh(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const { data } = await this.api.get<PagedResult<BookSummaryDto>>('/api/books', {
        page: this.page(),
        pageSize: 12,
        query: this.query() || undefined,
        genre: this.genre() || undefined,
        status: this.status() || undefined,
        authorId: this.authorId() || undefined,
        sortBy: this.query() ? 'relevance' : this.sortBy(),
        sortDir: this.sortDir(),
      });
      this._result.set(data);
    } catch (err) {
      this.error.set((err as Error).message || 'Failed to load the catalog.');
    } finally {
      this.loading.set(false);
    }
  }

  /** Resets to page 1 and refreshes — used on every filter/query change. */
  async refilter(): Promise<void> {
    this.page.set(1);
    await this.refresh();
  }

  async goToPage(page: number): Promise<void> {
    this.page.set(page);
    await this.refresh();
  }
}
