import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/catalog/catalog-page.component').then(m => m.CatalogPageComponent), title: 'Digital Book Library' },
  { path: 'books/:id', loadComponent: () => import('./features/catalog/book-detail.component').then(m => m.BookDetailComponent), title: 'Book — Digital Book Library' },
  { path: '**', redirectTo: '' },
];
