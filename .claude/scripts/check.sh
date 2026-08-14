#!/usr/bin/env bash
# Full verification gate: build + backend tests + (client lint/test if present).
set -euo pipefail
cd "$(dirname "$0")/../.."

echo "==> dotnet build"
dotnet build UserManagement.slnx -c Debug

echo "==> dotnet test"
dotnet test UserManagement.slnx -c Debug --no-build

if [ -d client ]; then
  echo "==> client lint + test"
  (cd client && npm ci && npm run lint && npm test -- --watch=false --browsers=ChromeHeadless)
else
  echo "==> client/ not scaffolded yet, skipping"
fi

echo "OK"
