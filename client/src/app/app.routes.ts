import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: 'apps/:appClientId/groups',
    loadComponent: () =>
      import('./features/groups/group-list.component').then((m) => m.GroupListComponent),
  },
  {
    path: 'custom-roles',
    loadComponent: () =>
      import('./features/roles/custom-role-list.component').then((m) => m.CustomRoleListComponent),
  },
  {
    path: 'audit',
    loadComponent: () =>
      import('./features/audit/audit-log.component').then((m) => m.AuditLogComponent),
  },
];
