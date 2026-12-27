---
url: /saas-starter/v0.15.1/upgrading.md
---
# Upgrading an app

An app made with `dotnet new saas-starter` is your code, not a package: updating the template
(`dotnet new update`) changes only apps you create afterwards. To bring an existing app up to a
later version, you apply the template's changes to it as a patch, then resolve whatever clashes
with your own changes, as you would when merging a branch.

## 1. Read what changed

Each version's [release notes](../releases/) list the changes to know about: renamed types,
changed endpoints, new settings, and database migrations. The guides on this site (in the
sidebar) go through each upgrade step by step. Go one version at a time when you're several
behind: each step is smaller, and its guide applies.

## 2. Make a patch for your app

[`upgrade-patch.sh`](https://www.libresharp.org/saas-starter/latest/upgrade-patch.sh) generates your app twice, at the version you have and the
one you want, with your app's name and the options you chose, and writes the difference as a
patch. It needs the .NET SDK and git, and leaves the template you have installed alone.

```bash
curl -fsSLO https://www.libresharp.org/saas-starter/latest/upgrade-patch.sh
chmod +x upgrade-patch.sh
```

An app created from v0.9.0 or later records the template version, its name and the options it was
created with in `.saas-starter.json`, at its root. Run the script there with the version you want:

```bash
./upgrade-patch.sh 0.10.1
```

Without `.saas-starter.json`, give both versions, the app's name, and the options you used with
`dotnet new` (the defaults are `--Persistence marten --Auth saas --IncludeTests true --Aspire
false`), for example `./upgrade-patch.sh 0.9.0 0.10.0 MyApp --Persistence efcore`.

The patch covers everything the template changed: code, tests, docs, package versions and, with EF
Core, migrations.

On Windows, run it in Git Bash or WSL.

## 3. Apply it

On a clean working tree, at the root of your app's repository:

```bash
git switch -c upgrade-to-0.10.1
git apply -3 upgrade.patch
git status
```

`-3` merges each file the way `git merge` would, so your changes stay. Files you changed in the
same places as the template are left with conflict markers to resolve. To merge, git needs each
file as the old version made it; the script brings those into your repository when you run it
there.

If `git apply` still says `repository lacks the necessary blob`, download the script again (an
older copy doesn't bring them) and remake the patch at your app's root. Failing that,
`git apply --reject upgrade.patch` applies what it can and leaves the rest in `.rej` files to copy
across by hand.

## 4. Check it

```bash
dotnet build
dotnet test
dotnet run --project src/MyApp                                  # leave it running, then in a second terminal:
cd src/Client && npm install && npm run gen:api && npm run lint && npm test
```

* **Regenerate the API client** (`npm run gen:api`, with the API running) rather than resolving
  conflicts in `src/Client/src/lib/api/schema.d.ts` by hand: it's generated from your API.
* **EF Core:** if you added migrations of your own, `AppDbContextModelSnapshot.cs` will conflict.
  Keep both sides' entities, and of the two `LastMigrationId` lines only the newer one (the later
  date in its name). Then check that the snapshot matches the model:
  `dotnet ef migrations has-pending-model-changes --project src/MyApp`. The template's new
  migrations are applied at startup, like yours.
* **Marten** updates its tables itself when the app starts, in every environment: there's nothing
  to run. Back up the database before deploying an upgrade, as with any release.
* **Read the version's guide** for changes the compiler won't catch, such as new settings and
  changed defaults.

## Upgrade guides

What a version number promises, and what counts as a breaking change, is in
[Versioning](./versioning.md).

* [To v0.15.1](./v0.15.1.md): a security fix and updated dependencies.
* [To v0.15.0](./v0.15.0.md): WolverineFx 7 and Marten 10. Stop the old version before the new one
  starts, and update dashboards for Wolverine's new metric names.
* [To v0.14.0](./v0.14.0.md): your own features' MCP tools, and Client ID Metadata Documents.
  `list_todos` answers differently.
* [To v0.13.1](./v0.13.1.md): security and billing fixes, and PostgreSQL 19. Back up the database
  first.
* [To v0.13.0](./v0.13.0.md): a log of AI assistants' tool calls, and Wolverine's shorter handler
  style in the Todo feature.
* [To v0.12.0](./v0.12.0.md): AI assistants sign in to `/mcp` without an API key, and switches to
  turn integrations off.
* [To v0.11.0](./v0.11.0.md): translations, public content pages, and a language and time zone
  for each user.
* [To v0.10.1](./v0.10.1.md): the sidebar layout, Settings and the organisation in tabs, and a
  CI workflow.
* [To v0.10.0](./v0.10.0.md): separate handler chains, xUnit v3, and the security review's
  changes to passwords, sessions and cookies.

Guides start with v0.10.0. Earlier versions have release notes only: use the patch and the notes'
"Changes to know about".
