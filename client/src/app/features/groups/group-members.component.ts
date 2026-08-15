import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { GroupMemberResponse, GroupsService } from './groups.service';

@Component({
  selector: 'app-group-members',
  templateUrl: './group-members.component.html',
  styleUrl: './group-members.component.scss',
})
export class GroupMembersComponent {
  private readonly groupsService = inject(GroupsService);

  readonly appClientId = input.required<string>();
  readonly groupId = input.required<string>();
  readonly path = input.required<string>();

  private readonly membersResource = httpResource<GroupMemberResponse[]>(
    () => `/apps/${this.appClientId()}/groups/${this.groupId()}/members`,
  );
  readonly members = computed(() => this.membersResource.value() ?? []);
  readonly isLoading = this.membersResource.isLoading;
  readonly loadError = this.membersResource.error;

  readonly addMemberModel = signal({ userId: '', clientId: '' });
  readonly removeMemberClientId = signal('');
  readonly bulkAddModel = signal({ userIds: '', clientId: '' });

  addMember() {
    const { userId, clientId } = this.addMemberModel();
    if (!userId || !clientId) {
      return;
    }

    this.groupsService
      .addMember(this.appClientId(), this.groupId(), this.path(), { userId, clientId })
      .subscribe(() => {
        this.addMemberModel.set({ userId: '', clientId: '' });
        this.membersResource.reload();
      });
  }

  removeMember(member: GroupMemberResponse) {
    const userClientId = this.removeMemberClientId();
    if (!userClientId) {
      return;
    }

    this.groupsService
      .removeMember(this.appClientId(), this.groupId(), member.userId, this.path(), userClientId)
      .subscribe(() => this.membersResource.reload());
  }

  bulkAdd() {
    const { userIds, clientId } = this.bulkAddModel();
    const parsedUserIds = userIds
      .split(',')
      .map((id) => id.trim())
      .filter((id) => id.length > 0);

    if (parsedUserIds.length === 0 || !clientId) {
      return;
    }

    const members = parsedUserIds.map((userId) => ({ userId, clientId }));

    this.groupsService
      .bulkAddMembers(this.appClientId(), this.groupId(), this.path(), members)
      .subscribe(() => {
        this.bulkAddModel.set({ userIds: '', clientId: '' });
        this.membersResource.reload();
      });
  }
}
