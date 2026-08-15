import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, form, required } from '@angular/forms/signals';
import { GroupMembersComponent } from './group-members.component';
import { GroupResponse, GroupsService } from './groups.service';

@Component({
  selector: 'app-group-list',
  imports: [FormField, FormRoot, GroupMembersComponent],
  templateUrl: './group-list.component.html',
  styleUrl: './group-list.component.scss',
})
export class GroupListComponent {
  private readonly groupsService = inject(GroupsService);

  readonly selectedGroup = signal<GroupResponse | null>(null);

  toggleMembers(group: GroupResponse) {
    this.selectedGroup.set(this.selectedGroup()?.id === group.id ? null : group);
  }

  readonly appClientId = input.required<string>();
  /** Client Admin may not create Global-scoped groups (enforced server-side too; this is UX-only). */
  readonly isClientAdmin = input(false);
  /** The caller's own client id, used to scope groups they create when they're a Client Admin. */
  readonly callerClientId = input<string | null>(null);

  private readonly groupsResource = httpResource<GroupResponse[]>(
    () => `/apps/${this.appClientId()}/groups`,
  );
  readonly groups = computed(() => this.groupsResource.value() ?? []);
  readonly isLoading = this.groupsResource.isLoading;
  readonly loadError = this.groupsResource.error;

  readonly canCreateGlobal = computed(() => !this.isClientAdmin());

  readonly createModel = signal({ name: '', global: false });
  readonly createForm = form(this.createModel, (schemaPath) => {
    required(schemaPath.name, { message: 'Group name is required' });
  });

  createGroup() {
    if (this.createForm().invalid()) {
      this.createForm().markAsTouched();
      return;
    }

    const { name, global } = this.createModel();
    const clientId = this.canCreateGlobal() && global ? null : this.callerClientId();

    this.groupsService.create(this.appClientId(), { name, clientId }).subscribe(() => {
      this.createModel.set({ name: '', global: false });
      this.groupsResource.reload();
    });
  }

  deleteGroup(group: GroupResponse) {
    this.groupsService
      .delete(this.appClientId(), group.id, group.path)
      .subscribe(() => this.groupsResource.reload());
  }
}
