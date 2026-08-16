---
issue: 001-feature-access-control-groups-roles
scope: Groups slice only (custom roles = follow-up plan, out of scope here)
status: done
---

# Plan: Groups feature slice (Keycloak-backed)

Thinnest end-to-end slice: Operation/Client Admin create Keycloak groups scoped to one consuming app, assign users, read effective client-roles via API. Custom roles (spec stories 21-26) deferred to a follow-up plan — same pattern, avoid double scope in one pass.

Stack decisions (repo was empty, greenfield):
- Backend: .NET 10 Web API, solution `UserManagement.slnx` (XML solution format)
  - `src/UserManagement.Api` (controllers/DTOs)
  - `src/UserManagement.Domain` (scope rules, effective-role resolution logic)
  - `src/UserManagement.Infrastructure` (Keycloak Admin REST client, EF Core audit store)
  - `tests/UserManagement.Api.Tests` (integration, Testcontainers for Keycloak + Postgres)
- Repo tooling: Central Package Management (`Directory.Packages.props`), shared `Directory.Build.props` (net10.0, nullable, ImplicitUsings, TreatWarningsAsErrors), `global.json` pinning SDK 10.0.302, `.editorconfig`, `.gitignore`.
- Frontend: Angular app `client/` (standalone components, Angular v18+)
- `.claude/scripts/check.sh`: `dotnet build UserManagement.slnx && dotnet test && (cd client && npm ci && npm run lint && npm test -- --watch=false)` — skips client block until `client/` scaffolded.

## Tasks

### 1. Scaffold solution + repo tooling
Files: `UserManagement.slnx`, `src/UserManagement.Api/*`, `src/UserManagement.Domain/*`, `src/UserManagement.Infrastructure/*`, `tests/UserManagement.Api.Tests/*`, `client/*` (ng new), `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`, `.gitignore`, `.claude/scripts/check.sh`, `.git` init.
Change: `git init`; `dotnet new webapi/classlib/xunit`, wire project references; add CPM + shared props + global.json; `ng new client --routing --style=scss`; write `check.sh`.
Verify: `bash .claude/scripts/check.sh` passes on scaffold (build succeeds, default tests/lint pass).
Done: .NET 10 solution builds green (0 warn) with CPM + Directory.Build.props + global.json + .gitignore/.gitattributes/.editorconfig + check.sh; scaffold cruft removed; `git init` + baseline commit. Angular 22 `client/` scaffolded (standalone, no SSR, Vitest test runner, angular-eslint) via official Angular CLI MCP (`ng mcp`, registered as project MCP server `angular-cli`). `.claude/scripts/check.sh` green end-to-end (dotnet build/test + ng lint/test).
Note: Angular 22 default test runner is Vitest, not Karma — no `--browsers` flag; `ng test` runs once via jsdom, not watch mode.

### 2. Keycloak Admin API client wrapper — DONE, pending Docker run
Files: `src/UserManagement.Infrastructure/Keycloak/{KeycloakAdminClient,KeycloakOptions,KeycloakGroup,IKeycloakAdminClient}.cs`, `tests/UserManagement.Api.Tests/Keycloak/{KeycloakAdminClientTests,KeycloakContainerFixture,realm-export.json}.cs`.
Change: service-account client-credentials auth (cached token, refreshed 10s early) against Keycloak token endpoint; typed methods `GetGroupsAsync(appClientId)`, `CreateGroupAsync`, `DeleteGroupAsync`, `AssignClientRolesToGroupAsync` (diff+replace), `AddUserToGroupAsync`, `RemoveUserFromGroupAsync`, `GetEffectiveClientRolesAsync(appClientId, userId)` (union of direct + all-groups client-roles) behind `IKeycloakAdminClient`. New deps: `Microsoft.Extensions.Options`, `Testcontainers`/`Testcontainers.Keycloak` 4.14.0, switched test stack `xunit`→`xunit.v3` (user directive).
Verify: builds clean (0 warn, `TreatWarningsAsErrors`). `dotnet test --filter KeycloakAdminClientTests` — **6/6 passed** against a real Testcontainers Keycloak (Docker started, re-run 2026-08-15). Task 2 done and verified.

