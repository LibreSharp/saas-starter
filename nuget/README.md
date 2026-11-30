# LibreSharp SaaS Starter

A `dotnet new` template for a SaaS app: organisations with members and invitations, plans,
trials and limits, Stripe subscriptions, and a back office. It has a [WolverineFx](https://wolverinefx.net/)
backend and a React frontend (Vite, TypeScript, Tailwind CSS, shadcn/ui with dark mode), built
and deployed as one ASP.NET Core app on PostgreSQL. `--Auth identity` or `--Auth none` give
smaller apps without organisations or accounts.

Formerly `LibreSharp.Templates.WolverineFxReact` (`dotnet new wolverine-react`).

It does the jobs often given to MediatR (in-process messaging) and MassTransit (message bus and
transactional outbox) with Wolverine, using only free, open-source libraries. Part of
[LibreSharp](https://libresharp.github.io), which collects free alternatives to .NET packages that
went commercial. This is a community template, not an official WolverineFx/JasperFx package.

## Get started

You need the .NET 11 SDK, Node.js 22.22 or later, and Docker with Compose.

```bash
dotnet new install LibreSharp.Templates.SaasStarter
dotnet new saas-starter -n MyApp
cd MyApp
docker compose up -d                 # Postgres and Mailpit
dotnet run --project src/MyApp       # the API; leave it running
```

In a second terminal:

```bash
cd MyApp/src/Client
npm install
npm run dev                          # open http://localhost:5173
```

With accounts (`--Auth identity` or `saas`), log in as `demo@example.com` / `Demo123!` (created in Development only),
and read the app's emails in Mailpit at http://localhost:8025.

## Options

| Option | Values | Default | |
|---|---|---|---|
| `--Persistence` | `marten`, `efcore` | `marten` | Marten (documents and event sourcing) or EF Core |
| `--Auth` | `none`, `identity`, `saas` | `saas` | `identity`: accounts with ASP.NET Core Identity and JWT, email confirmation, roles and a back office, Google/GitHub sign-in and passkeys. `saas`: accounts plus organisations, with members, roles and invitations, plans, trials, limits, Stripe billing and a back office for customers |
| `--IncludeTests` | `true`, `false` | `true` | Integration tests against a real Postgres |
| `--Aspire` | `true`, `false` | `false` | An Aspire AppHost that starts everything for development, with the Aspire dashboard |

## What you get

- **Wolverine HTTP endpoints** in vertical slices, with FluentValidation returning
  `ProblemDetails`.
- **Messaging with a transactional outbox:** messages are saved with your data and handled in
  the background, surviving restarts.
- **Event sourcing** (Marten): event streams and Wolverine's aggregate handler workflow.
- **Realtime updates** with SignalR: every open tab refreshes, scoped to the signed-in user (or,
  with `saas`, their organisation).
- **Accounts** (`--Auth identity` or `saas`): ASP.NET Core Identity with JWT access tokens and rotating
  refresh tokens; email confirmation, password reset and invitations sent through the outbox
  (MailKit, with Mailpit in development); account settings; lockout; roles and a back office
  (users, an audit log, and failed messages to replay); sign-in with Google and GitHub;
  passkeys; two-factor authentication with an authenticator app; security emails, including
  sign-ins from new devices; sessions to review and sign out; an optional breached-password
  check; and profile pictures (with initials, or Gravatar if turned on) and organisation logos.
- **Organisations** (`--Auth saas`): multi-tenancy with Wolverine, so each organisation's data is
  kept apart in the data layer; every account gets its own organisation, and users create more,
  switch between them, and invite others by email; Owner, Admin and Member roles.
- **Billing** (`--Auth saas`): a plan catalogue with versions, a reverse trial, features and limits
  checked in one place (402 Payment Required), a pre-rendered pricing page, Stripe Checkout,
  the customer portal and webhooks through Wolverine's durable queues, and a back office with a
  revenue dashboard, organisations (give a plan, suspend, notes) and feature flags.
- **Integrations** (`--Auth saas`): API keys per organisation (hashed, scoped, rate limited,
  rotated), an MCP endpoint so AI assistants can use the app, outgoing webhooks signed the
  Standard Webhooks way with retries and a delivery log, encrypted secrets per organisation, and
  receiving webhooks.
- **Notifications and your data** (with accounts): a live notifications list, emailed with
  one-click unsubscribe, and "Download your data" (GDPR, PDPA).
- **Optional Aspire AppHost** (`--Aspire true`): one command starts PostgreSQL, Mailpit, the API
  and the Vite dev server, with the Aspire dashboard.
- **File storage:** one `IFileStorage` interface with signed upload and download URLs, on local
  disk, any S3-compatible store (AWS, Cloudflare R2, Backblaze B2, Google Cloud Storage,
  self-hosted SeaweedFS or Garage) or Azure Blob Storage, chosen in configuration. Todos take file
  attachments, uploaded straight to storage.
- **UI:** shadcn/ui components on every page, with dark mode that follows the operating system.
- **Pre-rendered public pages** (React Router's framework mode): the home page is real HTML for
  search engines and link previews, with real 404s, `robots.txt` and `sitemap.xml`.
- **Security by default:** strict security headers, HTTPS in production, rate limiting and
  lockout on sign-in, one-time email links built from the configured address, and a Security
  page in the generated docs.
- **Deployment:** a container image, a production `docker-compose` with PostgreSQL and Caddy for
  HTTPS, health checks and OpenTelemetry.
- **A typed API client** generated from the OpenAPI document.
- **Production-ready publish:** `dotnet publish` pre-generates Wolverine's code and bundles the
  React app, so production starts fast with no runtime compilation.
- **Tests** with xUnit, [Alba](https://jasperfx.github.io/alba/) and Testcontainers, covering
  endpoints, messaging, SignalR and, with accounts, every account and organisation feature
  including passkeys; and end-to-end tests with Playwright.

Every option combination is built, tested and published in CI on each change.

## Changes in 0.7.0

- **Terms and privacy policy** accepted at sign-up and again when they change, and a **light and
  dark theme switch**.
- **Cookie consent for analytics:** set a Google Tag Manager container and visitors are asked
  which cookies they accept before it loads, with Consent Mode and, with accounts, the choice
  saved in the user's preferences. No vendor code: Google Analytics, Datadog and Rollbar are added as tags.

## Changes in 0.6.0

- **File storage** in every app: local disk, any S3-compatible store or Azure Blob Storage, behind
  one `IFileStorage` interface, with **file attachments on Todos** as the example.
- **Profile pictures** (uploaded, else initials, or Gravatar if turned on) and **organisation logos**.
- **`--Aspire true`**: an Aspire AppHost for development. Reloads and tabs stay signed in
  (an HttpOnly refresh cookie), and mobile apps use the same API.

## Changes in 0.5.0

- **Integrations** with `--Auth saas`: API keys, an MCP endpoint for AI assistants, outgoing and
  incoming webhooks, and encrypted secrets.
- **Notifications** and **Download your data** with accounts. The realtime connection is now
  shared by the whole page (`lib/realtime.ts`). EF Core: new migrations.

## Changes in 0.4.1

- **Renamed from `LibreSharp.Templates.WolverineFxReact`:** create projects with
  `dotnet new saas-starter`, and `--Auth` now defaults to `saas` (`--Auth none` for the previous
  default). Uninstall the old package with
  `dotnet new uninstall LibreSharp.Templates.WolverineFxReact`.
- **Billing and a back office** with `--Auth saas`: plans, a reverse trial, limits, Stripe
  subscriptions, and admin pages for organisations, feature flags, an audit log and failed
  messages.
- **shadcn/ui and dark mode** on every page. With accounts, the admin page is now a back office
  with sections, and the user menu is a dropdown.

## Changes in 0.4.0

- **`--Identity` is replaced by `--Auth`:** `--Auth identity` for `--Identity true`, `--Auth none`
  for `--Identity false`, and the new `--Auth saas` for organisations.
- **With accounts, production needs `App__ClientUrl`,** the app's public address (such as
  `https://app.example.com`): email links are built from it, and the app won't start without it
  outside Development. The production `docker-compose` sets it from `DOMAIN`.

## Links

- Documentation, and upgrading an app to a newer version: https://libresharp.github.io/saas-starter/
- Source and issues: https://github.com/LibreSharp/saas-starter
- Roadmap: https://github.com/LibreSharp/saas-starter/blob/main/ROADMAP.md
- LibreSharp: https://libresharp.github.io
