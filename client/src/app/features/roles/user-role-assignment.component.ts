import { Component, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, form, required } from '@angular/forms/signals';
import { CustomRolesService } from './custom-roles.service';

/**
 * Single assign/unassign of one custom role to one user (no bulk — out of scope per spec).
 * Target user's clientId is entered manually rather than looked up: task 5's combined
 * effective-access view isn't wired into a picker UI, so there's no other source for it yet.
 */
@Component({
  selector: 'app-user-role-assignment',
  imports: [FormField, FormRoot],
  templateUrl: './user-role-assignment.component.html',
  styleUrl: './user-role-assignment.component.scss',
})
export class UserRoleAssignmentComponent {
  private readonly customRolesService = inject(CustomRolesService);

  readonly roleId = input.required<string>();

  readonly assignModel = signal({ userId: '', clientId: '' });
  readonly assignForm = form(this.assignModel, (schemaPath) => {
    required(schemaPath.userId, { message: 'User ID is required' });
    required(schemaPath.clientId, { message: 'Client ID is required' });
  });

  readonly unassignModel = signal({ userId: '', clientId: '' });
  readonly unassignForm = form(this.unassignModel, (schemaPath) => {
    required(schemaPath.userId, { message: 'User ID is required' });
    required(schemaPath.clientId, { message: 'Client ID is required' });
  });

  readonly assignError = signal<string | null>(null);
  readonly unassignError = signal<string | null>(null);
  readonly assignSucceeded = signal(false);
  readonly unassignSucceeded = signal(false);

  assign() {
    this.assignSucceeded.set(false);
    this.assignError.set(null);
    if (this.assignForm().invalid()) {
      this.assignForm().markAsTouched();
      return;
    }

    const { userId, clientId } = this.assignModel();
    this.customRolesService.assignToUser(this.roleId(), { userId, clientId }).subscribe({
      next: () => {
        this.assignModel.set({ userId: '', clientId: '' });
        this.assignSucceeded.set(true);
      },
      error: () => this.assignError.set('Could not assign the role.'),
    });
  }

  unassign() {
    this.unassignSucceeded.set(false);
    this.unassignError.set(null);
    if (this.unassignForm().invalid()) {
      this.unassignForm().markAsTouched();
      return;
    }

    const { userId, clientId } = this.unassignModel();
    this.customRolesService.unassignFromUser(this.roleId(), userId, clientId).subscribe({
      next: () => {
        this.unassignModel.set({ userId: '', clientId: '' });
        this.unassignSucceeded.set(true);
      },
      error: () => this.unassignError.set('Could not unassign the role.'),
    });
  }
}
