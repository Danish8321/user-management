---
issue: 001-feature-access-control-groups-roles
scope: Admin-app permissions on custom roles + base-role escalation guard (closes ticket 005) — stories 21, 26 and the spec's role-interaction rule
status: done
---

# Plan: Admin-app permissions and the escalation guard

Issue 001's stories are all built, but one rule in it is enforced nowhere reachable: *"a custom role
cannot grant a Client-role user Operation-Admin-level admin-app permissions"*. `CustomRoleService.EnsureNoBaseRoleEscalation`
exists and is unit-tested, but no HTTP path calls it, because half of story 21 — a custom role
carrying **this admin app's own** permissions (`manage-groups`, `view-audit-log`) — was never built:
this app has no registered Keycloak client and no permission catalog (ticket 005).

This slice builds that half and wires the guard, at both mutation points. Enforcement decisions are
recorded in ticket 006: the assignee's base role is read from Keycloak (never taken from the
caller), and a user with no base realm role is treated as `Client` so provisioning gaps fail closed.

## Tasks

### 1. Admin-app permission catalog and per-base-role ceiling (domain) — DONE
Files: `src/UserManagement.Domain/Roles/AdminAppPermissions.cs`, `tests/UserManagement.Api.Tests/Roles/AdminAppPermissionsTests.cs`.
Change: the catalog of this app's own permission client-roles, and `AllowedFor(BaseRole)` returning the ceiling for each base role — Operation Admin: everything; Client Admin: everything except the org-wide ones; Client: nothing. Pure data + decision logic, no I/O, so the existing `EnsureNoBaseRoleEscalation` can be fed from it.
Catalog: manage-groups, manage-custom-roles, view-audit-log, manage-all-clients (the last is org-wide, so no Client Admin may hold it).
Verify: `dotnet test --filter AdminAppPermissionsTests` — **6/6 passed**.

### 2. Register this admin app as a Keycloak client (config + realm) — DONE
Files: `src/UserManagement.Infrastructure/Keycloak/KeycloakOptions.cs`, `tests/UserManagement.Api.Tests/Keycloak/realm-export.json`, `tests/UserManagement.Api.Tests/EndToEnd/EndToEndFixture.cs`, `tests/UserManagement.Api.Tests/Keycloak/KeycloakContainerFixture.cs`.
Change: `KeycloakOptions.AdminAppClientId` (default `user-management-app`), and a `user-management-app` client in the test realm carrying the catalog from task 1 as client-roles, plus the three base roles as realm roles. Mirrors `clm-app`'s registration, including `fullScopeAllowed: false`.
Also added users bob (ClientAdmin) and carol (Client); alice deliberately keeps no base realm role, so the fail-closed default has a fixture to prove it against.
Verify: `dotnet test --filter Keycloak` — **14/14 passed**, realm change disturbed nothing.

### 3. Keycloak reads: assignee base role and role holders — DONE
Files: `src/UserManagement.Infrastructure/Keycloak/{IKeycloakAdminClient,KeycloakAdminClient}.cs`, `tests/UserManagement.Api.Tests/Keycloak/KeycloakAdminClientTests.cs`.
Change: `GetUserBaseRoleAsync(userId)` (realm-role membership, `Client` when none) and `GetRoleMembersAsync(roleId)` (who currently holds a custom role). Both are reads the guard needs and neither exists today.
GetRoleMembersAsync resolves the role id to a name first — Keycloak keys its holders endpoint by role name, not id.
Verify: `dotnet test --filter KeycloakAdminClientTests` — **14/14 passed** (3 new) against real Keycloak. Full `dotnet test` — **119/119 passed**. Tasks 1-3 done and verified 2026-08-17.

### 4. Wire the guard into both mutation paths (API) — DONE
Files: `src/UserManagement.Api/Controllers/CustomRolesController.cs`, `tests/UserManagement.Api.Tests/Controllers/CustomRolesControllerTests.cs`.
Change: on assignment, compare the role's current admin-app permissions against the assignee's ceiling; on `PUT .../apps/{adminAppClientId}/features`, compare the *new* permission set against every current holder's ceiling. Both return 403 on violation. Only the admin app's own client id triggers this — consuming-app features are unaffected.
Both guards read the ceiling from Keycloak, never from the request body (ticket 006) — a caller-supplied ceiling is forgeable.
Verify: `dotnet test --filter CustomRolesControllerTests` — **13/13 passed** (6 new, 3 of them red first). `.claude/scripts/check.sh` — **OK** (backend 124/124, client 27/27, lint clean).

### 5. Expose the catalog and wire the UI — DONE
Files: `src/UserManagement.Api/Controllers/AdminAppController.cs`, `src/UserManagement.Api/Dtos/AdminAppDtos.cs`, `client/src/app/features/roles/*`, `client/src/app/api-types.ts` (regenerate).
Change: `GET /admin-app/permissions` returning the admin app's client id and its permission catalog, so the custom-role UI can offer permission checkboxes without hardcoding either. UI: assign admin-app permissions to a custom role, surfacing the 403 when the guard rejects it.
New `AdminAppPermissionsComponent`: loads the catalog via httpResource, checkboxes, reuses existing `CustomRolesService.assignFeatures` (admin app's own client id is just another `appClientId`) — no new service method needed. Mounted next to the existing per-role Assign panel.
Verify: `dotnet test --filter AdminAppControllerTests` — 1/1 passed. `ng test` — 30/30 passed (3 new). `.claude/scripts/check.sh` — **OK** (backend 125/125, client 30/30, lint clean).

### 6. End-to-end escalation test — DONE
Files: `tests/UserManagement.Api.Tests/EndToEnd/CustomRoleAccessE2ETests.cs` (extend).
Change: through the real stack — a role carrying `manage-groups` cannot be assigned to a `Client`-base-role user, the same role can be assigned to a Client Admin, and widening a role held by a Client user is rejected. This is the case plan-004 task 8 explicitly scoped out for lack of an HTTP path; closes ticket 005.
Verify: `dotnet test --filter CustomRoleAccessE2ETests` — **7/7 passed** (3 new, all green first run against real Keycloak — the guard logic itself was already exercised by task 4's controller tests; this only proves the real HTTP path + real Keycloak roundtrip). `.claude/scripts/check.sh` — **OK** (backend 128/128, client 30/30, lint clean). Closes ticket 005.

## Progress
- [x] 1. Permission catalog + ceiling (domain)
- [x] 2. Admin app registered as a Keycloak client
- [x] 3. Keycloak reads: base role, role holders
- [x] 4. Guard wired into both mutation paths
- [x] 5. Catalog endpoint + UI
- [x] 6. E2E escalation test
