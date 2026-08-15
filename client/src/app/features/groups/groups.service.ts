import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import type { components } from '../../api-types';

export type GroupResponse = components['schemas']['GroupResponse'];
export type CreateGroupRequest = components['schemas']['CreateGroupRequest'];
export type GroupMemberResponse = components['schemas']['GroupMemberResponse'];
export type AddMemberRequest = components['schemas']['AddMemberRequest'];

/** Mutation endpoints only — reads use httpResource() directly at the call site (see GroupListComponent). */
@Service()
export class GroupsService {
  private readonly http = inject(HttpClient);

  create(appClientId: string, request: CreateGroupRequest) {
    return this.http.post<GroupResponse>(`/apps/${appClientId}/groups`, request);
  }

  delete(appClientId: string, groupId: string, path: string) {
    return this.http.delete<void>(`/apps/${appClientId}/groups/${groupId}`, { params: { path } });
  }

  addMember(appClientId: string, groupId: string, path: string, request: AddMemberRequest) {
    return this.http.post<void>(`/apps/${appClientId}/groups/${groupId}/members`, request, {
      params: { path },
    });
  }

  removeMember(appClientId: string, groupId: string, userId: string, path: string, userClientId: string) {
    return this.http.delete<void>(`/apps/${appClientId}/groups/${groupId}/members/${userId}`, {
      params: { path, userClientId },
    });
  }

  bulkAddMembers(appClientId: string, groupId: string, path: string, members: AddMemberRequest[]) {
    return this.http.post<void>(
      `/apps/${appClientId}/groups/${groupId}/members:bulk`,
      { members },
      { params: { path } },
    );
  }
}
