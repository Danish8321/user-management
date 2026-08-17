---
issue: 001-feature-access-control-groups-roles
scope: Custom roles slice (follow-up to 001-plan.md's Groups slice; stories 21-26)
status: in-progress
---

# Plan: Custom roles feature slice (Keycloak-backed)

Second slice on top of the Groups slice (`001-plan.md`, done): individually-assigned, single-app-scoped composite roles beneath a user's fixed base role, carrying this admin app's own permissions and/or one consuming app's feature client-roles. Same scoping/isolation pattern as groups (Global = Operation-Admin-only, Client-scoped = Client Admin for their own client), plus a base-role-escalation guard groups don't need.

## Tasks

### 1. Custom-role domain rules + scope enforcement — DONE
Files: `src/UserManagement.Domain/Roles/{CustomRoleScope,CustomRoleService,CustomRoleAccessDeniedException,BaseRoleEscalationException}.cs`, `tests/UserManagement.Api.Tests/Roles/CustomRoleServiceTests.cs`.
Change: `CustomRoleScope` (Global vs Client — no path round-trip like `GroupScope`, since Keycloak roles aren't tree-structured; scope is a value object here, carried as a role attribute at the infra layer in task 2/3). `CustomRoleService`: `EnsureCanManageRoleDefinition` (mirrors `EnsureCanManageGroupDefinition`), `EnsureCanAssignRole` (unlike group membership, no Global-carve-out — a custom role's own scope IS the assignment scope, so Client Admin can never assign an org-wide role even to their own users), `EnsureNoBaseRoleEscalation` (caller supplies the assignee's allowed-permissions ceiling rather than the service owning a hardcoded permission catalog — same reasoning as `EnsureSingleAppScope` taking scope values instead of a lookup). Reuses `UserManagement.Domain.Groups.BaseRole` rather than duplicating it (it's the same 3-role concept, not group-specific despite its current namespace).
Verify: `dotnet test --filter CustomRoleServiceTests` — **12/12 passed**. Full `dotnet test` — **60/60 passed**, no regression. Task 1 done and verified 2026-08-16.

### 2. Keycloak Admin client: composite-role + user-role-assignment support — DONE
Files: `src/UserManagement.Infrastructure/Keycloak/{IKeycloakAdminClient,KeycloakAdminClient,KeycloakRole}.cs` (extend), `tests/UserManagement.Api.Tests/Keycloak/KeycloakAdminClientTests.cs` (extend), `tests/UserManagement.Api.Tests/Controllers/FakeKeycloakAdminClient.cs` (extend — interface change forced it).
Change: custom roles modeled as Keycloak realm roles (`isComposite=true`, scope carried as a role `attributes` entry rather than a path, since roles aren't tree-structured like groups). `CreateCompositeRoleAsync(name, attributes)`, `DeleteRoleAsync(roleId)` (via `roles-by-id`), `AssignClientRolesToRoleAsync(roleId, appClientId, roleNames)` (diff+replace against `roles-by-id/{id}/composites/clients/{clientUuid}`, same pattern as `AssignClientRolesToGroupAsync`), `AssignRoleToUserAsync`/`RemoveRoleFromUserAsync` (realm role-mappings), `GetUserRolesAsync` (direct realm role-mappings — custom roles are individually assigned, no group-style Global carve-out).
Verify: `dotnet test --filter KeycloakAdminClientTests` — **10/10 passed** (6 existing + 4 new) against real Testcontainers Keycloak. Full `dotnet test` — **63/63 passed**, no regression. Task 2 done and verified 2026-08-16.

### 3. Custom-role CRUD + assignment API — DONE
Files: `src/UserManagement.Api/Controllers/CustomRolesController.cs`, `src/UserManagement.Api/Dtos/CustomRoleDtos.cs`, `tests/UserManagement.Api.Tests/Controllers/CustomRolesControllerTests.cs`, `src/UserManagement.Infrastructure/Keycloak/{IKeycloakAdminClient,KeycloakAdminClient,KeycloakRole}.cs` (extend — `GetCustomRolesAsync`/`GetCustomRoleAsync`), `tests/UserManagement.Api.Tests/Controllers/FakeKeycloakAdminClient.cs` (extend).
Change: **route/design deviation from the original task text** — `[Route("custom-roles")]`, not app-scoped (a custom role's consuming-app feature grant is assigned *after* creation, not at creation like a group's path; per-app filtering is task 5's job). No separate "permissions" endpoint for this admin app's own permission client-roles — that needs a configured admin-app-client-id decision not yet made; deferred rather than guessed (see task 5 note). Endpoints: `GET/POST custom-roles`, `DELETE {roleId}`, `PUT {roleId}/apps/{appClientId}/features` (assigns one consuming app's client-roles, reuses task-2's `AssignClientRolesToRoleAsync`), `POST {roleId}/assignments`/`DELETE {roleId}/assignments/{userId}`. Scope is read from Keycloak (`GetCustomRoleAsync`'s attributes), not trusted from a client-supplied query param like groups' `path` — unlike a group's path (which IS the resource's real identity, self-verifying), a role's scope is metadata separate from its id, so trusting a caller-supplied value would let a forged scope bypass `EnsureCanManageRoleDefinition`/`EnsureCanAssignRole`.
Verify: `dotnet test --filter CustomRolesControllerTests` — **8/8 passed** (fakes, same style as `GroupsControllerTests`). Full `dotnet test` — **73/73 passed**, no regression. Task 3 done and verified 2026-08-16.

### 4. Union effective-roles across groups + custom roles — DONE
Files: `tests/UserManagement.Api.Tests/Keycloak/KeycloakAdminClientTests.cs` (new test only — no production change needed).
Change: **no code change required** — `GetEffectiveClientRolesAsync`'s existing `role-mappings/clients/{kcClientId}/composite` call already asks Keycloak for the *effective* (transitively-resolved) client roles, and Keycloak resolves composite realm roles (custom roles) into that set the same as it resolves group-assigned client roles. Added `GetEffectiveClientRolesAsync_unions_a_group_derived_role_with_a_custom_role_derived_role` to pin this down as a regression guard (alice's existing `/team-a` → `feature-a` group grant, plus a fresh custom role granting `feature-b` for the same app, both show up in one effective-roles call). `EffectiveRolesController`'s isolation check needs no change — same seam covers both sources, confirmed by the untouched `GetEffectiveClientRolesAsync_never_returns_another_apps_roles` test still passing.
Verify: `dotnet test --filter KeycloakAdminClientTests` — **11/11 passed** (10 existing + 1 new), green on first run (no red phase needed — production code already correct, the task was proving it). Full `dotnet test` — **74/74 passed**, no regression. Task 4 done and verified 2026-08-16.

### 5. Combined effective-access view — DONE
Files: `src/UserManagement.Api/Controllers/UserAccessController.cs`, `src/UserManagement.Api/Dtos/UserAccessDtos.cs`, `tests/UserManagement.Api.Tests/Controllers/UserAccessControllerTests.cs`, `src/UserManagement.Infrastructure/Keycloak/{IKeycloakAdminClient,KeycloakAdminClient,KeycloakRole}.cs` (extend — `GetUserGroupsAsync`, `GetRoleClientRolesAsync`), `tests/UserManagement.Api.Tests/Controllers/FakeKeycloakAdminClient.cs` (extend).
Change: `GET apps/{appClientId}/users/{userId}/access` — returns groups the user belongs to filtered to ones carrying a role-mapping for this app (`GetUserGroupsAsync` ∩ `GetGroupsAsync(appClientId)`) + custom roles the user holds filtered to ones granting this app anything (`GetUserRolesAsync` filtered via new `GetRoleClientRolesAsync(roleId, appClientId)`, non-empty) + the resulting effective client-role union (reuses task 4's `GetEffectiveClientRolesAsync`), in one response (story 7, 26). Admin-only: no extra role gate added — `ActingUserMiddleware` already 401s without `X-Role` on any route that isn't `/effective-roles`, and this endpoint follows the existing unrestricted-read precedent set by `GroupsController`/`CustomRolesController`'s list endpoints (no story specifies a Client-Admin-only-sees-own-client restriction on this read, so none was invented). `GetEffectiveClientRolesAsync` refactored to call the new `GetUserGroupsAsync` instead of duplicating the group-fetch inline (no behavior change).
Verify: `dotnet test --filter UserAccessControllerTests` — **3/3 passed** (fakes, same style as `CustomRolesControllerTests`). Full `dotnet test` — **77/77 passed**, no regression. Task 5 done and verified 2026-08-16.

### 6. Angular: custom-role list/create/delete UI — DONE
Files: `client/src/app/features/roles/{custom-role-list.component,custom-role-list.component.spec}.ts` (+html/scss), `client/src/app/features/roles/custom-roles.service.ts`, `client/src/app/api-types.ts` (regenerated), `client/src/app/app.routes.ts` (new `custom-roles` lazy route).
Change: mirrors `group-list.component` from the start (Angular 22 best practices applied directly, not as a follow-up pass this time): `httpResource()` for the list read, `input()`/`computed()` for `isClientAdmin`/`callerClientId`/`canCreateGlobal`, Signal Forms (`form()`/`FormField`/`FormRoot`) for the create form, `@Service()` decorator (not `@Injectable({providedIn:'root'})`), native `@if`/`@for` control flow, labelled inputs (WCAG AA). List isn't app-scoped in the API (task 3's route is `custom-roles`, not app-nested), so the component takes no `appClientId` input, unlike `GroupListComponent`. `CustomRolesService` also carries `assignFeatures`/`assignToUser`/`unassignFromUser` wrappers now (used by task 7). Regenerated `api-types.ts` against the Api's live `/openapi/v1.json` (had to run the Api with `ASPNETCORE_ENVIRONMENT=Development` — the dev-only OpenAPI doc 404s under the default `Production` env — verified via `mcp__angular-cli__get_best_practices` guide and confirmed against `list_projects`' `frameworkVersion: 22`).
Verify: `ng lint` — clean. `ng test --watch=false` — **18/18 passed** (4 new: load/create/delete/hide-Global, same shape as `GroupListComponent`'s spec). Full `dotnet test` — **77/77 passed**, no regression (types regeneration and route addition are client-only). Task 6 done and verified 2026-08-17.

### 7. Angular: per-user role assignment UI
Files: `client/src/app/features/roles/{user-role-assignment.component,user-role-assignment.component.spec}.ts` (+html/scss).
Change: single assign/unassign per user (no bulk — out of scope per spec §Out of Scope). Requires manual clientId entry for the target user, same documented tradeoff as ticket 003 (members UI) unless task 5's combined view is wired in first to source it.
Verify: `ng test --watch=false` green, `ng lint` clean.

### 8. End-to-end integration test: combined union, escalation guard, isolation
Files: `tests/UserManagement.Api.Tests/EndToEnd/CustomRoleAccessE2ETests.cs` (reuses `EndToEndFixture`).
Change: full-stack test against real Keycloak + Postgres: (a) union of one group-derived role + one custom-role-derived role for the same app resolves correctly via effective-roles; (b) a custom role carrying admin-app permissions above the assignee's base role is rejected (escalation guard); (c) Client Admin cannot create an org-wide custom role or assign a role to another client's user; (d) cross-app isolation holds for custom-role-derived roles same as group-derived ones.
Verify: `dotnet test --filter CustomRoleAccessE2ETests` green; full `dotnet test` green (no regression on plan-001's 48).

## Progress
- [x] 1. Custom-role domain rules
- [x] 2. Keycloak client: composite roles
- [x] 3. Custom-role CRUD + assignment API
- [x] 4. Union effective-roles (groups + custom roles)
- [x] 5. Combined effective-access view
- [x] 6. Angular custom-role list/create/delete
- [ ] 7. Angular per-user role assignment
- [ ] 8. E2E: union, escalation guard, isolation
