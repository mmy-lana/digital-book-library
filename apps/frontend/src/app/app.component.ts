import { Component, inject, signal } from '@angular/core';
import { RouterOutlet, RouterLink } from '@angular/router';

/**
 * App shell: sticky paper-white header. Reads its title from the shared brand constant.
 * Full navigation (drawer, theme toggle, search) is composed in later feature tasks.
 */
@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink],
  template: `
    <a class="skip-link" href="#main-content">Skip to content</a>
    <header class="sticky top-0 z-40 border-b border-line bg-paper-raised/95 backdrop-blur">
      <div class="mx-auto flex h-16 max-w-[1200px] items-center justify-between px-4">
        <a routerLink="/" class="flex min-h-[44px] items-center gap-2 font-display text-lg font-semibold text-ink">
          <span class="inline-flex h-7 w-7 items-center justify-center rounded-card bg-accent text-sm text-white" aria-hidden="true">db</span>
          Digital Book Library
        </a>
        <span class="text-xs text-ink-faint" data-testid="health-status">{{ health() }}</span>
      </div>
    </header>
    <main id="main-content" class="mx-auto max-w-[1200px] px-4 py-6">
      <router-outlet />
    </main>
  `,
  styles: `
    .skip-link { position: absolute; left: -9999px; }
    .skip-link:focus { left: 8px; top: 8px; z-index: 100; background: var(--color-paper-raised); padding: 8px 12px; border-radius: 8px; }
  `,
})
export class AppComponent {
  private readonly health = signal('checking…');
  constructor() {
    // Task 1 baseline check: surface API health in the header once available.
    fetch('/api/health')
      .then(r => (r.ok ? this.health.set('API online') : this.health.set('API error')))
      .catch(() => this.health.set('API offline'));
  }
}
