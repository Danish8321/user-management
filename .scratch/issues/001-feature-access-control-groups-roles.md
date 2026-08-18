---
id: 001
title: Feature-Level Access Control via Keycloak Groups + Custom Roles
labels: [ready-for-agent]
status: closed
---

# Feature-Level Access Control via Keycloak Groups + Custom Roles

## Context

This "user-management" app is a central admin/backend consumed by other applications (e.g. CLM, built in Angular) — it is not a standalone app with its own end users only. Keycloak is the IdP/SSO for all consuming apps. Today, access is 3 fixed roles (Operation Admin, Client Admin, Client). There's no way to grant/restrict specific feature modules within a consuming app to specific users/clients. This spec covers the first slice: feature-level toggling per consuming app, built on Keycloak's native groups and client-roles, managed through this app's admin UI, and consumed by apps like CLM via both token claims and a live API.

## Problem Statement

Fixed roles are too coarse and app-agnostic. Each consuming app (CLM, and future apps) has its own set of feature modules, but there's no mechanism for Operation Admin / Client Admin to control which of *that app's* features a given client's users can see — every user in a role sees the same fixed capability set, and there's no per-app dimension at all.

## Solution

Model feature access using **Keycloak client-roles**: each consuming app is a Keycloak client, and each toggleable feature in that app is represented as a client-role on that client. Operation Admin and Client Admin manage two parallel assignment mechanisms through this app's admin UI (both calling the Keycloak Admin API under the hood):
- **Groups** — reusable feature bundles (scoped Global or Client), assigned to many users at once.
- **Custom roles** — sub-roles beneath a user's fixed base role (Operation Admin / Client Admin / Client), assigned individually, that can carry both this admin app's own permissions (e.g. "can manage groups") and/or consuming-app feature client-roles.

Both groups and custom roles are strictly single-app scoped — neither may span more than one consuming app. A user's effective feature set for a given app is the union of that app's client-roles granted via **all** groups the user belongs to **and all** custom roles the user holds. Keycloak issues this as part of the user's token (via a protocol mapper putting client-roles into claims) so consuming apps like CLM can read it directly from the token; CLM (or this app) can also call a live API for real-time/refreshed state when needed.

## User Stories

1. As an Operation Admin, I want to register a consuming app's feature catalog as Keycloak client-roles, so that features are toggleable per app without code changes to that app.
2. As an Operation Admin, I want to create a Global Keycloak group, so that I can offer a reusable feature bundle across all clients for a given app.
3. As an Operation Admin, I want to create a Client-scoped Keycloak group, so that I can tailor a feature bundle for one client only.
4. As an Operation Admin, I want each group to be tied to exactly one consuming app, so that a group's feature configuration can never leak into or be queried by another app.
5. As an Operation Admin, I want to add any user to any group, so that I can grant access across the org.
6. As an Operation Admin, I want to view which client-roles (features) a group grants, per app, so that I can audit what the group exposes.
7. As an Operation Admin, I want to view which groups a given user belongs to and their resulting effective client-roles per app, so that I can audit their access.
8. As a Client Admin, I want to create groups scoped to my own client, so that I can tailor access without involving Operation Admin.
9. As a Client Admin, I want to assign my client's users to groups belonging to my client (or Global groups), so that I can manage day-to-day access.
10. As a Client Admin, I want to be blocked from creating Global groups or touching another client's groups/users, so that scoping is enforced server-side, not just by convention.
11. As CLM (consuming app), I want the logged-in user's Keycloak token to already contain their effective client-roles for CLM, so that I can gate UI/routes without an extra call on every page load.
12. As CLM (consuming app), I want to call a live API to re-fetch a user's effective client-roles for CLM, so that I can pick up access changes without forcing the user to re-login.
13. As an Operation Admin, I want new users to start in zero groups, so that access is opt-in per app, not opt-out.
14. As an Operation Admin, I want to remove a user from a group, so that I can revoke access without deleting the group.
15. As an Operation Admin, I want to delete a group, so that I can retire a bundle; members keep only what their remaining groups grant.
16. As an Operation Admin, I want to edit a group's assigned client-roles, so that all members' effective access updates immediately (reflected on next token refresh / live API call).
17. As an Operation Admin, I want to bulk-add multiple users to a group, so that onboarding a client's team is fast.
18. As an Operation Admin, I want an audit trail of group and membership changes (actor, target, timestamp), so that access changes are traceable.
19. As a Client Admin, I want the same audit trail filtered to my own client, so that I can review changes I or my users were involved in.
20. As a developer integrating a new consuming app, I want a documented pattern for registering it as a Keycloak client and defining its feature client-roles, so that onboarding a new app is repeatable.
21. As an Operation Admin, I want to define a new custom role (a named bundle of this admin app's own permissions and/or one consuming app's feature client-roles) org-wide, so that I can grant a repeatable fine-grained capability set beneath a user's base role.
22. As a Client Admin, I want to define custom roles scoped to my own client, so that I can grant fine-grained capabilities to my client's users without Operation Admin involvement.
23. As an Operation Admin, I want to assign a custom role to a specific user, so that they get extra capabilities individually rather than through group membership.
24. As an Operation Admin, I want a user's effective feature set for an app to combine both their group memberships and their custom roles, so that either mechanism can be used interchangeably without conflict.
25. As a Client Admin, I want to be blocked from creating org-wide custom roles or assigning custom roles to users outside my client, so that scoping is enforced the same way it is for groups.
26. As an Operation Admin, I want to view a user's full effective access (groups + custom roles, per app) in one place, so that audits don't require checking two separate screens.

