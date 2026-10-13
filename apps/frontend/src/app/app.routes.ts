import { Routes } from '@angular/router';
import { adminGuard } from './core/guards';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/catalog/catalog-page.component').then(m => m.CatalogPageComponent), title: 'Digital Book Library' },
  { path: 'books/:id', loadComponent: () => import('./features/catalog/book-detail.component').then(m => m.BookDetailComponent), title: 'Book — Digital Book Library' },
  { path: 'lists', loadComponent: () => import('./features/reading/lists-page.component').then(m => m.ListsPageComponent), title: 'Reading Lists — Digital Book Library' },
  { path: 'lists/:id', loadComponent: () => import('./features/reading/list-detail.component').then(m => m.ListDetailComponent), title: 'Reading List — Digital Book Library' },
  { path: 'login', loadComponent: () => import('./features/auth/login-page.component').then(m => m.LoginPageComponent), title: 'Sign in — Digital Book Library' },
  { path: 'admin', canActivate: [adminGuard], loadComponent: () => import('./features/admin/admin-page.component').then(m => m.AdminPageComponent), title: 'Admin — Digital Book Library' },
  { path: '**', loadComponent: () => import('./shared/not-found.component').then(m => m.NotFoundComponent), title: 'Not found — Digital Book Library' },
];
