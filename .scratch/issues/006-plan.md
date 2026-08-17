---
issue: 001-feature-access-control-groups-roles
scope: Audit trail read slice (stories 18, 19) — follow-up to 001-plan.md (Groups) and 004-plan.md (Custom roles)
status: done
---

# Plan: Audit trail read slice

Third slice. Every mutating action in the Groups and Custom-roles slices already writes an `AuditEvent` (actor, target, action, before/after JSON diff, timestamp, clientId) via `EfAuditLogger` into Postgres — but nothing can read it back. There is no query API, no UI, and no Client-Admin scoping on reads. Stories 18 (Operation Admin sees all) and 19 (Client Admin sees only their own client's events) are unbuilt.

This slice adds the read path end to end: domain scoping rule → query abstraction → API → generated client types → Angular UI → tests at every tier.

## Tasks

### 1. Audit read scoping rule (domain) — DONE
Files: `src/UserManagement.Domain/Audit/{AuditQuery,AuditReadService,AuditAccessDeniedException}.cs`, `tests/UserManagement.Api.Tests/Audit/AuditReadServiceTests.cs`.
Change: `AuditQuery` value object (optional `ClientId` filter, optional `Action`/`Target` filters, paging). `AuditReadService.ScopeToActor(BaseRole actingRole, string? actingClientId, AuditQuery requested)` returns the query the caller is actually allowed to run: Operation Admin gets it unchanged (may filter by any client or none); Client Admin gets `ClientId` forced to their own regardless of what they asked for (not a 403 — narrowing, matching story 19's "same trail filtered to my own client"); a `Client` base-role user is rejected outright (`AuditAccessDeniedException`), since no story grants them audit reads.
Verify: `dotnet test --filter AuditReadServiceTests` — **6/6 passed**. Full `dotnet test` — **87/87 passed**, no regression. Task 1 done and verified 2026-08-17.

### 2. Audit query persistence (infrastructure) — DONE
Files: `src/UserManagement.Domain/Audit/IAuditReader.cs`, `src/UserManagement.Infrastructure/Audit/EfAuditReader.cs`, `tests/UserManagement.Api.Tests/Audit/EfAuditReaderTests.cs`.
Change: `IAuditReader.QueryAsync(AuditQuery, ct)` returning newest-first page of `AuditEvent`. `EfAuditReader` translates the query to EF (`Where` on ClientId/Action/Target when set, `OrderByDescending(Timestamp)`, `Skip`/`Take`). Reader is separate from `IAuditLogger` (append-only writer) rather than widening it — the two have different consumers and the writer's single-method surface is deliberate.
Null filters are skipped rather than compared against null, so an unfiltered read still returns client-less events.
Verify: `dotnet test --filter EfAuditReaderTests` against real Postgres (Testcontainers) — **7/7 passed**. Full `dotnet test` — **94/94 passed**, no regression. Task 2 done and verified 2026-08-17.

### 3. Audit read API — DONE
Files: `src/UserManagement.Api/Controllers/AuditController.cs`, `src/UserManagement.Api/Dtos/AuditDtos.cs`, `tests/UserManagement.Api.Tests/Controllers/AuditControllerTests.cs`.
Change: `GET /audit?clientId=&action=&target=&skip=&take=` — runs the caller's requested query through `AuditReadService.ScopeToActor` first, then `IAuditReader`. Returns `AuditEventResponse` (never the raw entity). Client Admin's response is silently narrowed to their own client; a `Client`-role caller gets 403. Registers `IAuditReader` in `Program.cs` DI.
`take` is clamped to 1..200 so no caller can drain the whole trail in one request.
Verify: `dotnet test --filter AuditControllerTests` — **8/8 passed**, including the Client-Admin-narrowed-not-403 case (asserted on the query the reader was actually handed). Full `dotnet test` — **102/102 passed**, no regression. Task 3 done and verified 2026-08-17.

### 4. Angular: audit log UI — DONE
Files: `client/src/app/features/audit/{audit-log.component,audit-log.component.spec}.ts` (+html/scss), `client/src/app/features/audit/audit.service.ts`, `client/src/app/api-types.ts` (regenerate), `client/src/app/app.routes.ts` (lazy `audit` route).
Change: `httpResource()` list with filter inputs (client, action), newest-first table, paging. Angular 22 best practices from the start (signals, `input()`/`computed()`, Signal Forms for filters, `@Service()`, native control flow, labelled inputs). Regenerate client types from the task-3 contract in the same commit (seam discipline).
No `audit.service.ts` was written after all: every audit endpoint is a read, reads go through `httpResource()` at the call site, and a service would only have forwarded the same URL. Applied filters are held in a signal separate from the form model so typing doesn't refetch per keystroke, and changing filters resets paging to the first page.
Verify: `.claude/scripts/check.sh` — **OK**: `ng lint` "All files pass linting", `ng test` **27/27 passed** (5 new), backend `dotnet test` **102/102 passed**. Types regenerated from the live task-3 contract in the same commit. Task 4 done and verified 2026-08-17.

### 5. End-to-end integration test — DONE
Files: `tests/UserManagement.Api.Tests/EndToEnd/AuditTrailE2ETests.cs` (reuses `EndToEndFixture`).
Change: full-stack against real Keycloak + Postgres: perform real mutations through the API (create group, create custom role, assign role), then read `/audit` back and assert one event per action with correct actor/target/action; assert a Client Admin's read is narrowed to their own client's events only.
Nothing in the test writes audit rows directly — if a controller stops logging, the test fails, which is the point. Unlike task 8 of plan-004, this one found no production bug: the read path was already exercised end to end by the task-3 controller tests, and only the logging-side wiring was new to it.
Verify: `dotnet test --filter AuditTrailE2ETests` — **5/5 passed** against real Keycloak + Postgres. `.claude/scripts/check.sh` — **OK**: `dotnet test` **107/107 passed**, `ng lint` clean, `ng test` **27/27 passed**. Task 5 done and verified 2026-08-17.

## Progress
- [x] 1. Audit read scoping rule (domain)
- [x] 2. Audit query persistence (infrastructure)
- [x] 3. Audit read API
- [x] 4. Angular audit log UI
- [x] 5. E2E: audit trail through real mutations
