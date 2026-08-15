import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: 'apps/:appClientId/groups',
    loadComponent: () =>
      import('./features/groups/group-list.component').then((m) => m.GroupListComponent),
  },
];
