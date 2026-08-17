---
id: 005
title: No endpoint to assign this admin app's own permission client-roles to a custom role
labels: [query, deferred]
status: closed
---

# 005 — Admin-app-own-permissions endpoint deferred

## Context

Spec (`001-feature-access-control-groups-roles.md`) story 21/65: a custom role can carry
(a) this admin app's own permission client-roles (e.g. `manage-groups`, `view-audit-log`)
and/or (b) one consuming app's feature client-roles. Plan-004 task 3 built (b) —
`PUT custom-roles/{roleId}/apps/{appClientId}/features` — via the existing
`AssignClientRolesToRoleAsync(roleId, appClientId, roleNames)`.

(a) needs the same mechanism pointed at a fixed `appClientId`: this admin app's own
registered Keycloak client. That client id isn't configured anywhere in the repo today
(`KeycloakOptions` has no such field, and this admin app's own Keycloak client
registration — its permission-catalog client-roles like `manage-groups` — was never set
up as part of any prior task).

## Why deferred, not guessed

Adding a new required config value (`KeycloakOptions.AdminAppClientId` or similar) and
wiring it through every fixture that boots a real Keycloak (`KeycloakContainerFixture`,
`EndToEndFixture`) is a decision with a real registration-process cost (a new Keycloak
client + its permission-catalog roles need to exist in the realm), not something to
default silently.

## Resolution path

When task 5 (combined effective-access view) or the escalation-guard E2E test (task 8)
needs this admin app's own permission client-roles concretely, decide then: register a
`user-management-app` Keycloak client (mirroring `clm-app`/`other-app`) in
`realm-export.json` with a small permission-role catalog, add
`KeycloakOptions.AdminAppClientId`, and reuse `PUT {roleId}/apps/{appClientId}/features`
unchanged (no new endpoint) by passing that fixed id as the route's `appClientId`.

## Resolution (plan-008)

Done exactly as sketched: `user-management-app` client registered (task 2),
`KeycloakOptions.AdminAppClientId` added (task 2), and the existing
`PUT {roleId}/apps/{appClientId}/features` reused unchanged for admin-app permissions
(task 5, `AdminAppPermissionsComponent`) — no new mutation endpoint. Escalation guard wired
into both mutation paths (task 4) and proven end-to-end (task 6,
`CustomRoleAccessE2ETests`, 2026-08-17).
