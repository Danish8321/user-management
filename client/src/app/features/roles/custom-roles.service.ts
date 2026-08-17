import { HttpClient } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import type { components } from '../../api-types';

export type CustomRoleResponse = components['schemas']['CustomRoleResponse'];
export type CreateCustomRoleRequest = components['schemas']['CreateCustomRoleRequest'];
export type AssignRoleFeaturesRequest = components['schemas']['AssignRoleFeaturesRequest'];
export type AssignRoleToUserRequest = components['schemas']['AssignRoleToUserRequest'];
export type AdminAppPermissionsResponse = components['schemas']['AdminAppPermissionsResponse'];

/** Mutation endpoints only — reads use httpResource() directly at the call site (see CustomRoleListComponent). */
@Service()
export class CustomRolesService {
  private readonly http = inject(HttpClient);

  create(request: CreateCustomRoleRequest) {
    return this.http.post<CustomRoleResponse>('/custom-roles', request);
  }

  delete(roleId: string) {
    return this.http.delete<void>(`/custom-roles/${roleId}`);
  }

  assignFeatures(roleId: string, appClientId: string, request: AssignRoleFeaturesRequest) {
    return this.http.put<void>(`/custom-roles/${roleId}/apps/${appClientId}/features`, request);
  }

  assignToUser(roleId: string, request: AssignRoleToUserRequest) {
    return this.http.post<void>(`/custom-roles/${roleId}/assignments`, request);
  }

  unassignFromUser(roleId: string, userId: string, userClientId: string) {
    return this.http.delete<void>(`/custom-roles/${roleId}/assignments/${userId}`, {
      params: { userClientId },
    });
  }
}
