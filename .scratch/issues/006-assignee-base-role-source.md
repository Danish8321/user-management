---
id: 006
title: Where does the assignee's base role come from when enforcing the escalation guard?
labels: [query, resolved-by-decision]
status: resolved
---

# 006 — Source of the assignee's base role

## Context

`CustomRoleService.EnsureNoBaseRoleEscalation(grantedAdminPermissions, allowedForAssigneeBaseRole)`
has existed since plan-004 task 1 but has never had an HTTP path (ticket 005). Giving it one
needs an answer to: *whose* base role, read from where?

The stub `ActingUserMiddleware` supplies the **caller's** base role from `X-Role`. The guard is
about the **assignee's** ceiling, and `AssignRoleToUserRequest(UserId, ClientId)` carries no base
role. Three candidates:

1. Derive it from the custom role's own scope (Global vs Client) at definition time.
2. Add a base-role field to the assignment request.
3. Read the assignee's base role from Keycloak at assignment time.

## Decision: read it from Keycloak (option 3)

Option 1 conflates two different axes — scope answers "whose users may hold this role", not "what
is that user permitted to hold". A Global custom role can be assigned to a Client-base-role user,
so scope is not a ceiling.

Option 2 is unsafe for the same reason `CustomRoleScope` is read from Keycloak rather than trusted
from the caller (plan-004 task 3): a caller-supplied ceiling is a forgeable ceiling. The whole
point of the guard is to constrain the caller.

So the assignee's base role is read from their Keycloak realm-role membership at assignment time,
the same way scope is read from the role's attributes. **A user with none of the three base realm
roles is treated as `Client`** — the lowest ceiling — so a misconfigured or half-provisioned user
fails closed rather than inheriting admin permissions.

This requires the three base roles to exist as realm roles in Keycloak. They are the spec's
existing fixed roles, so this records rather than invents them.

## Consequence

`IKeycloakAdminClient` gains a base-role read, and the enforcement point is
**both** mutation paths, because either one alone leaves a hole:

- `POST /custom-roles/{roleId}/assignments` — the role's current admin-app permissions vs the
  assignee's ceiling.
- `PUT /custom-roles/{roleId}/apps/{adminAppClientId}/features` — the *new* permission set vs the
  ceiling of every user who already holds the role. Without this, an admin could assign a harmless
  role to a Client user and then widen the role afterwards, escalating them without a second
  assignment.

`IKeycloakAdminClient` therefore gains two reads: a user's base role, and a role's current holders.
See [[005-admin-app-permissions-endpoint-deferred]].
