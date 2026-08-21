#!/usr/bin/env bash
#
# Reference script for docs/onboarding-a-consuming-app.md.
# Copy, adapt the variables below, and run — or read it alongside the doc as
# a worked example. Steps 1-3 are one-time Keycloak configuration; step 4 is
# a sample of the day-to-day access grants this admin app itself exposes.
#
# If you change the pattern here, change it in the doc too (and vice versa),
# or the two stop agreeing with each other.
#
# Checklist from the doc (docs/onboarding-a-consuming-app.md, "Checklist for
# a new app") — each item is marked at the point this script satisfies it:
#   [ ] Client registered, fullScopeAllowed: false      -> step 1
#   [ ] One client-role per feature                     -> step 2
#   [ ] Client-role protocol mapper naming its own client -> step 3
#   [ ] Verified the token carries the app's roles and nothing from another -> manual, see doc step 5
#   [ ] App reads resource_access.{clientId}.roles, live endpoint for urgent changes -> app-side, not this script
#
# Requires: kcadm.sh on PATH (or set KCADM to its full path), curl for step 4.
#
# Usage:
#   KEYCLOAK_URL=http://localhost:8080 \
#   REALM=myrealm \
#   KC_ADMIN_USER=admin KC_ADMIN_PASS=admin \
#   CLIENT_ID=clm-app CLIENT_SECRET=clm-secret \
#   FEATURES="feature-a,feature-b" \
#   ./onboard-app.sh
#
# Steps 1-3 need only KEYCLOAK_URL/REALM/admin creds/CLIENT_ID/CLIENT_SECRET/FEATURES.
# Step 4 additionally needs ADMIN_APP_URL and an admin-app bearer token
# (ADMIN_APP_TOKEN) and is skipped unless both are set.

set -euo pipefail

