import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import type { ReadingItemStatus } from '@db/shared';
import {
  BookCardComponent, ButtonComponent, CoverComponent, EmptyStateComponent,
  SkeletonComponent, StatusSelectComponent,
} from '../../shared/ui';
import { ReadingListsStore } from './reading-lists.store';

const FILTERS: Array<ReadingItemStatus | ''> = ['', 'WantToRead', 'Reading', 'Finished', 'Paused'];

/** Reading list detail: ordered items, status chips, reorder + remove (specs/04 §5). */
@Component({
  selector: 'app-list-detail',
  standalone: true,
  imports: [RouterLink, FormsModule, BookCardComponent, ButtonComponent, CoverComponent, EmptyStateComponent, SkeletonComponent, StatusSelectComponent],
  template: `
    @if (store.itemsLoading() && !store.currentList()) {
      <div class="mt-4 space-y-3"><ui-skeleton shape="rect" /><ui-skeleton shape="rect" /></div>
    } @else if (!store.currentList()) {
      <ui-empty-state icon="book" title="List not found" description="It may be private or deleted."
        actionLabel="Back to lists" (actioned)="goLists()" />
    } @else {
      <div class="py-2">
        <a routerLink="/lists" class="text-sm text-accent hover:underline">← All lists</a>
        <div class="mt-2 flex flex-wrap items-center justify-between gap-3">
          <h1 class="font-display text-2xl font-semibold text-ink">{{ store.currentList()!.name }}</h1>
          <div class="flex flex-wrap gap-2" role="group" aria-label="Filter by reading status">
            @for (f of filters; track f) {
              <button type="button" class="chip" [class.active]="store.itemsFilter() === f" (click)="store.itemsFilter.set(f)">
                {{ f === '' ? 'All' : f }}
              </button>
            }
          </div>
        </div>
        @if (store.currentList()!.description) { <p class="mt-1 text-ink-soft">{{ store.currentList()!.description }}</p> }

        @if (store.filteredItems().length === 0) {
          <ui-empty-state icon="book" title="Nothing here yet" description="Add books from the catalog detail page."
            actionLabel="Browse catalog" (actioned)="goCatalog()" />
        } @else {
          <ol class="mt-5 space-y-3" data-testid="list-items">
            @for (item of store.filteredItems(); track item.id; let i = $index) {
              <li class="flex items-center gap-3 rounded-card bg-paper-raised p-3 shadow-book">
                <span class="w-6 text-center text-sm text-ink-faint">{{ item.position }}</span>
                <a [routerLink]="['/books', item.bookId]" class="w-14 shrink-0 overflow-hidden rounded-control" [attr.aria-label]="'Open ' + item.book.title">
                  <ui-cover [title]="item.book.title" [src]="item.book.coverUrl" />
                </a>
                <div class="min-w-0 flex-1">
                  <a [routerLink]="['/books', item.bookId]" class="font-display font-semibold text-ink hover:underline">{{ item.book.title }}</a>
                  <p class="truncate text-xs text-ink-faint">{{ item.book.authors.map(a => a.fullName).join(', ') }}</p>
                  <ui-status-select class="mt-1 block" [status]="item.status" [label]="item.id" (statusChanged)="store.updateItemStatus(store.currentList()!.id, item.id, $event)" />
                </div>
                <div class="flex flex-col gap-1">
                  <button type="button" class="mv" (click)="store.move(store.currentList()!.id, item.id, -1)" [disabled]="i === 0" aria-label="Move up">↑</button>
                  <button type="button" class="mv" (click)="store.move(store.currentList()!.id, item.id, 1)" [disabled]="i === store.filteredItems().length - 1" aria-label="Move down">↓</button>
                </div>
                <ui-button variant="ghost" size="sm" (clicked)="store.removeItem(store.currentList()!.id, item.id)">Remove</ui-button>
              </li>
            }
          </ol>
        }
      </div>
    }
  `,
  styles: `
    .chip {
      min-height: 44px; padding: 0 0.875rem; border-radius: var(--radius-pill);
      border: 1px solid var(--color-line); background: var(--color-paper-raised);
      color: var(--color-ink-soft); font-size: 0.8125rem; font-weight: 500; cursor: pointer;
    }
    .chip.active { background: var(--color-accent-soft); border-color: var(--color-accent); color: var(--color-accent); }
    .mv {
      display: flex; align-items: center; justify-content: center;
      width: 36px; height: 36px; border-radius: var(--radius-control);
      border: 1px solid var(--color-line); background: var(--color-paper-raised); color: var(--color-ink-soft); cursor: pointer;
    }
    .mv:disabled { opacity: 0.35; cursor: not-allowed; }
  `,
})
export class ListDetailComponent {
  readonly store = inject(ReadingListsStore);
  readonly filters = FILTERS;

  id = input.required<string>();

  constructor() {
    effect(() => {
      const id = this.id();
      if (id) void this.store.loadList(id);
    });
  }

  goLists(): void { window.history.back(); }
  goCatalog(): void { window.location.href = '/'; }
}
