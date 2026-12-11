#!/usr/bin/env bash
# Checks that the tutorial (docs.app/tutorial.md) and the how-to that adds MCP tools to its feature work: generates an app from this folder, applies
# the tutorial's code to it (scripts/apply-tutorial.mjs), adds the EF Core migration, regenerates
# the client's API types from the running API, then builds (warnings are errors) and runs the API
# and client tests, as a reader would.
#
#   scripts/check-tutorial.sh <marten|efcore> <none|identity|saas>   [output folder]
#
# Needs Docker (PostgreSQL for the running API, and for the tests), with ports 5432 and 5133 free.
# The template is installed in a throwaway folder, so the one you have installed is left alone.
set -euo pipefail

usage="usage: scripts/check-tutorial.sh <marten|efcore> <none|identity|saas> [output folder]"
persistence=${1:?$usage}
auth=${2:?$usage}
repo=$(cd "$(dirname "$0")/.." && pwd)
out=${3:-${TMPDIR:-/tmp}/saas-starter-tutorial-$persistence-$auth}
work=$(mktemp -d)
api_pid=
cleanup() {
  [ -n "$api_pid" ] && kill "$api_pid" 2> /dev/null || true
  docker rm -f tutorial-check-postgres > /dev/null 2>&1 || true
  rm -rf "$work"
}
trap cleanup EXIT

dotnet new install "$repo" --debug:custom-hive "$work/hive" > /dev/null
rm -rf "$out"
dotnet new saas-starter -n MyApp -o "$out" --Persistence "$persistence" --Auth "$auth" --IncludeTests true \
  --debug:custom-hive "$work/hive" > /dev/null
echo "Generated $out"

node "$repo/scripts/apply-tutorial.mjs" "$out"
cd "$out"

if [ "$persistence" = efcore ]; then
  dotnet restore MyApp.slnx > /dev/null
  if ! dotnet ef --version > /dev/null 2>&1; then
    dotnet tool install dotnet-ef --tool-path "$work/tools" > /dev/null
    export PATH="$work/tools:$PATH"
  fi
  dotnet ef migrations add AddContacts --project src/MyApp --output-dir Data/EfCore/Migrations
fi

dotnet build MyApp.slnx -warnaserror

# The client's API types come from the running API's OpenAPI document (npm run gen:api).
# PostgreSQL as docker-compose.yml runs it (with plain Docker, which doesn't need Compose).
docker run -d --rm --name tutorial-check-postgres -p 5432:5432 -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=myapp postgres:19-alpine > /dev/null
until docker exec tutorial-check-postgres pg_isready -U postgres -d myapp > /dev/null 2>&1; do sleep 1; done
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/MyApp --no-build > "$work/api.log" 2>&1 &
api_pid=$!
curl -fsS -o /dev/null --retry 60 --retry-delay 1 --retry-all-errors http://localhost:5133/openapi/v1.json \
  || { cat "$work/api.log"; exit 1; }
cd src/Client
npm ci
npm run gen:api
kill "$api_pid"
api_pid=
grep -q "/api/contacts" src/lib/api/schema.d.ts || { echo "gen:api didn't add /api/contacts"; exit 1; }
npm run build
npm test
npm run lint
cd ../..

dotnet test --solution MyApp.slnx --no-build

echo "OK: the tutorial works with $persistence, auth $auth."
