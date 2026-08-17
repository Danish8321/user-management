import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, form, required } from '@angular/forms/signals';
import { CustomRoleResponse, CustomRolesService } from './custom-roles.service';
import { UserRoleAssignmentComponent } from './user-role-assignment.component';
import { AdminAppPermissionsComponent } from './admin-app-permissions.component';

@Component({
  selector: 'app-custom-role-list',
  imports: [FormField, FormRoot, UserRoleAssignmentComponent, AdminAppPermissionsComponent],
  templateUrl: './custom-role-list.component.html',
  styleUrl: './custom-role-list.component.scss',
})
export class CustomRoleListComponent {
  private readonly customRolesService = inject(CustomRolesService);

  /** Client Admin may not create Global-scoped custom roles (enforced server-side too; this is UX-only). */
  readonly isClientAdmin = input(false);
  /** The caller's own client id, used to scope roles they create when they're a Client Admin. */
  readonly callerClientId = input<string | null>(null);

  readonly selectedRole = signal<CustomRoleResponse | null>(null);

  toggleAssignment(role: CustomRoleResponse) {
    this.selectedRole.set(this.selectedRole()?.id === role.id ? null : role);
  }

  private readonly rolesResource = httpResource<CustomRoleResponse[]>(() => '/custom-roles');
  readonly roles = computed(() => this.rolesResource.value() ?? []);
  readonly isLoading = this.rolesResource.isLoading;
  readonly loadError = this.rolesResource.error;

  readonly canCreateGlobal = computed(() => !this.isClientAdmin());

  readonly createModel = signal({ name: '', global: false });
  readonly createForm = form(this.createModel, (schemaPath) => {
    required(schemaPath.name, { message: 'Role name is required' });
  });

  createRole() {
    if (this.createForm().invalid()) {
      this.createForm().markAsTouched();
      return;
    }

    const { name, global } = this.createModel();
    const clientId = this.canCreateGlobal() && global ? null : this.callerClientId();

    this.customRolesService.create({ name, clientId }).subscribe(() => {
      this.createModel.set({ name: '', global: false });
      this.rolesResource.reload();
    });
  }

  deleteRole(role: CustomRoleResponse) {
    this.customRolesService.delete(role.id).subscribe(() => this.rolesResource.reload());
  }
}
