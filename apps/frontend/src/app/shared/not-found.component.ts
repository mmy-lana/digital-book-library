import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** 404 route target. */
@Component({
  selector: 'app-not-found',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="flex flex-col items-center gap-3 py-16 text-center">
      <p class="font-display text-6xl font-bold text-accent-soft" aria-hidden="true">404</p>
      <h1 class="font-display text-2xl font-semibold text-ink">Page not found</h1>
      <p class="max-w-sm text-ink-soft">The page you're looking for doesn't exist — it may have been moved or withdrawn.</p>
      <a routerLink="/" class="min-h-[44px] inline-flex items-center px-5 rounded-control bg-accent-soft text-accent font-semibold">Back to catalog</a>
    </div>
  `,
})
export class NotFoundComponent {}
