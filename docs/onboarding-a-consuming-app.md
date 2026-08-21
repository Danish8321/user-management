# Onboarding a consuming app

How to register a new application (like CLM) so this admin app can manage its feature-level access, and so the app can read that access from its users' tokens. Issue 001, story 20.

Every configuration value below is the one the test realm actually uses — see `tests/UserManagement.Api.Tests/Keycloak/realm-export.json`, which `TokenClaimsTests` runs against a real Keycloak container. If you change the pattern here, change it there too, or the document stops being true.

## The model in one paragraph

A consuming app is a **Keycloak client**. Each toggleable feature in that app is a **client-role** on that client. Access is granted by putting users in **groups** or giving them **custom roles**, both managed through this admin app's API; Keycloak resolves a user's effective client-roles from both. The app reads the result either from the **token claim** (`resource_access.{clientId}.roles`, no network call) or from this app's **live endpoint** (`GET /apps/{appClientId}/users/{userId}/effective-roles`, current as of right now).

This admin app never creates Keycloak clients. Steps 1–3 are one-time Keycloak configuration, done by whoever administers the realm; everything after that is day-to-day work through this app.

`docs/scripts/onboard-app.sh` is a runnable reference implementing steps 1–4 with `kcadm.sh` — copy and adapt it instead of hand-translating this doc into commands.

## 1. Register the app as a Keycloak client

Create a confidential client whose `clientId` is the name this app will use as `{appClientId}` everywhere:

```json
{
  "clientId": "clm-app",
  "enabled": true,
  "publicClient": false,
  "clientAuthenticatorType": "client-secret",
  "secret": "clm-secret",
  "fullScopeAllowed": false
}
```

`fullScopeAllowed: false` is **required, not optional** — see step 3.

## 2. Define the feature catalog as client-roles

One client-role per toggleable feature, on that client:

```json
"roles": {
  "client": {
    "clm-app": [{ "name": "feature-a" }, { "name": "feature-b" }]
  }
}
```

The catalog is developer-maintained: a new feature means a new client-role, added when the app defines it. This admin app does not create or edit client-roles (explicitly out of scope in issue 001) — it only assigns the ones that exist.

## 3. Add the client-role protocol mapper

This is what puts the user's effective roles into the token (story 11):

```json
"protocolMappers": [
  {
    "name": "clm-app client roles",
    "protocol": "openid-connect",
    "protocolMapper": "oidc-usermodel-client-role-mapper",
    "consentRequired": false,
    "config": {
      "usermodel.clientRoleMapping.clientId": "clm-app",
      "claim.name": "resource_access.${client_id}.roles",
      "jsonType.label": "String",
      "multivalued": "true",
      "access.token.claim": "true",
      "id.token.claim": "false",
      "userinfo.token.claim": "false"
    }
  }
]
```

**The isolation rule**: `usermodel.clientRoleMapping.clientId` must name the app's own client, and `fullScopeAllowed` must be `false` on that client. The mapper alone is not enough — with full scope allowed, Keycloak's built-in "roles" client scope adds *every* client's roles the user holds to the token, so App A's token would carry App B's feature roles. That is a cross-app configuration leak, which issue 001 treats as a hard security boundary. `TokenClaimsTests.The_token_never_carries_another_apps_client_roles` is the regression guard.

## 4. Grant access through this admin app

Nothing app-specific to configure here — the same endpoints serve every registered app:

| Goal | Call |
| --- | --- |
| Reusable feature bundle | `POST /apps/{appClientId}/groups`, then `PUT /apps/{appClientId}/groups/{groupId}/features` |
| Put users in the bundle | `POST /apps/{appClientId}/groups/{groupId}/members`, or `POST /apps/{appClientId}/groups/{groupId}/members:bulk` |
| Per-user fine-graining | `POST /custom-roles`, `PUT /custom-roles/{roleId}/apps/{appClientId}/features`, `POST /custom-roles/{roleId}/assignments` |
| Audit one user's access | `GET /apps/{appClientId}/users/{userId}/access` |

A user's effective features are the union of both mechanisms; neither takes precedence.

## 5. Read the access from the app

**From the token** — no network call, and the common case:

```jsonc
// decoded access token
"resource_access": { "clm-app": { "roles": ["feature-a", "feature-b"] } }
```

**From the live endpoint** — when the app needs changes to take effect before the user's next token refresh:

```
GET /apps/clm-app/users/{userId}/effective-roles
```

The caller's `{appClientId}` must be its own; a request for another app's id is rejected and never returns another app's data. Both sources return the same set — `TokenClaimsTests.The_token_claim_agrees_with_the_live_effective_roles_lookup` asserts exactly that.

## Staleness

A token reflects access as of the moment it was issued. A group or custom-role change reaches the user on their next token refresh or login. If the app must react sooner, use the live endpoint for that path — that is the reason it exists (story 12).

## Checklist for a new app

- [ ] Client registered, `fullScopeAllowed: false`
- [ ] One client-role per feature
- [ ] Client-role protocol mapper naming its own client
- [ ] Verified the token carries the app's roles and nothing from another app
- [ ] App reads `resource_access.{clientId}.roles`, with the live endpoint for changes it can't wait on
