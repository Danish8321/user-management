#!/usr/bin/env bash
# Full verification gate: build + backend tests + (client lint/test if present).
set -euo pipefail
cd "$(dirname "$0")/../.."

echo "==> dotnet build"
dotnet build api/UserManagement.slnx -c Debug

echo "==> dotnet test"
dotnet test api/UserManagement.slnx -c Debug --no-build

if [ -d client ]; then
  echo "==> client lint + test"
  (cd client && npm ci && npm run lint && npm test)
else
  echo "==> client/ not scaffolded yet, skipping"
fi

echo "OK"
