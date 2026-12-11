#!/usr/bin/env bash
# Checks that an app made from the last release upgrades to this checkout, the way the upgrade
# guides describe (website/pages/upgrading/):
#   1. generate the app from the release on nuget.org and commit it;
#   2. add that version's tutorial (docs/tutorial.md) as the app's own feature, and commit it;
#   3. run it against PostgreSQL and create data: a Todo, and a contact;
#   4. upgrade it with upgrade-patch.sh to this checkout and `git apply -3` (no conflicts allowed);
#   5. build it (warnings are errors), run it against the same database, and check the data is
#      still there; regenerate the client's API types, build and test the client, run the tests.
#
#   scripts/check-upgrade.sh <marten|efcore> <none|identity|saas> [output folder]
#
# UPGRADE_FROM sets the version to start from (default: the newest on nuget.org). Needs Docker
# (PostgreSQL, and the tests), with ports 5432 and 5133 free, and jq.
set -euo pipefail

usage="usage: scripts/check-upgrade.sh <marten|efcore> <none|identity|saas> [output folder]"
persistence=${1:?$usage}
auth=${2:?$usage}
repo=$(cd "$(dirname "$0")/.." && pwd)
out=${3:-${TMPDIR:-/tmp}/saas-starter-upgrade-$persistence-$auth}
package=LibreSharp.Templates.SaasStarter
from=${UPGRADE_FROM:-$(curl -fsS "https://api.nuget.org/v3-flatcontainer/${package,,}/index.json" \
  | jq -r '[.versions[] | select(test("-") | not)] | last')}
work=$(mktemp -d)
api_pid=
cleanup() {
  [ -n "$api_pid" ] && kill "$api_pid" 2> /dev/null || true
  docker rm -f upgrade-check-postgres > /dev/null 2>&1 || true
  rm -rf "$work"
}
trap cleanup EXIT
commit() { git -c user.name=check -c user.email=check@localhost commit -qm "$1"; }

# 1. The app as it was created from the release.
echo "Upgrading an app from $from ($persistence, auth $auth)"
dotnet new install "$package@$from" --debug:custom-hive "$work/hive" > /dev/null
rm -rf "$out"
dotnet new saas-starter -n MyApp -o "$out" --Persistence "$persistence" --Auth "$auth" --IncludeTests true \
  --debug:custom-hive "$work/hive" > /dev/null
cd "$out"
git init -q && git add -A && commit "Created from $from"

# 2. Its own feature: the tutorial as it was in that version (its client part is built after the
# upgrade, once the API types are regenerated).
if [ -f docs/tutorial.md ]; then
  node "$repo/scripts/apply-tutorial.mjs" . > /dev/null
  if [ "$persistence" = efcore ]; then
    dotnet restore MyApp.slnx > /dev/null
    if ! dotnet ef --version > /dev/null 2>&1; then
      dotnet tool install dotnet-ef --tool-path "$work/tools" > /dev/null
      export PATH="$work/tools:$PATH"
    fi
    dotnet ef migrations add AddContacts --project src/MyApp --output-dir Data/EfCore/Migrations > /dev/null
  fi
  git add -A && commit "Contacts"
  has_contacts=true
else
  has_contacts=false
fi

docker run -d --rm --name upgrade-check-postgres -p 5432:5432 -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=myapp postgres:19-alpine > /dev/null
until docker exec upgrade-check-postgres pg_isready -U postgres -d myapp > /dev/null 2>&1; do sleep 1; done

api="http://localhost:5133"
start_api() {
  ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/MyApp --no-build > "$work/api-$1.log" 2>&1 &
  api_pid=$!
  curl -fsS -o /dev/null --retry 90 --retry-delay 1 --retry-all-errors "$api/health/ready" 2> /dev/null \
    || { cat "$work/api-$1.log"; exit 1; }
}
stop_api() { kill "$api_pid"; wait "$api_pid" 2> /dev/null || true; api_pid=; }
# With accounts, the Development demo user (created at startup).
auth_header=()
sign_in() {
  [ "$auth" = none ] && return
  local token
  token=$(curl -fsS -X POST "$api/api/auth/login" -H 'Content-Type: application/json' \
    -d '{"email":"demo@example.com","password":"Demo123!"}' | jq -r .accessToken)
  auth_header=(-H "Authorization: Bearer $token")
}