usage() {
  cat <<'EOF'
Required env vars:
  KEYCLOAK_URL     e.g. http://localhost:8080
  REALM            realm to register the client in
  CLIENT_ID        clientId this app will use as {appClientId} everywhere
  CLIENT_SECRET    client secret for the confidential client
  FEATURES         comma or space separated feature names, e.g. "feature-a,feature-b"

Auth (either works):
  KC_ADMIN_USER / KC_ADMIN_PASS   run kcadm.sh config credentials with these
  ...or pre-authenticate kcadm.sh yourself and leave these unset

Optional (step 4, grant sample access via this admin app's own API):
  ADMIN_APP_URL    base URL of this admin app, e.g. http://localhost:5000
  ADMIN_APP_TOKEN  bearer token for calling it

Override:
  KCADM            path to kcadm.sh (default: kcadm.sh on PATH)
EOF
  exit 1
}

: "${KEYCLOAK_URL:?KEYCLOAK_URL is required}" 2>/dev/null || usage
: "${REALM:?REALM is required}" 2>/dev/null || usage
: "${CLIENT_ID:?CLIENT_ID is required}" 2>/dev/null || usage
: "${CLIENT_SECRET:?CLIENT_SECRET is required}" 2>/dev/null || usage
: "${FEATURES:?FEATURES is required}" 2>/dev/null || usage

KCADM="${KCADM:-kcadm.sh}"

if [[ -n "${KC_ADMIN_USER:-}" && -n "${KC_ADMIN_PASS:-}" ]]; then
  "$KCADM" config credentials \
    --server "$KEYCLOAK_URL" \
    --realm master \
    --user "$KC_ADMIN_USER" \
    --password "$KC_ADMIN_PASS"
fi

echo "== Step 1: register the client (fullScopeAllowed: false — required, not optional) =="
CLIENT_UUID=$("$KCADM" create clients -r "$REALM" -s clientId="$CLIENT_ID" \
  -s enabled=true \
  -s publicClient=false \
  -s clientAuthenticatorType=client-secret \
  -s secret="$CLIENT_SECRET" \
  -s fullScopeAllowed=false \
  -i)
echo "client-uuid: $CLIENT_UUID"

echo "== Step 2: define the feature catalog as client-roles =="
IFS=',' read -ra FEATURE_LIST <<< "${FEATURES//,/,}"
FEATURE_LIST=(${FEATURES//,/ })
for feature in "${FEATURE_LIST[@]}"; do
  [[ -z "$feature" ]] && continue
  echo "  + role: $feature"
  "$KCADM" create clients/"$CLIENT_UUID"/roles -r "$REALM" -s name="$feature"
done

echo "== Step 3: add the client-role protocol mapper =="
# This config block must match docs/onboarding-a-consuming-app.md step 3 verbatim.
"$KCADM" create clients/"$CLIENT_UUID"/protocol-mappers/models -r "$REALM" -f - <<EOF
{
  "name": "${CLIENT_ID} client roles",
  "protocol": "openid-connect",
  "protocolMapper": "oidc-usermodel-client-role-mapper",
  "consentRequired": false,
  "config": {
    "usermodel.clientRoleMapping.clientId": "${CLIENT_ID}",
    "claim.name": "resource_access.\${client_id}.roles",
    "jsonType.label": "String",
    "multivalued": "true",
    "access.token.claim": "true",
    "id.token.claim": "false",
    "userinfo.token.claim": "false"
  }
}
EOF

echo "Keycloak setup done for client '$CLIENT_ID'."

if [[ -n "${ADMIN_APP_URL:-}" && -n "${ADMIN_APP_TOKEN:-}" ]]; then
  echo "== Step 4 (sample): grant access via this admin app's own API =="

  echo "  -> create a group bundling all features"
  GROUP_RESPONSE=$(curl -sf -X POST "${ADMIN_APP_URL}/apps/${CLIENT_ID}/groups" \
    -H "Authorization: Bearer ${ADMIN_APP_TOKEN}" \
    -H "Content-Type: application/json" \
    -d "{\"name\": \"${CLIENT_ID}-all-features\"}")
  echo "     $GROUP_RESPONSE"
  GROUP_ID=$(echo "$GROUP_RESPONSE" | sed -n 's/.*"id"\s*:\s*"\([^"]*\)".*/\1/p')

  if [[ -n "$GROUP_ID" ]]; then
    echo "  -> assign the feature catalog to the group"
    FEATURES_JSON=$(printf '"%s",' "${FEATURE_LIST[@]}")
    FEATURES_JSON="[${FEATURES_JSON%,}]"
    curl -sf -X PUT "${ADMIN_APP_URL}/apps/${CLIENT_ID}/groups/${GROUP_ID}/features" \
      -H "Authorization: Bearer ${ADMIN_APP_TOKEN}" \
      -H "Content-Type: application/json" \
      -d "{\"features\": ${FEATURES_JSON}}"
  fi

  echo "  -> create a sample custom role (per-user fine-graining)"
  ROLE_RESPONSE=$(curl -sf -X POST "${ADMIN_APP_URL}/custom-roles" \
    -H "Authorization: Bearer ${ADMIN_APP_TOKEN}" \
    -H "Content-Type: application/json" \
    -d "{\"name\": \"${CLIENT_ID}-sample-role\"}")
  echo "     $ROLE_RESPONSE"
  ROLE_ID=$(echo "$ROLE_RESPONSE" | sed -n 's/.*"id"\s*:\s*"\([^"]*\)".*/\1/p')

  if [[ -n "$ROLE_ID" ]]; then
    echo "  -> assign the feature catalog to the custom role"
    FEATURES_JSON=$(printf '"%s",' "${FEATURE_LIST[@]}")
    FEATURES_JSON="[${FEATURES_JSON%,}]"
    curl -sf -X PUT "${ADMIN_APP_URL}/custom-roles/${ROLE_ID}/apps/${CLIENT_ID}/features" \
      -H "Authorization: Bearer ${ADMIN_APP_TOKEN}" \
      -H "Content-Type: application/json" \
      -d "{\"features\": ${FEATURES_JSON}}"
  fi

  echo "Sample group and custom role created for '$CLIENT_ID'."
else
  echo "== Step 4 skipped (set ADMIN_APP_URL and ADMIN_APP_TOKEN to run the sample grant) =="
fi

echo
echo "Remaining checklist items (manual, not scripted):"
echo "  - Log in as a user in the client's realm and verify the token's"
echo "    resource_access.${CLIENT_ID}.roles carries exactly this app's features"
echo "    and nothing from another app (doc step 5)."
echo "  - Wire the app to read resource_access.${CLIENT_ID}.roles from the token,"
echo "    falling back to GET /apps/${CLIENT_ID}/users/{userId}/effective-roles"
echo "    for changes that can't wait on a token refresh."
