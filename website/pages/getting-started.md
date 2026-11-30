# Get started

The template is on nuget.org as
[LibreSharp.Templates.SaasStarter](https://www.nuget.org/packages/LibreSharp.Templates.SaasStarter).
It creates a complete app that you then own: there's no runtime package to update, and the code
is yours to change.

## What you need

- **The .NET 11 SDK.** Check with `dotnet --list-sdks`.
- **Node.js 22.22 or later**, with npm.
- **Docker with the Compose plugin.** PostgreSQL and Mailpit run in Docker for development, and
  the tests start their own PostgreSQL. Check with `docker compose version`.

## Create an app

```bash
dotnet new install LibreSharp.Templates.SaasStarter
dotnet new saas-starter -n MyApp
cd MyApp
git init && git add -A && git commit -m "Generated from LibreSharp.Templates.SaasStarter"
```

Commit the app as generated, before changing it. [Upgrading](./upgrading/) to a later version of
the template works best when that first commit is in your history.

## Run it

```bash
docker compose up -d                 # PostgreSQL and Mailpit
dotnet run --project src/MyApp       # the API; leave it running
```

In a second terminal:

```bash
cd src/Client
npm install
npm run dev                          # open http://localhost:5173
```

With accounts, sign in as `demo@example.com` with the password `Demo123!` (created in Development
only), and read the app's emails in Mailpit at http://localhost:8025.

With `--Aspire true`, `dotnet run --project src/MyApp.AppHost` starts all of it instead.

## Choose the options

| Option | Values | Default | |
|---|---|---|---|
| `--Persistence` | `marten`, `efcore` | `marten` | Marten (documents and event sourcing) or EF Core, both on PostgreSQL |
| `--Auth` | `none`, `identity`, `saas` | `saas` | `identity`: accounts, with sign-in, passkeys, two-factor and a back office. `saas`: accounts plus organisations, with members, plans, trials, limits, Stripe billing and a back office for customers |
| `--IncludeTests` | `true`, `false` | `true` | API tests against a real PostgreSQL, client unit tests and Playwright end-to-end tests |
| `--Aspire` | `true`, `false` | `false` | An Aspire AppHost that starts everything for development |

For example, an app with accounts but no organisations, on EF Core:

```bash
dotnet new saas-starter -n MyApp --Persistence efcore --Auth identity
```

Keep a note of the options you chose (in the first commit's message, say): you'll need them to
upgrade.

## Next

- [A generated app](./guide/overview.md): what's in it, how it's laid out, and common tasks.
- [Architecture](./guide/architecture.md): the patterns the Todo example shows, and how to copy them.
- [Add a feature](./guide/how-to/add-a-feature.md): an endpoint, its data, its tests and its page.
- [Deploy to a server](./guide/deploy-to-a-server.md): a small VPS with Docker Compose and Caddy.

The same guides are in your app's `docs/` folder, with only the parts for the options you chose.
