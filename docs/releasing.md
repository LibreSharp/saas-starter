# Releasing

Push a version tag; `.github/workflows/release.yml` runs the full CI workflow (every combination,
and the package check), then packs the template with that version, pushes it to nuget.org and
creates a GitHub release:

```bash
git tag v0.3.0 && git push origin v0.3.0     # a tag with a hyphen (v0.4.0-beta.1) is a prerelease
```

Before tagging:

- The roadmap's items for the version are done, and `ROADMAP.md` says so.
- `README.md` and `nuget/README.md` describe what the template offers, including what the version
  adds (nuget.org shows the latter). What changed goes in the release notes, not in either README.
- CI is green on `main`.
- `docs/releases/<tag>.md` (such as `docs/releases/v0.4.0.md`) holds the release notes, with any
  breaking changes first: the GitHub release uses it. Without one, GitHub generates notes from
  pull requests, which say little when commits go straight to `main`.
- `website/pages/upgrading/<tag>.md` is the upgrade guide: the settings to decide on, the
  migrations, and the changes that matter to code built on the template. Try the patch it
  describes: `website/pages/public/upgrade-patch.sh <previous> <new> MyApp [options]` once the
  new version is on nuget.org, or compare generated apps before that. Link it from
  `website/pages/upgrading/index.md`.
- Run `scripts/check-upgrade.sh marten saas` (and `efcore` with each `--Auth` that has a new
  migration): an app made from the last release, with a feature of its own and some data, upgrades
  to `main` without conflicts, keeps its data, and passes its tests. The one conflict it resolves
  itself is the EF Core snapshot's `LastMigrationId`, which both sides' migrations change.

Pushing the tag also runs `.github/workflows/docs.yml`, which publishes that version's docs to
<https://www.libresharp.org/saas-starter/> (as `/<tag>/` and, for the newest, `latest/`).

## One-time setup

So the workflow can publish without a stored API key (nuget.org Trusted Publishing):

1. On nuget.org, under your account's **Trusted Publishing** settings, add a GitHub Actions
   policy for owner `LibreSharp`, repository `saas-starter`, workflow file `release.yml`.
2. In this GitHub repository, add the **variable** (not secret) `NUGET_USER`, set to that
   nuget.org account's username.
3. For the docs site: after `docs.yml` first runs (it creates the `gh-pages` branch), set
   **Settings → Pages** to deploy from the `gh-pages` branch, folder `/ (root)`.

## After releasing

- Check the package page on nuget.org, then try it:
  `dotnet new install LibreSharp.Templates.SaasStarter@<version>` and generate a project.
- Update the template's entry on the [LibreSharp site](https://www.libresharp.org/templates/)
  if what it offers changed.
