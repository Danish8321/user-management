import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { AdminAppPermissionsResponse, CustomRolesService } from './custom-roles.service';

/**
 * Assigns this admin app's own permissions (manage-groups, view-audit-log, ...) to a custom role.
 * The catalog and the app's client id both come from the server (task 5) so nothing here is
 * hardcoded; the server-side escalation guard (plan-008 task 4) is the actual enforcement — a 403
 * here just means the role is currently held by someone whose base role can't carry it.
 */
@Component({
  selector: 'app-admin-app-permissions',
  templateUrl: './admin-app-permissions.component.html',
  styleUrl: './admin-app-permissions.component.scss',
})
export class AdminAppPermissionsComponent {
  private readonly customRolesService = inject(CustomRolesService);

  readonly roleId = input.required<string>();

  private readonly catalogResource = httpResource<AdminAppPermissionsResponse>(
    () => '/admin-app/permissions',
  );
  readonly catalog = computed(() => this.catalogResource.value()?.permissions ?? []);
  readonly adminAppClientId = computed(() => this.catalogResource.value()?.clientId ?? '');

  readonly selected = signal<string[]>([]);
  readonly assignError = signal<string | null>(null);
  readonly assignSucceeded = signal(false);

  toggle(permission: string) {
    this.selected.update((current) =>
      current.includes(permission)
        ? current.filter((p) => p !== permission)
        : [...current, permission],
    );
  }

  assign() {
    this.assignError.set(null);
    this.assignSucceeded.set(false);
    this.customRolesService
      .assignFeatures(this.roleId(), this.adminAppClientId(), { features: this.selected() })
      .subscribe({
        next: () => this.assignSucceeded.set(true),
        error: () => this.assignError.set('Could not assign these permissions to the role.'),
      });
  }
}
