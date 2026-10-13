import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ButtonComponent, EmptyStateComponent, ModalComponent, SkeletonComponent, DrawerComponent } from '../../shared/ui';
import { AuthService } from '../../core/auth.service';
import { ReadingListsStore } from './reading-lists.store';

/** Reading lists manager: list of own lists + create inline (specs/04 §2). */
@Component({
  selector: 'app-lists-page',
  standalone: true,
  imports: [RouterLink, FormsModule, ButtonComponent, EmptyStateComponent, ModalComponent, SkeletonComponent, DrawerComponent],
  template: `
    <div class="py-2">
      <div class="flex items-center justify-between gap-3">
        <h1 class="font-display text-2xl font-semibold text-ink">Your reading lists</h1>
        <ui-button (clicked)="createOpen.set(true)">New list</ui-button>
      </div>

      @if (store.listsLoading()) {
        <div class="mt-6 space-y-3"><ui-skeleton shape="rect" /><ui-skeleton shape="rect" /></div>
      } @else if (!auth.isAuthenticated()) {
        <ui-empty-state title="Sign in to see your lists" description="Your reading lists live in your account."
          actionLabel="Sign in" (actioned)="goLogin()" />
      } @else if (store.lists().length === 0) {
        <ui-empty-state icon="book" title="No lists yet" description="Create your first shelf and start collecting."
          actionLabel="New list" (actioned)="createOpen.set(true)" />
      } @else {
        <ul class="mt-5 grid gap-3 sm:grid-cols-2" data-testid="lists">
          @for (list of store.lists(); track list.id) {
            <li class="rounded-card bg-paper-raised shadow-book p-4">
              <a [routerLink]="['/lists', list.id]" class="block">
                <h2 class="font-display text-lg font-semibold text-ink">{{ list.name }}</h2>
                @if (list.description) { <p class="mt-1 text-sm text-ink-soft">{{ list.description }}</p> }
                <p class="mt-2 text-xs text-ink-faint">{{ list.itemCount }} item(s) · {{ list.isPublic ? 'Public' : 'Private' }}</p>
              </a>
              <div class="mt-3 flex justify-end">
                <ui-button variant="ghost" size="sm" (clicked)="askDelete(list.id, list.name)">Delete</ui-button>
              </div>
            </li>
          }
        </ul>
      }

      <!-- Create inline -->
      <ui-drawer [open]="createOpen()" side="bottom" title="New reading list" (closed)="createOpen.set(false)">
        <form (ngSubmit)="create()" class="flex flex-col gap-3">
          <label class="text-sm font-medium text-ink" for="list-name">Name</label>
          <input id="list-name" class="min-h-[44px] rounded-control border border-line bg-paper-raised px-3 text-ink"
            [(ngModel)]="newName" name="name" required maxlength="120" placeholder="Summer shelf" />
          <label class="text-sm font-medium text-ink" for="list-desc">Description</label>
          <input id="list-desc" class="min-h-[44px] rounded-control border border-line bg-paper-raised px-3 text-ink"
            [(ngModel)]="newDescription" name="description" maxlength="1000" placeholder="Optional" />
          <label class="flex min-h-[44px] items-center gap-2 text-sm text-ink">
            <input type="checkbox" [(ngModel)]="newPublic" name="isPublic" /> Public list
          </label>
          <ui-button type="submit" [disabled]="!newName()">Create</ui-button>
        </form>
      </ui-drawer>

      <ui-modal [open]="deleteOpen()" title="Delete list?">
        <p>“{{ deleteName() }}” and all of its items will be removed. This cannot be undone.</p>
        <div class="mt-4 flex justify-end gap-2">
          <ui-button variant="secondary" (clicked)="deleteOpen.set(false)">Cancel</ui-button>
          <ui-button variant="danger" (clicked)="confirmDelete()">Delete</ui-button>
        </div>
      </ui-modal>
    </div>
  `,
})
export class ListsPageComponent {
  readonly store = inject(ReadingListsStore);
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly createOpen = signal(false);
  readonly deleteOpen = signal(false);
  readonly deleteName = signal('');
  readonly newName = signal('');
  readonly newDescription = signal('');
  readonly newPublic = signal(false);
  private deleteId = '';

  constructor() {
    void this.store.loadLists();
  }

  goLogin(): void {
    void this.router.navigate(['/login'], { queryParams: { returnUrl: '/lists' } });
  }

  async create(): Promise<void> {
    const created = await this.store.createList(this.newName(), this.newDescription(), this.newPublic());
    if (created) {
      this.createOpen.set(false);
      this.newName.set('');
      this.newDescription.set('');
      this.newPublic.set(false);
      void this.router.navigate(['/lists', created.id]);
    }
  }

  askDelete(id: string, name: string): void {
    this.deleteId = id;
    this.deleteName.set(name);
    this.deleteOpen.set(true);
  }

  async confirmDelete(): Promise<void> {
    this.deleteOpen.set(false);
    await this.store.deleteList(this.deleteId);
  }
}
