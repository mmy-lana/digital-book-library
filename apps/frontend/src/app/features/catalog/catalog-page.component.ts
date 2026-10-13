import { Component } from '@angular/core';

/** Catalog landing page for the Task 1 baseline; the full book grid, search, and pagination are composed in Task 3. */
@Component({
  selector: 'app-catalog-page',
  standalone: true,
  template: `
    <h1 class="font-display text-2xl font-semibold text-ink">The Catalog</h1>
    <p class="mt-2 text-ink-soft">Browse, search, and collect — the catalog arrives with Feature Module 1.</p>
  `,
})
export class CatalogPageComponent {}