## Implementation Decisions

- **Consuming app = Keycloak client**: each app (CLM, future apps) is registered as an existing/separate Keycloak client. CLM is already registered — this slice does not set up new client registration, only builds on top of it.
- **Feature = Keycloak client-role**: a toggleable feature in a consuming app maps 1:1 to a client-role on that app's Keycloak client. The feature "catalog" for an app is simply the list of that client's roles — developer-maintained (created when the app defines a new feature), not admin-editable in this slice.
- **Group = Keycloak group**: this app's admin UI creates/edits/deletes Keycloak groups via the Keycloak Admin REST API (no separate app-owned group table). Group naming/attributes convey scope:
  - **Global** group: usable across all clients, creatable only by Operation Admin.
  - **Client-scoped** group: tied to one client/tenant, creatable by Operation Admin or Client Admin (only for their own client).
  - Scope is enforced via a Keycloak group attribute or naming/path convention (e.g. group path `/clients/{clientId}/{groupName}` vs `/global/{groupName}`) checked server-side on every admin action.
- **Group → client-role mapping, strictly single-app**: a group is scoped to exactly one consuming app (one Keycloak client) — its client-role mappings all belong to that app. No group may span multiple apps. This is a hard isolation boundary: an app's configuration/feature data must never be visible to, or queryable by, another consuming app.
- **User → group membership**: standard Keycloak group membership (many-to-many). No per-user role override in this slice — group membership is the only lever, matching the earlier decision to keep this simple.
- **Custom role = Keycloak composite role**: a named role (realm role, or client-role on this admin app's own Keycloak client) composed of (a) this admin app's own permission client-roles (e.g. `manage-groups`, `view-audit-log`) and/or (b) one consuming app's feature client-roles. Like groups, a custom role is strictly single-app scoped for its feature grants — it may combine this-app permissions with at most one consuming app's client-roles, never two consuming apps' roles together.
  - Creatable org-wide by Operation Admin, or Client-scoped by Client Admin (same Global/Client-scope convention as groups).
  - Assigned directly to individual users (Keycloak user role mapping), as a sub-role beneath their fixed base role (Operation Admin/Client Admin/Client) — a user keeps exactly one base role plus zero or more custom roles.
- **Effective feature set** for a user, per app = union of that app's client-roles across all Keycloak groups the user belongs to **plus** all custom roles the user holds that carry that app's client-roles (Keycloak computes effective role mappings from both group membership and direct/composite role assignment).
- **Role interaction**: the existing 3 base roles (Operation Admin/Client Admin/Client) remain the outer boundary — every user has exactly one. Custom roles are additive sub-roles beneath that boundary, covering both this admin app's own permissions and consuming-app feature grants; they never let a user escalate past their base role's own admin-capability ceiling (e.g. a custom role cannot grant a Client-role user Operation-Admin-level admin-app permissions).
- **Token delivery**: a Keycloak protocol mapper on each consuming app's client adds that client's effective client-roles into the issued token's claims (standard Keycloak "user client role" mapper), so CLM reads access directly from its own token — no extra call needed for the common case.
- **Live API delivery, isolated per calling app**: this app exposes a read endpoint (e.g. `GET /apps/{appClientId}/users/{userId}/effective-roles`) backed by the Keycloak Admin API, for consuming apps to re-check access without forcing token refresh/re-login. The caller's own identity (its Keycloak client credentials / token audience) must match the `{appClientId}` being queried — a request from CLM's service account can only ever resolve to CLM's own client-roles; requesting another app's `appClientId` is rejected. No response ever mixes or exposes another app's feature/group configuration.
- **Admin scoping enforcement**: server-side checks in this app's backend before any Keycloak Admin API call — Client Admin requests are rejected if targeting a Global group/custom role, another client's group/custom role, or a user outside their client. Applies identically to groups and custom roles.
- **New users**: created with zero group memberships and zero custom roles by default (only their base role).
- **Combined effective-access view**: the effective-roles read endpoint and admin "view user access" screen resolve and display both group-derived and custom-role-derived client-roles together per app, so audits (stories 7, 26) don't require checking two places.
- **Audit trail**: this app logs group and custom-role create/update/delete, membership/assignment add/remove (actor, target, timestamp, before/after client-role diff) in its own append-only store (Keycloak's own audit logging is not assumed sufficient for app-level reporting). Operation Admin sees all; Client Admin sees only events scoped to their client.
- **Bulk assignment**: single admin action to add multiple users to one group, translating to multiple Keycloak Admin API group-membership calls (or batched if Keycloak's API supports it). Custom roles are assigned individually (no bulk story in this slice, since they're meant for per-user fine-graining).

## Testing Decisions

- Good tests assert *effective access outcomes*, not internal Keycloak call sequences: given group memberships and custom-role assignments, verify a token/API response contains the expected client-roles for the app, and that scoping rules reject out-of-bounds admin actions.
- Backend: integration tests against a real or containerized Keycloak instance (e.g. Testcontainers) covering: union resolution across groups AND custom roles within a single app, zero-group/zero-role default, Global vs Client-scoped visibility for both groups and custom roles, Client Admin scope boundary rejection (cross-client creation/assignment attempts for either mechanism), base-role escalation rejection (custom role can't grant admin-app permissions above the user's base role), the effective-roles read endpoint's response shape, and cross-app isolation (a caller authenticated as App A requesting App B's `appClientId` must be rejected, and must never receive App B data).
- Token claim tests: verify the protocol mapper configuration produces the expected client-role claims for a sample user/group setup (integration-level, against real Keycloak realm export/import if feasible).
- Admin UI (Angular): tests for group and custom-role CRUD flows, scoping-based UI restrictions (Client Admin can't see/create Global group or Global custom role option), bulk-assign flow (groups only), and the combined effective-access view.
- Audit log: test each mutating action produces exactly one log entry with correct actor/target/diff.
- No prior art in-repo (greenfield, repo currently empty) — this establishes the pattern for future Keycloak-integration and authorization tests.

## Out of Scope

- Registering new consuming apps as Keycloak clients (CLM is already registered; onboarding process is documented but not built here).
- Action-level (CRUD) permissions within a feature — this slice is feature-level (client-role) toggle only.
- Per-user overrides that bypass groups/custom roles entirely (e.g. a one-off feature flag not backed by either mechanism).
- Admin-editable feature catalog (creating new client-roles via this app's UI) — client-roles are developer-maintained per consuming app.
- Replacing the 3 fixed base roles — they remain the outer tier; custom roles are additive sub-roles, not a replacement.
- Conflict resolution beyond simple union of client-roles (groups + custom roles combined).
- Group/role templates/cloning, hierarchies/nesting beyond Keycloak's native group tree.
- Self-service (Client-role users managing their own groups or custom roles).
- Multi-app groups or multi-app custom roles (spanning more than one consuming app) — explicitly rejected; strict single-app isolation is a hard requirement, not a stretch goal.
- Bulk assignment for custom roles (only groups get bulk-assign in this slice).

## Resolution

Delivered across plans 001, 004, 006, 007, 008 (see `.scratch/issues/{001,004,006,007,008}-plan.md`).
All 26 stories covered; open questions resolved as tickets 002 (resolved), 003 (documented
decision, no code change), 005 (closed — endpoint built in plan-008), 006 (resolved — base-role
source decision). Closed 2026-08-18.

## Further Notes

- Repo is currently empty — greenfield build. Backend: .NET/C# per decision; Frontend: Angular (matches this app and CLM). Will follow `vertical-slice` and `schema-change` conventions once implementation starts (note: this app's own audit-log store is the only new persistent schema — group/role/membership data itself lives in Keycloak, not a new DB schema).
- Since access data lives in Keycloak, this app's backend is largely a scoped wrapper/admin-UI-backend over the Keycloak Admin REST API plus the audit log — confirm Keycloak Admin API credentials/service-account setup as an early implementation task.
- Token claim staleness: a user's token won't reflect a group change until next token refresh/login. The live API path (story 12) exists specifically to cover cases where CLM needs up-to-date access sooner than that.
- Isolation is a hard security boundary, not just a UX default: enforce it server-side on every read/write path (group creation, effective-roles endpoint, token claim mapper scope) — a bug here would leak one client app's configuration to another.
