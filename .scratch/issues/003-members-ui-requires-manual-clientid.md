# 003 — Members UI requires manual clientId entry

Status: resolved (documented decision, no code change needed)

## Context

Task 8 (Angular member assignment UI) needs clientId per user to call
add/remove/bulk-add membership endpoints (`GroupService.EnsureCanManageMembership`
checks `targetUserClientId` against `actingClientId` for ClientAdmin).

`GET /apps/{appClientId}/groups/{groupId}/members` returns
`GroupMemberResponse(UserId, Username)` — no clientId field.

## Decision

`GroupMembersComponent` requires the operator to type the target user's
clientId explicitly for add/remove/bulk-add, rather than reading it back
from the members list (it isn't there).

## Why not extend the endpoint

Out of scope for this slice — would require joining Keycloak group-membership
lookups with per-user client attribute lookups (N+1 or a new bulk endpoint),
no plan task covers it. Filed here instead of silently guessing.

## Follow-up (optional, future slice)

If the manual-entry UX proves error-prone, extend `GroupMemberResponse` with
`ClientId` and thread it through `KeycloakAdminClient`/`GroupService`.
