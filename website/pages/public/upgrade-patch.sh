#!/usr/bin/env bash
# Makes a patch that takes an app generated from one version of the LibreSharp SaaS Starter
# template to another: it generates the app twice, with your name and options, and diffs them.
# Apply it in your app's repository with `git apply -3 upgrade.patch`.
#
# Usage: upgrade-patch.sh <from version> <to version> <app name> [the options you used...]
# Example: upgrade-patch.sh 0.7.0 0.8.0 MyApp --Persistence efcore --Auth saas
#
# Needs the .NET SDK and git. It installs both versions in a throwaway template folder
# (--debug:custom-hive), so the template you have installed is left alone.
set -euo pipefail

if [ $# -lt 3 ]; then
  sed -n '2,10p' "$0" | sed 's/^# \{0,1\}//'
  exit 1
fi

from=$1 to=$2 name=$3
shift 3
package=LibreSharp.Templates.SaasStarter
output=${UPGRADE_PATCH:-upgrade.patch}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

generate() {
  local version=$1 dir=$2
  shift 2
  dotnet new install "$package@$version" --debug:custom-hive "$work/hive-$version" > "$work/install-$version.log" \
    || { cat "$work/install-$version.log"; exit 1; }
  dotnet new saas-starter -n "$name" -o "$dir" --debug:custom-hive "$work/hive-$version" "$@" > "$work/new-$version.log" \
    || { cat "$work/new-$version.log"; exit 1; }
}

# The old version, committed, then replaced by the new one: git sees what was added, changed,
# renamed and deleted.
generate "$from" "$work/repo" "$@"
git -C "$work/repo" init -q
git -C "$work/repo" add -A
git -C "$work/repo" -c user.name=upgrade -c user.email=upgrade@localhost commit -qm "$from"
generate "$to" "$work/new" "$@"
find "$work/repo" -mindepth 1 -maxdepth 1 ! -name .git -exec rm -rf {} +
cp -a "$work/new/." "$work/repo/"
git -C "$work/repo" add -A
git -C "$work/repo" diff --cached --binary -M > "$output"

echo "Wrote $output: $(git -C "$work/repo" diff --cached --shortstat)"
echo "Apply it at the root of your app's repository with: git apply -3 $output"
