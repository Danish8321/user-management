---
id: 002
title: Missing GET group-members endpoint, needed for task 8 (Angular member-assign UI)
labels: [query, resolved-by-precedent]
status: resolved
---

# Query: no read endpoint for group membership

## Context

Plan task 8 (`.scratch/issues/001-plan.md`) is the Angular group-member-assign UI. Its own
verify step says "confirm membership list updates" — but no endpoint returns a group's
current members. `IKeycloakAdminClient` only has `AddUserToGroupAsync` /
`RemoveUserFromGroupAsync`, no `GetGroupMembersAsync`. `GroupsController` only has
`POST .../members`, `DELETE .../members/{userId}`, `POST .../members:bulk` — no `GET`.

## Precedent

Task 7 hit the same shape of gap (missing `GET /apps/{appClientId}/groups` list endpoint)
and added it in the same task rather than blocking, documented inline in the plan.

## Resolution

Following that precedent: adding `GetGroupMembersAsync` to `IKeycloakAdminClient` +
`GET /apps/{appClientId}/groups/{groupId}/members` to `GroupsController` as part of task 8,
test-first. Flagging here per this session's "raise queries as tickets" instruction rather
than silently deciding — no user objection needed to proceed, matches an already-established
in-repo pattern.
