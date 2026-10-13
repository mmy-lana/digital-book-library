import { Injectable, inject, signal, computed } from '@angular/core';
import { ApiClient } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { ToastService } from '../../core/toast.service';
import type { PagedResult, ReadingListItemDto, ReadingListDto, ReadingItemStatus } from '@db/shared';

/** Reading-lists store: own lists, selected list with items, optimistic mutations (specs/04). */
@Injectable({ providedIn: 'root' })
export class ReadingListsStore {
  private readonly api = inject(ApiClient);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly lists = signal<ReadingListDto[]>([]);
  readonly listsLoading = signal(false);

  readonly currentList = signal<ReadingListDto | null>(null);
  readonly items = signal<ReadingListItemDto[]>([]);
  readonly itemsLoading = signal(false);
  readonly itemsFilter = signal<ReadingItemStatus | ''>('');
  readonly filteredItems = computed(() => {
    const f = this.itemsFilter();
    const items = this.items();
    return f ? items.filter(i => i.status === f) : items;
  });

  async loadLists(): Promise<void> {
    if (!this.auth.isAuthenticated()) return;
    this.listsLoading.set(true);
    try {
      const { data } = await this.api.get<PagedResult<ReadingListDto>>('/api/reading-lists', { page: 1, pageSize: 100 });
      this.lists.set(data.items);
    } catch (err) {
      this.toast.error((err as Error).message);
    } finally {
      this.listsLoading.set(false);
    }
  }

  async loadList(id: string): Promise<void> {
    this.itemsLoading.set(true);
    try {
      const { data } = await this.api.get<{ list: ReadingListDto; items: ReadingListItemDto[] }>(`/api/reading-lists/${id}`);
      this.currentList.set(data.list);
      this.items.set(data.items);
    } catch (err) {
      const code = (err as { code?: string }).code;
      if (code === 'NOT_FOUND') this.currentList.set(null);
      else this.toast.error((err as Error).message);
    } finally {
      this.itemsLoading.set(false);
    }
  }

  /** Create a list; returns the new id (409 LIST_NAME_EXISTS surfaces as a toast). */
  async createList(name: string, description: string, isPublic: boolean): Promise<ReadingListDto | null> {
    try {
      const { data } = await this.api.post<ReadingListDto>('/api/reading-lists', { name, description, isPublic });
      await this.loadLists();
      this.toast.success(`List "${data.name}" created.`);
      return data;
    } catch (err) {
      this.toast.error((err as Error).message);
      return null;
    }
  }

  async deleteList(id: string): Promise<boolean> {
    try {
      await this.api.delete(`/api/reading-lists/${id}`);
      this.lists.update(lists => lists.filter(l => l.id !== id));
      this.toast.success('List deleted.');
      return true;
    } catch (err) {
      this.toast.error((err as Error).message);
      return false;
    }
  }

  /** Add a book to a list; optimistic add rolled back on failure (specs/04 §6). */
  async addBook(listId: string, bookId: string): Promise<boolean> {
    const previous = this.items();
    if (previous.some(i => i.bookId === bookId)) {
      this.toast.error('This book is already in the list.');
      return false;
    }
    try {
      const { data } = await this.api.post<ReadingListItemDto>(`/api/reading-lists/${listId}/items`, { bookId });
      if (this.currentList()?.id === listId) this.items.update(items => [...items, data]);
      await this.loadLists();
      this.toast.success('Added to list.');
      return true;
    } catch (err) {
      this.items.set(previous); // optimistic rollback
      this.toast.error((err as Error).message);
      return false;
    }
  }

  async removeItem(listId: string, itemId: string): Promise<void> {
    const previous = this.items();
    this.items.update(items => items.filter(i => i.id !== itemId)); // optimistic
    try {
      await this.api.delete(`/api/reading-lists/${listId}/items/${itemId}`);
      await this.loadLists();
    } catch (err) {
      this.items.set(previous); // rollback
      this.toast.error((err as Error).message);
    }
  }

  async updateItemStatus(listId: string, itemId: string, status: ReadingItemStatus): Promise<void> {
    const previous = this.items();
    this.items.update(items => items.map(i => (i.id === itemId ? { ...i, status } : i))); // optimistic
    try {
      await this.api.patch(`/api/reading-lists/${listId}/items/${itemId}`, { status });
    } catch (err) {
      this.items.set(previous);
      this.toast.error((err as Error).message);
    }
  }

  /** Reorder via the full-order endpoint, shifting the moved item one slot. */
  async move(listId: string, itemId: string, direction: -1 | 1): Promise<void> {
    const items = [...this.items()];
    const index = items.findIndex(i => i.id === itemId);
    const target = index + direction;
    if (index === -1 || target < 0 || target >= items.length) return;
    [items[index], items[target]] = [items[target], items[index]];
    const previous = this.items();
    this.items.set(items); // optimistic
    try {
      const { data } = await this.api.post<ReadingListItemDto[]>(`/api/reading-lists/${listId}/items/reorder`, {
        itemIds: items.map(i => i.id),
      });
      this.items.set(data);
    } catch (err) {
      this.items.set(previous);
      this.toast.error((err as Error).message);
    }
  }
}
