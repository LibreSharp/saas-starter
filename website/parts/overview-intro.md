What `dotnet new saas-starter` creates: a [Wolverine](https://wolverinefx.net/) API on ASP.NET Core
and a React frontend, with data in PostgreSQL, deployed as one service. How much of a SaaS app it
includes depends on `--Auth`. Each choice adds to the one before: pick the one that fits, and
run its command.

<div class="option-cards">
<div class="option-card">

### No accounts

```bash
dotnet new saas-starter -n MyApp --Auth none
```

For an internal tool, or to start small and add sign-in yourself (`--Auth none`):

- **The Todo example:** endpoints, validation, a background handler, scheduled reminders and live
  updates over SignalR, to copy for your own features.
- **Messaging:** a transactional outbox and durable queues.
- **File storage:** local disk, any S3-compatible store or Azure Blob Storage.
- **Production:** a container image, Docker Compose with Caddy, health checks, OpenTelemetry and
  strict security headers.

</div>
<div class="option-card">

### Accounts

```bash
dotnet new saas-starter -n MyApp --Auth identity
```

For an app where each person has their own data (`--Auth identity`). Everything under **No
accounts**, and:

- **Sign-in:** email and password, passkeys, Google and GitHub, two-factor authentication.
- **Account security:** email confirmation, sessions, lockout, and emails about new devices and
  changes.
- **Settings:** profile picture, email, password, sign-in methods, notifications, download your
  data, delete the account.
- **Back office:** users, roles, invitations, an audit log, and failed messages to replay.

</div>
<div class="option-card">

### Accounts and organisations <Badge type="tip" text="default" />

```bash
dotnet new saas-starter -n MyApp
```

For a SaaS sold to teams (`--Auth saas`). Everything under **Accounts**, and:

- **Organisations:** each account gets one; members with Owner, Admin and Member roles,
  invitations by email, a switcher, and data kept apart per organisation.
- **Billing:** plans, a reverse trial, features and limits per plan, and Stripe Checkout, the
  customer portal and webhooks.
- **Integrations:** API keys, an MCP endpoint for AI assistants, signed webhooks, and encrypted
  secrets.
- **Back office:** organisations, revenue and feature flags too.

</div>
</div>

Add these to any of them:

| Option | What it changes |
|---|---|
| `--Persistence efcore` | EF Core with migrations instead of Marten (`marten`, the default: documents and event sourcing). Both use PostgreSQL. |
| `--IncludeTests false` | Leaves out the API and end-to-end tests (`true` by default). The client's unit tests are always there. |
| `--Aspire true` | Adds an Aspire AppHost that starts everything for development, with a dashboard. |

The rest of this page, and the guide, describe the app you get. Where a part depends on the
options, a label says which.
