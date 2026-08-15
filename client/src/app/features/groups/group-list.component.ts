import { Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GroupResponse, GroupsService } from './groups.service';

@Component({
  selector: 'app-group-list',
  imports: [FormsModule],
  templateUrl: './group-list.component.html',
  styleUrl: './group-list.component.scss',
})
export class GroupListComponent {
  private readonly groupsService = inject(GroupsService);

  readonly appClientId = input.required<string>();
  /** Client Admin may not create Global-scoped groups (enforced server-side too; this is UX-only). */
  readonly isClientAdmin = input(false);
  /** The caller's own client id, used to scope groups they create when they're a Client Admin. */
  readonly callerClientId = input<string | null>(null);

  readonly groups = signal<GroupResponse[]>([]);
  readonly newGroupName = signal('');
  readonly createAsGlobal = signal(false);

  canCreateGlobal() {
    return !this.isClientAdmin();
  }

  constructor() {
    effect(() => {
      this.appClientId();
      this.reload();
    });
  }

  reload() {
    this.groupsService.list(this.appClientId()).subscribe((groups) => this.groups.set(groups));
  }

  createGroup() {
    const name = this.newGroupName().trim();
    if (!name) {
      return;
    }

    const clientId = this.canCreateGlobal() && this.createAsGlobal() ? null : this.callerClientId();
    this.groupsService.create(this.appClientId(), { name, clientId }).subscribe(() => {
      this.newGroupName.set('');
      this.reload();
    });
  }

  deleteGroup(group: GroupResponse) {
    this.groupsService.delete(this.appClientId(), group.id, group.path).subscribe(() => this.reload());
  }
}
