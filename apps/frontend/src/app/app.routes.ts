import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/catalog/catalog-page.component').then(m => m.CatalogPageComponent), title: 'Digital Book Library' },
  { path: 'books/:id', loadComponent: () => import('./features/catalog/book-detail.component').then(m => m.BookDetailComponent), title: 'Book — Digital Book Library' },
  { path: 'lists', loadComponent: () => import('./features/reading/lists-page.component').then(m => m.ListsPageComponent), title: 'Reading Lists — Digital Book Library' },
  { path: 'lists/:id', loadComponent: () => import('./features/reading/list-detail.component').then(m => m.ListDetailComponent), title: 'Reading List — Digital Book Library' },
  { path: 'login', loadComponent: () => import('./features/auth/login-page.component').then(m => m.LoginPageComponent), title: 'Sign in — Digital Book Library' },
  { path: '**', redirectTo: '' },
];
