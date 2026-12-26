import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import type { GenreDto, BookSummaryDto, PagedResult } from '@db/shared';
import { ApiClient } from '../../core/api';
import {
  BookCardComponent, SearchBarComponent, PaginationComponent, FilterBarComponent,
  SkeletonComponent, EmptyStateComponent,
} from '../../shared/ui';
import { CatalogStore } from './catalog.store';

/** Catalog page: book grid + debounced search + filters + explicit pagination (specs/03 §5). */
@Component({
  selector: 'app-catalog-page',
  standalone: true,
  imports: [BookCardComponent, SearchBarComponent, PaginationComponent, FilterBarComponent, SkeletonComponent, EmptyStateComponent],
  template: `
    <div class="flex flex-col gap-4 py-2">
      <div>
        <ui-search-bar [query]="store.query()" (submitted)="onSearch($event)" (cleared)="onClear()" />
      </div>
      <ui-filter-bar [genres]="genres()" [(genre)]="selectedGenre" [(status)]="selectedStatus"
        (genreChanged)="onGenre($event)" (statusChanged)="onStatus($event)" />

      @if (store.loading() && store.books().length === 0) {
        <div class="grid grid-cols-2 gap-3 sm:gap-4 md:grid-cols-3 lg:auto-fill" data-testid="catalog-grid-loading">
          @for (i of skeletonKeys; track i) {
            <div class="flex flex-col gap-2 rounded-card bg-paper-raised p-3 shadow-book">
              <ui-skeleton shape="cover" />
              <ui-skeleton shape="text" [lines]="3" />
            </div>
          }
        </div>
      } @else if (store.error()) {
        <ui-empty-state icon="info" title="Something went wrong" [description]="store.error()!" actionLabel="Retry" (actioned)="store.refresh()" />
      } @else if (store.books().length === 0) {
        <ui-empty-state icon="search" title="No books found"
          description="No titles match your search. Try different words or clear the filters."
          actionLabel="Clear search" (actioned)="onClear()" />
      } @else {
        <!-- Two columns from the smallest screen: one full-width cover per row made the
             390 px catalog 8287 px tall for a single 12-book page. -->
        <div class="grid grid-cols-2 gap-3 sm:gap-4 md:grid-cols-3 lg:auto-fill" data-testid="catalog-grid">
          @for (book of store.books(); track book.id) {
            <ui-book-card [book]="book" [queryParams]="currentParams()" />
          }
        </div>
        <ui-pagination [page]="store.page()" [totalPages]="store.totalPages()" [pageSize]="12"
          [totalCount]="store.totalCount()" (changed)="onPage($event)" />
      }
    </div>
  `,
  styles: `
    /* >=1024px: 4-5 column auto-fill grid with min 200px per card (specs/02 §3).
       Below 1024px the Tailwind classes grid-cols-2 / md:grid-cols-3 apply. */
    @media (min-width: 1024px) {
      .lg\\:auto-fill { display: grid; gap: 1rem; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); }
    }
  `,
})
export class CatalogPageComponent {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly store = inject(CatalogStore);
  readonly selectedGenre = signal('');
  readonly selectedStatus = signal<BookSummaryDto['status'] | ''>('');

  private readonly _genres = signal<GenreDto[]>([]);
  readonly genres = this._genres.asReadonly();
  readonly skeletonKeys = Array.from({ length: 12 }, (_, i) => i);

  constructor() {
    this.hydrateFromUrl();
    void this.store.refresh();
    void this.loadGenres();
  }

  /** URL-synced state: q, genre, status, page are shareable and refresh-safe (specs/03 §5). */
  private hydrateFromUrl(): void {
    const params = this.route.snapshot.queryParamMap;
    const q = params.get('q') ?? params.get('query') ?? '';
    if (q) this.store.query.set(q);
    const genre = params.get('genre') ?? '';
    if (genre) { this.store.genre.set(genre); this.selectedGenre.set(genre); }
    const status = params.get('status') ?? '';
    if (status) { this.store.status.set(status as BookSummaryDto['status']); this.selectedStatus.set(status as BookSummaryDto['status']); }
    const page = Number(params.get('page') ?? '1');
    if (page > 1) this.store.page.set(page);
  }

  /** Derive the genre facet list from a wide catalog page (small, stable set). */
  private async loadGenres(): Promise<void> {
    try {
      const { data } = await this.api.get<PagedResult<BookSummaryDto>>('/api/books', { page: 1, pageSize: 100 });
      const names = new Map<string, GenreDto>();
      for (const b of data.items) for (const g of b.genres) names.set(g.name, g);
      this._genres.set([...names.values()].sort((a, b) => a.name.localeCompare(b.name)));
    } catch {
      this._genres.set([]);
    }
  }

  onSearch(q: string): void {
    this.store.query.set(q);
    void this.store.refilter().then(() => this.syncUrl());
  }

  onClear(): void {
    this.store.query.set('');
    this.selectedGenre.set('');
    this.selectedStatus.set('');
    this.store.genre.set('');
    this.store.status.set('');
    void this.store.refilter().then(() => this.syncUrl());
  }

  onGenre(genre: string): void {
    this.store.genre.set(genre);
    this.selectedGenre.set(genre);
    void this.store.refilter().then(() => this.syncUrl());
  }

  onStatus(status: BookSummaryDto['status'] | ''): void {
    this.store.status.set(status);
    this.selectedStatus.set(status);
    void this.store.refilter().then(() => this.syncUrl());
  }

  async onPage(page: number): Promise<void> {
    await this.store.goToPage(page);
    await this.syncUrl();
  }

  /** Query string kept on the URL and passed to each card's book link. */
  currentParams(): Record<string, string> {
    const params: Record<string, string> = {};
    if (this.store.query()) params['q'] = this.store.query();
    if (this.store.genre()) params['genre'] = this.store.genre();
    if (this.store.status()) params['status'] = this.store.status();
    if (this.store.page() > 1) params['page'] = String(this.store.page());
    return params;
  }

  private async syncUrl(): Promise<void> {
    await this.router.navigate([], { queryParams: this.currentParams(), replaceUrl: true });
  }
}