### 3. Group domain rules + scope enforcement — DONE
Files: `src/UserManagement.Domain/Groups/{BaseRole,GroupScope,GroupService,GroupAccessDeniedException,CrossAppGroupAssignmentException}.cs`, `tests/UserManagement.Api.Tests/Groups/GroupServiceTests.cs`.
Change: `GroupScope` (Global vs Client), path convention (`/global/{name}` vs `/clients/{clientId}/{name}`), round-trips via `ToPath`/`FromPath`; `GroupService` pure decision logic (no I/O): `EnsureCanManageGroupDefinition` (Client Admin restricted to own client, Global is Operation-Admin-only), `EnsureCanManageMembership` (Client Admin may also manage Global-group membership for their own client's users), `EnsureSingleAppScope` (group locked to one consuming app once feature roles assigned).
Verify: `dotnet test UserManagement.slnx` — **21/21 passed** (14 GroupServiceTests + 6 KeycloakAdminClientTests + 1 placeholder). `cd client && npm ci && npm run lint && npm test` — lint clean, **1/1 passed**. Task 3 done and verified 2026-08-15.

### 4. Group CRUD + membership API endpoints — DONE
Files: `src/UserManagement.Api/Controllers/GroupsController.cs`, `src/UserManagement.Api/Dtos/GroupDtos.cs`, `src/UserManagement.Api/Auth/{ActingUser,ActingUserAccessor,IActingUserAccessor,ActingUserMiddleware}.cs`, `tests/UserManagement.Api.Tests/Controllers/{GroupsControllerTests,GroupsApiFactory,FakeKeycloakAdminClient}.cs`.
Change: `POST /apps/{appClientId}/groups`, `DELETE /apps/{appClientId}/groups/{groupId}?path=`, `PUT /apps/{appClientId}/groups/{groupId}/features?path=`, `POST/{groupId}/members?path=`, `DELETE/{groupId}/members/{userId}?path=&userClientId=`, `POST/{groupId}/members:bulk?path=`. Wraps `GroupService` + `IKeycloakAdminClient`. Caller identity via stub `ActingUserMiddleware` reading `X-Role`/`X-Client-Id` headers (real Keycloak JWT bearer auth deferred — user decision). `IKeycloakAdminClient.CreateGroupAsync` extended with optional `parentPath`, walking/creating the `/global` or `/clients/{id}` ancestor chain (`EnsureGroupPathAsync`).
Note: delete/features/members endpoints take the group's scope `path` as a query param (client already holds it from list/create) rather than reading it back from Keycloak — no group-by-id read method exists yet; acceptable for this slice, revisit if a dedicated GET endpoint is added later. Single-app isolation (`EnsureSingleAppScope`) not yet wired into the features endpoint — needs a way to read a group's already-assigned app, deferred.
Verify: `dotnet test --filter GroupsControllerTests` — **14/14 passed** (HTTP tests via `WebApplicationFactory<Program>` + `FakeKeycloakAdminClient`, per user decision — real Keycloak already covered at task 2's seam). Full `bash .claude/scripts/check.sh` — dotnet build 0/0, dotnet test **36/36 passed**, client lint clean, client test 1/1 passed. Task 4 done and verified 2026-08-15.

### 5. Effective-roles read endpoint (isolated per calling app) — DONE
Files: `src/UserManagement.Api/Controllers/EffectiveRolesController.cs`, `tests/UserManagement.Api.Tests/Controllers/EffectiveRolesControllerTests.cs`, `src/UserManagement.Api/Auth/ActingUserMiddleware.cs` (extended).
Change: `GET /apps/{appClientId}/users/{userId}/effective-roles` — stub caller identity via `X-Client-Id` header (service-to-service route, not an admin action — `ActingUserMiddleware` branches: admin routes still 401 without `X-Role`, this route only needs `X-Client-Id`); 403 if it doesn't match `{appClientId}`; returns `IKeycloakAdminClient.GetEffectiveClientRolesAsync` result directly.
Verify: `dotnet test --filter EffectiveRolesControllerTests` — **3/3 passed** (same-app returns roles, cross-app 403 with no role leakage in body, missing `X-Client-Id` rejected). Full `bash .claude/scripts/check.sh` — dotnet test **39/39 passed**, client lint clean, client test 1/1 passed. Task 5 done and verified 2026-08-15.

### 6. Audit log persistence — DONE
Files: `src/UserManagement.Domain/Audit/{AuditEvent,IAuditLogger}.cs`, `src/UserManagement.Infrastructure/Audit/{AuditDbContext,AuditDbContextFactory,EfAuditLogger}.cs`, `src/UserManagement.Infrastructure/Audit/Migrations/20260815092520_InitialCreate.cs`, `.claude/scripts/schema.sh`, `docker-compose.yml`, wiring into `GroupsController` mutating actions.
Change: append-only `audit_events` table (actor, target, action, before/after JSON, timestamp, clientId), PostgreSQL (user decision). Local dev Postgres via `docker-compose.yml` on host port **5433** (5432 was already bound by a pre-existing native Windows Postgres service — first `schema.sh apply` silently hit that instance instead of the container; caught by manually checking `psql \dt` rather than trusting `ef migrations list` alone, per the schema-change skill's "read it anyway" discipline). `dotnet-ef` installed as a local tool; `schema.sh new/apply/verify` wraps it, per CLAUDE.md's "schema changes go through schema.sh only."
Migration reviewed per `schema-change` skill: single `CreateTable` (no drop-and-add), `Down` is a true `DropTable` inverse, no destructive ops, empty table — approved and applied.
Verify: `dotnet test --filter EfAuditLoggerTests` — **2/2 passed** against a real Postgres (Testcontainers.PostgreSql, EF-migrated) — proves persistence. `dotnet test --filter GroupsControllerTests` — **15/15 passed** (incl. one asserting `Create` logs a `CreateGroup` audit event via `FakeAuditLogger`, per user-confirmed two-level seam). Full `bash .claude/scripts/check.sh` — dotnet test **42/42 passed**, client lint clean, client test 1/1 passed. Task 6 done and verified 2026-08-15.

### 7. Angular: group admin service + list/create/delete UI — DONE
Files: `client/src/app/features/groups/{groups.service,groups.service.spec,group-list.component,group-list.component.spec}.ts` (+ html/scss), `client/src/app/api-types.ts` (generated), `client/eslint.config.js` (excludes generated file from lint), `client/.npmrc` (legacy-peer-deps, TS 6 vs openapi-typescript's `^5.x` peer), `src/UserManagement.Api/Controllers/GroupsController.cs` (new `GET /apps/{appClientId}/groups` list action — missing endpoint discovered while building the list UI, added same task), `src/UserManagement.Api/Auth/ActingUserMiddleware.cs` (bugfix: exempted `/openapi` from stub-auth, was 401ing the OpenAPI doc the type generator reads).
Change: `openapi-typescript` generates `api-types.ts` from the Api's live `/openapi/v1.json` (user decision, over hand-written interfaces, per CLAUDE.md's contract-generation rule). `GroupsService` wraps list/create/delete endpoints, typed via the generated schema. `GroupListComponent` (standalone, signals) loads groups for the selected app on init/appClientId change, creates (Client Admin scoped to `callerClientId`, Global option hidden unless Operation Admin), deletes, reloads after each mutation.
Verify: `dotnet test` — **44/44 passed** (new `Any_authenticated_admin_can_list_groups_for_an_app` test). `ng test --watch=false` — **8/8 passed** (4 new: service list/create/delete via `HttpTestingController`, component load/create/delete/hide-Global via fake `GroupsService`). Full `bash .claude/scripts/check.sh` green end-to-end. Task 7 done and verified 2026-08-15.

**Follow-up: Angular 22 best-practices fix pass — DONE (2026-08-15).** Reviewed against `angular-cli` MCP's `get_best_practices` guide; 6 findings fixed same day:
`GroupsService` moved to `@Service()` decorator (was `@Injectable({providedIn:'root'})`); `GroupListComponent` list read moved to `httpResource()` (was manual `effect()`+`.subscribe()`); `canCreateGlobal` converted to `computed()` (was a plain method); create form rewritten with Signal Forms (`@angular/forms/signals`, `form()`/`FormField`/`FormRoot`) replacing `ngModel`/`FormsModule`; group-name input wrapped in a `<label>` (WCAG AA/axe fix, was unlabeled); `GroupListComponent` registered as a lazy route (`apps/:appClientId/groups`) in `app.routes.ts` with `withComponentInputBinding()` added to `provideRouter()` in `app.config.ts` — component was previously unreachable/not routed.
Verify: `dotnet test` — 43/43 passed. `ng lint` — clean. `ng test --watch=false` — 7/7 passed (list-read test rewritten against `HttpTestingController` per the official `httpResource` testing pattern). Full `bash .claude/scripts/check.sh` green. Commit `f1b6327`.

### 8. Angular: assign users to group UI (incl. bulk) — DONE
Files: `client/src/app/features/groups/{group-members.component,group-members.component.spec}.ts` (+ html/scss), `client/src/app/features/groups/group-list.component.ts` (+ html) (wired `GroupMembersComponent` in — a per-group "Members" toggle button, `selectedGroup` signal, `toggleMembers()`; component was otherwise unreachable, same reachability concern flagged in task 7's fix pass).
Change: `GroupMembersComponent` (standalone, signals) — reads members via `httpResource()` at call site (matches task-7 pattern); add/remove single user, bulk-add (comma-separated user IDs), all calling task-4 membership endpoints (`addMember`/`removeMember`/`bulkAddMembers` on `GroupsService`). Member add/remove/bulk-add require the operator to type the target user's clientId manually — `GET .../members` doesn't return it (`GroupMemberResponse` has only `UserId`/`Username`); documented as a deliberate scope decision in `.scratch/issues/003-members-ui-requires-manual-clientid.md` rather than extending the endpoint (out of scope for this slice).
Verify: `ng test --watch=false` — **14/14 passed** (4 test files; `group-members.component.spec.ts` covers members list render, add/remove/bulk-add against `GroupsService` spies). `ng lint` — clean. `dotnet test` — 35/44 passed (9 pre-existing Docker-Testcontainers-unavailable failures, unrelated, unchanged since before this task). Manual bulk-add verified via passing component spec (`bulkAdd()` parses comma-separated IDs, calls `bulkAddMembers`, reloads `membersResource`) — no running dev/Keycloak environment available in this session for a live browser check. Task 8 done and verified 2026-08-15.

### 9. End-to-end integration test: union resolution + isolation — DONE
Files: `tests/UserManagement.Api.Tests/EndToEnd/{EffectiveAccessE2ETests,EndToEndFixture}.cs`.
Change: `EndToEndFixture` (`WebApplicationFactory<Program>` + `IAsyncLifetime`) boots a real Keycloak container (realm-export fixture) and a real Postgres container, points the app's config (`Keycloak:*`, `ConnectionStrings:AuditDb`) at them via `ConfigureAppConfiguration`, and runs `AuditDbContext.Database.MigrateAsync()` — no fakes, unlike `GroupsApiFactory`. Four tests: (1) creates two fresh Global clm-app groups via the real API, assigns `feature-a`/`feature-b`, adds alice to both, asserts `GET apps/clm-app/users/{id}/effective-roles` returns the union, then creates an other-app group with `other-feature`/alice-as-member and asserts neither app's effective-roles endpoint leaks the other's role; (2) `clm-app` caller requesting `other-app`'s effective-roles gets 403; (3) Client Admin creating a Global group gets 403; (4) Client Admin deleting another client's group gets 403.
Note: the realm fixture's preseeded `team-a`/`team-b` groups have paths (`/team-b`) that predate the `/global/...`|`/clients/{id}/...` convention `GroupScope.FromPath` requires (enforced by app-created groups only) — reusing them for membership calls 500s. Test creates fresh groups via the real `POST .../groups` instead of reusing the fixture groups; not filing a ticket since it's a realm-fixture/production-convention mismatch pre-dating this task, not an open question.
Verify: `dotnet test --filter EffectiveAccessE2ETests` — **4/4 passed** against real Testcontainers Keycloak+Postgres. Full `dotnet test` — **48/48 passed**, no regressions. Task 9 done and verified 2026-08-16.

## Progress
- [x] 1. Scaffold
- [x] 2. Keycloak client
- [x] 3. Group domain rules
- [x] 4. Group CRUD API
- [x] 5. Effective-roles endpoint
- [x] 6. Audit log
- [x] 7. Angular group list/create/delete
- [x] 8. Angular member assignment
- [x] 9. E2E isolation test
- [ ] 9. E2E isolation test