# 3. Data, made by the old version.
dotnet build MyApp.slnx > /dev/null
start_api old
sign_in
todo="Made before the upgrade $(date +%s)"
curl -fsS -o /dev/null -X POST "$api/api/todos" "${auth_header[@]}" -H 'Content-Type: application/json' -d "{\"title\":\"$todo\"}"
if $has_contacts; then
  curl -fsS -o /dev/null -X POST "$api/api/contacts" "${auth_header[@]}" -H 'Content-Type: application/json' \
    -d '{"name":"Ada Lovelace","email":"ada@example.com"}'
fi
stop_api

# An app's history doesn't always hold the files as the template made them (an earlier upgrade
# merged some by hand), and `git apply -3` needs those originals: upgrade-patch.sh must bring them.
# Checked in a repository that has none of them.
git init -q "$work/bare-app"
cp .saas-starter.json "$work/bare-app/"
(
  cd "$work/bare-app"
  bash "$repo/website/pages/public/upgrade-patch.sh" "$repo" > /dev/null
  sed -n 's/^index \([0-9a-f]*\)\.\..*/\1/p' upgrade.patch | grep -v '^0*$' | while read -r original; do
    git cat-file -e "$original" || { echo "upgrade-patch.sh didn't bring the original $original."; exit 1; }
  done
)

# 4. The upgrade, as the guide says: make the patch at the app's root, apply it with -3.
bash "$repo/website/pages/public/upgrade-patch.sh" "$repo"
applied=true
git apply -3 upgrade.patch || applied=false
conflicts=$(git diff --name-only --diff-filter=U)
# When the app and the template both added a migration, the snapshot's LastMigrationId line always
# conflicts. Keep the app's, which is newer, as the upgrading guide says; anything else fails.
snapshot=src/MyApp/Data/EfCore/Migrations/AppDbContextModelSnapshot.cs
if [ "$conflicts" = "$snapshot" ]; then
  hunk=$(sed -n '/^<<<<<<< /,/^>>>>>>> /p' "$snapshot")
  if [ "$(wc -l <<< "$hunk")" = 5 ] && [ "$(grep -c LastMigrationId <<< "$hunk")" = 2 ]; then
    sed -i '/^<<<<<<< /d; /^=======$/,/^>>>>>>> /d' "$snapshot"
    git add "$snapshot"
    conflicts= applied=true
  fi
fi
[ -z "$conflicts" ] || { echo "The patch conflicts with the app's own changes in: $conflicts"; exit 1; }
$applied || { echo "The patch didn't apply."; git status --short; exit 1; }
rm upgrade.patch
git add -A && commit "Upgraded from $from"

# 5. The upgraded app: builds, starts on the old database (applying any new migrations), and
# still has the data.
dotnet build MyApp.slnx -warnaserror
if [ "$persistence" = efcore ]; then
  dotnet ef migrations has-pending-model-changes --project src/MyApp --no-build
fi
start_api new
sign_in
curl -fsS "$api/api/todos" "${auth_header[@]}" | jq -e --arg t "$todo" 'any(.[]; .title == $t)' > /dev/null \
  || { echo "The Todo made before the upgrade is gone."; cat "$work/api-new.log"; exit 1; }
if $has_contacts; then
  curl -fsS "$api/api/contacts" "${auth_header[@]}" | jq -e 'any(.[]; .name == "Ada Lovelace")' > /dev/null \
    || { echo "The contact made before the upgrade is gone."; exit 1; }
fi
echo "The data made before the upgrade is still there."
cd src/Client
npm ci
npm run gen:api
stop_api
npm run build
npm test
npm run lint
cd ../..
dotnet test --solution MyApp.slnx --no-build

echo "OK: an app made from $from upgrades to this checkout ($persistence, auth $auth)."
