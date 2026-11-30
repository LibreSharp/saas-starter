#!/usr/bin/env bash
# Regenerates the reference pages (docs.app/reference/: configuration, endpoints, messages) from
# the source, by generating an app in each combination of --Persistence and --Auth and reading it
# (scripts/reference.mjs). Run it after changing settings, endpoints or handlers; CI fails when the
# pages are out of date. The template is installed in a throwaway folder.
set -euo pipefail

repo=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

dotnet new install "$repo" --debug:custom-hive "$work/hive" > /dev/null
apps=()
for persistence in marten efcore; do
  for auth in none identity saas; do
    # Named ApiHost, the template's own name, which each app's copy of the pages replaces with its own.
    dotnet new saas-starter -n ApiHost -o "$work/$persistence-$auth" --Persistence "$persistence" --Auth "$auth" \
      --IncludeTests false --debug:custom-hive "$work/hive" > /dev/null
    apps+=("$persistence-$auth=$work/$persistence-$auth")
  done
done
node "$repo/scripts/reference.mjs" "$repo/docs.app/reference" "${apps[@]}"
