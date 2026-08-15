import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import type { components } from '../../api-types';

export type GroupResponse = components['schemas']['GroupResponse'];
export type CreateGroupRequest = components['schemas']['CreateGroupRequest'];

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
}
