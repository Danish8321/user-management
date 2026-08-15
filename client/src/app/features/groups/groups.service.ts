import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import type { components } from '../../api-types';

export type GroupResponse = components['schemas']['GroupResponse'];
export type CreateGroupRequest = components['schemas']['CreateGroupRequest'];

@Injectable({ providedIn: 'root' })
export class GroupsService {
  private readonly http = inject(HttpClient);

  list(appClientId: string) {
    return this.http.get<GroupResponse[]>(`/apps/${appClientId}/groups`);
  }

  create(appClientId: string, request: CreateGroupRequest) {
    return this.http.post<GroupResponse>(`/apps/${appClientId}/groups`, request);
  }

  delete(appClientId: string, groupId: string, path: string) {
    return this.http.delete<void>(`/apps/${appClientId}/groups/${groupId}`, { params: { path } });
  }
}
