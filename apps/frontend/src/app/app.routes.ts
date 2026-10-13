import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/catalog/catalog-page.component').then(m => m.CatalogPageComponent), title: 'Digital Book Library' },
  { path: '**', redirectTo: '' },
];
