---
issue: 001-feature-access-control-groups-roles
scope: Token claim delivery + consuming-app onboarding (stories 11, 20) — closes the last unbuilt stories of issue 001
status: done
---

# Plan: Token claims and consuming-app onboarding

Fourth and final slice of issue 001. Everything an admin can configure (groups, custom roles, audit) is built, and consuming apps can read effective access through the live API (story 12). What is missing is the *other* delivery path: story 11 says CLM should find its effective client-roles already in the user's token, so it can gate UI without a call per page load. Today the test realm has `"protocolMappers": []`, so nothing verifies that path at all. Story 20 asks for a repeatable, documented onboarding pattern for a new consuming app.

Both stories are configuration-and-documentation, not app code — the spec's Out of Scope is explicit that this app does not register Keycloak clients. So this slice adds no controller and no UI: it adds the mapper configuration to the realm we own, an integration test that proves the claim actually lands in a real issued token, and the onboarding document that tells a developer how to reproduce it for a new app.

## Tasks

### 1. Protocol mapper in the test realm + token claim test — DONE
Files: `tests/UserManagement.Api.Tests/Keycloak/realm-export.json`, `tests/UserManagement.Api.Tests/Keycloak/TokenClaimsTests.cs`.
Change: add a standard `oidc-usermodel-client-role-mapper` to `clm-app` (and to `other-app`, so cross-app isolation is testable), each emitting only its *own* client's roles into a claim. Enable `directAccessGrantsEnabled` on `clm-app` so a test can obtain a real user token. Test: log `alice` in against `clm-app` via password grant, decode the access token, assert the claim contains `feature-a` (granted through her `/team-a` membership) and that `other-app`'s roles never appear in it.
Only `clm-app` got a mapper — `other-app` deliberately got none, so the isolation test proves the claim is scoped by configuration rather than by luck. `fullScopeAllowed: false` on `clm-app` is what actually keeps another app's roles out: without it Keycloak's default "roles" client scope emits every client's roles the user holds. Two fixture problems surfaced along the way: the password grant needs `directAccessGrantsEnabled`, and it fails with `"Account is not fully set up"` until the user has email/first/last name and empty `requiredActions` (Keycloak's default VERIFY_PROFILE action). `GetUserTokenAsync` now reports Keycloak's error body, since the bare 400 says nothing.
Verify: `dotnet test --filter TokenClaimsTests` — **3/3 passed** against real Keycloak (Testcontainers). `.claude/scripts/check.sh` — **OK**: `dotnet test` **110/110**, `ng lint` clean, `ng test` **27/27**. Tasks 1 and 2 done and verified 2026-08-17.

### 2. Token claim reflects both delivery mechanisms — DONE (same commit as task 1)
Files: `tests/UserManagement.Api.Tests/Keycloak/TokenClaimsTests.cs`.
Change: extend the test to prove the token claim matches what the live API reports — grant a feature through a custom role as well as a group, then assert the token's claim and `GET /apps/clm-app/users/{id}/effective-roles` agree. This is story 24's union guarantee held to the token path, which is the one place it was never checked.
Verify: covered by the same `TokenClaimsTests` run above — the union test asserts the token claim and `GetEffectiveClientRolesAsync` return the identical set (`feature-a` from a group, `feature-b` from a custom role).

### 3. Consuming-app onboarding document — DONE
Files: `docs/onboarding-a-consuming-app.md`.
Change: the story-20 pattern, written from the configuration this slice just proved: register the app as a Keycloak client, define feature client-roles on it, add the client-role protocol mapper, then manage access through this app's group/custom-role endpoints and read it back via token claim or the live `effective-roles` endpoint. Includes the exact mapper config and a worked `clm-app` example, and states the isolation rule (a mapper must emit only its own client's roles).
Every config value in the doc is the one realm-export.json actually uses, and the doc names the two TokenClaimsTests cases that hold it true. Endpoint table checked against the real routes (bulk add is `members:bulk`).
Verify: `.claude/scripts/check.sh` — **OK**: `dotnet test` **110/110**, `ng lint` clean, `ng test` **27/27**. Task 3 done and verified 2026-08-17.

## Progress
- [x] 1. Protocol mapper + token claim test
- [x] 2. Token claim matches the live API
- [x] 3. Onboarding document
