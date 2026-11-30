# Contributing

Thanks for helping. Issues and pull requests are welcome; for anything big, open an issue first
so we can agree on the approach. Read the principles in [ROADMAP.md](../ROADMAP.md): free,
open-source dependencies only, few template options, and every combination tested.

## How the repository is laid out

The repository root *is* the template: `dotnet new saas-starter` copies it, applies the
options, and renames `ApiHost` to the project's name.

| Path | What it is |
|---|---|
| `.template.config/template.json` | The options, and which files each option excludes or renames |
| `src/`, `tests/`, `deploy/`, `docker-compose.yml`, `Directory.Packages.props`, ... | The generated app's files |
| `README.app.md`, `AGENTS.app.md`, `CLAUDE.app.md`, `dependabot.app.yml`, `docs.app/` | Become `README.md`, `AGENTS.md`, `CLAUDE.md`, `.github/dependabot.yml` and `docs/` in the app |
| `saas-starter.app.json` | Becomes `.saas-starter.json`: the template version (stamped when the package is packed; `0.0.0-dev` from this folder) and the options the app was created with, which `upgrade-patch.sh` reads |
| `README.md`, `ROADMAP.md`, `docs/`, `scripts/`, `nuget/`, `.github/` | This repository's own files, never copied into apps |
| `website/` | The documentation site, [libresharp.github.io/saas-starter](https://libresharp.github.io/saas-starter/): the app's docs with every option shown, upgrade guides and release notes. See [The documentation site](#the-documentation-site) |
| `LibreSharp.Templates.SaasStarter.csproj` | Packs the template for nuget.org. It lists what goes in the package: **add new top-level files or folders of the app there**, or apps created from nuget.org won't have them (CI's "package" job catches this) |

## Options and conditional code

The options are `Persistence` (`marten`/`efcore`), `Auth` (`none`/`identity`/`saas`) and
`IncludeTests`, with the computed symbols `IsMarten`, `IsEfCore`, `Identity` (any accounts:
`identity` or `saas`) and `Saas` (organisations). Conditional code uses the computed symbols. Code differs between options in two ways:

- **Whole files:** exclude or rename them per option in `template.json` (for example, the Marten
  and EF Core folders, the Identity-only tests and client features, the EF Core migrations).
  Code that differs by persistence goes in a pair of files named `<Name>.Marten.cs` and
  `<Name>.EfCore.cs` (for example `Features/Todos/CreateTodoEndpoint.Marten.cs`): each app
  gets only its own, renamed to `<Name>.cs`, with no `template.json` change needed. Keep what
  both share, such as request records and validators, in `<Name>.cs` beside them
  (`CreateTodo.cs`).
- **Lines within a file:** conditional comments, which must each be on a line of their own
  (an `#if` inside a line of text is copied as-is):

| Files | Syntax |
|---|---|
| C# | `#if (Identity)` ... `#elif (IsEfCore)` ... `#else` ... `#endif` |
| JSON (`appsettings*.json`) | `//#if (Identity)` ... `//#endif` |
| Markdown, `.csproj`, `.props`, `.slnx` | `<!--#if (Identity) -->` ... `<!--#elseif (IsMarten) -->` ... `<!--#else -->` ... `<!--#endif -->` |
| YAML, `env.example` | `#if (Identity)` ... `#endif` |

The client's TypeScript has no conditionals: files that only some options need are excluded
whole, and `App.WithIdentity.tsx`, `routes.WithIdentity.ts` and `pages.WithIdentity.ts` replace
`App.tsx`, `routes.ts` and `pages.ts` with Identity. Because of the conditionals,
the template's own sources don't build as they are: always work through a generated app.

Adding an option doubles the combinations CI builds and tests, so new options need real demand;
features that fit every project go in without one.

## Test your change

```bash
scripts/test-combination.sh marten saas      # also: none or identity, and efcore
```

It installs this folder as the template, generates a project with that combination, and runs what
CI runs: the build with warnings as errors, the API tests (Docker must be running), and the
client's build, unit tests and lint. Run every combination your change can affect; CI runs all
twelve (`IncludeTests` true and false).

The end-to-end tests run against a published app with PostgreSQL and Mailpit, as the
"Publish and run" and "End-to-end tests" steps in `.github/workflows/ci.yml` do. Locally, start
PostgreSQL and Mailpit, publish and run the generated app with the same environment variables
as that step, then run `npm ci && npx playwright test` in its `tests/e2e`. Or run them against
the Development setup, as the generated app's `docs/testing.md` describes.

Also check, when relevant:

- **The tutorial** (`docs.app/tutorial.md`), when you change anything it builds on: the Todo
  files it edits next to, `Program.cs`, the persistence setup, the client's routes and
  navigation, or the test fixture. `scripts/check-tutorial.sh marten saas` generates an app,
  applies the tutorial's code to it, and builds and tests it (CI runs all six). It needs ports
  5432 and 5133 free. Each code block in the tutorial is preceded by a hidden comment that says
  what to do with it: `<!-- file: path -->` (the block is the whole file) or
  `<!-- edit: path -->` (the block shows existing lines with new ones among them; see
  `scripts/apply-tutorial.mjs`).
