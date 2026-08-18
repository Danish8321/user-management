#!/usr/bin/env bash
# Schema changes go through this script only, per the schema-change skill.
# Usage: schema.sh new <MigrationName> | schema.sh apply | schema.sh verify | schema.sh list
set -euo pipefail
cd "$(dirname "$0")/../.."

export AUDIT_DB_CONNECTION="${AUDIT_DB_CONNECTION:-Host=localhost;Port=5433;Database=user_management_audit;Username=postgres;Password=postgres}"

CTX_ARGS="--project api/src/UserManagement.Infrastructure --startup-project api/src/UserManagement.Infrastructure --context AuditDbContext"

case "${1:-}" in
  new)
    [ -n "${2:-}" ] || { echo "Usage: schema.sh new <MigrationName>" >&2; exit 1; }
    dotnet dotnet-ef migrations add "$2" $CTX_ARGS --output-dir Audit/Migrations
    ;;
  apply)
    dotnet dotnet-ef database update $CTX_ARGS
    ;;
  verify|list)
    dotnet dotnet-ef migrations list $CTX_ARGS
    ;;
  *)
    echo "Usage: schema.sh {new <name>|apply|verify|list}" >&2
    exit 1
    ;;
esac
