import { Component, inject, signal } from '@angular/core';
import { RouterOutlet, RouterLink, Router, RouterLinkActive } from '@angular/router';
import { AuthService } from './core/auth.service';
import { ToastService } from './core/toast.service';
import { ButtonComponent, ToastViewportComponent } from './shared/ui';
import { ThemeToggleComponent } from './shared/theme-toggle.component';

/**
 * App shell: sticky paper-white header with brand, primary nav, auth controls,
 * and the global toast viewport. Reading-list drawer for mobile is composed in feature pages.
 */
@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ButtonComponent, ToastViewportComponent, ThemeToggleComponent],
  template: `
    <a class="skip-link" href="#main-content">Skip to content</a>
    <header class="sticky top-0 z-40 border-b border-line bg-paper-raised">
      <div class="mx-auto flex h-16 max-w-[1200px] items-center justify-between gap-3 px-4">
        <a routerLink="/" class="flex min-h-[44px] items-center gap-2 font-display text-lg font-semibold text-ink">
          <span class="inline-flex h-7 w-7 items-center justify-center rounded-card bg-accent text-sm font-bold text-white">db</span>
          <span class="hidden sm:inline">Digital Book Library</span>
        </a>
        <nav class="flex items-center gap-1" aria-label="Primary">
          <a routerLink="/" routerLinkActive="active" class="nav-link">Catalog</a>
          <a routerLink="/lists" routerLinkActive="active" class="nav-link">Lists</a>
          @if (auth.isAdmin()) {
            <a routerLink="/admin" routerLinkActive="active" class="nav-link">Admin</a>
          }
          @if (auth.isAuthenticated()) {
            <span class="ml-2 hidden text-xs text-ink-faint md:inline">{{ auth.user()?.displayName }}</span>
            <ui-button variant="ghost" size="sm" (clicked)="signOut()">Sign out</ui-button>
          } @else {
            <a routerLink="/login" class="nav-link">Sign in</a>
            <app-theme-toggle />
          }
        </nav>
      </div>
    </header>
    <main id="main-content" class="mx-auto max-w-[1200px] px-4 py-6">
      <router-outlet />
    </main>
    <ui-toast [toasts]="toast.toasts()" (dismissed)="toast.dismiss($event)" />
  `,
  styles: `
    .skip-link { position: absolute; left: -9999px; }
    .skip-link:focus { left: 8px; top: 8px; z-index: 100; background: var(--color-paper-raised); padding: 8px 12px; border-radius: 8px; }
    .nav-link {
      display: inline-flex; align-items: center; min-height: 44px; padding: 0 0.75rem;
      border-radius: var(--radius-control); color: var(--color-ink-soft); font-size: 0.9rem; font-weight: 500;
    }
    .nav-link:hover { background: var(--color-paper-sunken); color: var(--color-ink); }
    .nav-link.active { color: var(--color-accent); }
  `,
})
export class AppComponent {
  readonly auth = inject(AuthService);
  readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  signOut(): void {
    this.auth.clearSession();
    this.toast.show('Signed out.');
    void this.router.navigate(['/']);
  }
}