- **The reference pages** (`docs.app/reference/`) are generated from the source's settings,
  endpoints and handlers, with their comments: run `scripts/generate-reference.sh` after changing
  any of them (CI fails until you do). Don't edit the pages; edit the comments.
- **Generated docs:** generate an app and read its `README.md` and `docs/`: no template markers
  left, and links resolve.
- **The package:** `dotnet pack LibreSharp.Templates.SaasStarter.csproj -o /tmp/pack`,
  then install it with `dotnet new install /tmp/pack/*.nupkg` and generate from it.

## Regenerate the client's API types

`src/Client/src/lib/api/schema.d.ts` is one file for every combination, generated from a Marten
app with Identity (apps without Identity simply don't call those endpoints). After changing an
endpoint's request or response:

1. Generate a Marten app with `saas` named `ApiHost` (so names match the template):
   `dotnet new saas-starter -n ApiHost -o /tmp/schema-app --Auth saas`.
2. Start PostgreSQL, then run its API on port 5133 in Development.
3. In this repository's `src/Client`: `npx openapi-typescript http://localhost:5133/openapi/v1.json -o src/lib/api/schema.d.ts`.

## EF Core migrations

The EF Core option has two migration folders, chosen by `Identity`:
`src/ApiHost/Data/EfCore/Migrations.WithIdentity/` and `Migrations.NoIdentity/`. Each is renamed to
`Migrations/` on generation, file by file, in `template.json`. To add a migration:

1. Generate an EF Core app named `ApiHost` with the matching `--Auth`, and make the model
   change there.
2. Run `dotnet ef migrations add <Name> --project src/ApiHost --output-dir Data/EfCore/Migrations`
   in it, and check `dotnet ef migrations has-pending-model-changes --project src/ApiHost`.
3. Copy the new migration files and the updated `AppDbContextModelSnapshot.cs` back into the
   matching folder here, and add each new file to that folder's rename list in `template.json`.

## Things that have bitten us

- **Each handler of a message has its own chain** (`MultipleHandlerBehavior.Separated`, since
  v0.10.0; Wolverine 6 combined them by default, and Wolverine 7 drops that). The handlers of
  `AccountDeleted` and `OrganisationDeleted` commit, fail and retry separately. With Marten, a
  handler's session records the message as handled when it saves, so it can save only once: a
  handler that saves several times (as `LeaveOrganisationsOfDeletedAccountHandler` does, through
  `IOrganisationStore`) needs a scope of its own. Keep calls to outside services (file storage,
  payment providers) in handlers of their own, so their retries don't repeat other work.

- **Marten's event source generator** treats any class with `Create` or `Apply` methods as an
  event-sourced aggregate, and generates code that doesn't compile. Use other method names.
- **The analyzer** (Meziantou) runs on every build; generated apps must build with 0 warnings.
- **New dependencies** must be free and open source: check the licence on the package page before
  adding one, and add the version to `Directory.Packages.props` (NuGet) or the right
  `package.json`.

## The documentation site

`website/` is a [VitePress](https://vitepress.dev/) site built from the generated app's docs
(`docs.app/`, `README.app.md`, `deploy/README.md`), the release notes (`docs/releases/`) and its
own pages (`website/pages/`: the home page, getting started and the upgrade guides).
`scripts/prepare.mjs` turns the template's `<!--#if -->` blocks into labels, so one page covers
every option: list items and table rows get a badge, code blocks become tabs, and other text goes
in a titled box. A new template symbol in the docs needs adding to `scripts/conditionals.mjs`
(the tests fail until it is). Keep a condition on lines of its own, with a blank line before and
after it, unless it covers whole list items or table rows: a condition in the middle of a
paragraph shows the whole paragraph once for each case. (Text inside a condition that starts with a blank line
is a paragraph of its own, and sentences every case shares are shown once, outside the boxes.)

The README becomes the site's "A generated app" page (`prepare.mjs`, `overview`): its sections that
only make sense in an app are left out, and `website/parts/overview-intro.md` (the cards, one per
`--Auth` choice) replaces its opening.

Each page's "Edit this page on GitHub" link goes to its source (`site.json`'s `sources`, written
by `prepare.mjs`), and `vitepress-plugin-llms` adds `llms.txt`, `llms-full.txt` and a Markdown
copy of every page for AI assistants. `.github/workflows/links.yml` checks the docs' web links
every week.

Draw diagrams as Mermaid code blocks (```` ```mermaid ````): GitHub draws them in an app's repository,
and the site draws them with `vitepress-plugin-mermaid`. Keep a template condition around a whole
diagram, not inside one: inside a code block, conditions become tabs, which can't hold a diagram.

```bash
cd website
npm install
npm run dev      # http://localhost:5173, from this checkout's docs
npm test         # the conversion's tests
npm run build    # what CI checks; it fails on links between pages that lead nowhere
```

`.github/workflows/docs.yml` publishes it to GitHub Pages when a version is tagged: a copy per
version (`/v0.8.0/`) and `latest/`. Run it by hand with a tag to publish an older version's docs
again, for example after adding an upgrade guide.

## Pull requests

- One topic per pull request, with tests for new behaviour.
- Update the generated app's docs (`README.app.md`, `docs.app/`, `AGENTS.app.md`), which are also
  the online docs, and, for
  features, this repository's `README.md` and `ROADMAP.md`.
- CI must pass for every combination.
