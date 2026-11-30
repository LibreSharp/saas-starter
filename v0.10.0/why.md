---
url: /saas-starter/v0.10.0/why.md
---
# Why this template

Paid .NET starter kits cost from about $99 to $3,000 or more. What they sell is the part of a SaaS
app that every product needs and nobody wants to build twice: organisations, billing, a back
office, and sign-in done properly. Before writing this template, we went through what the paid
kits offer, and built the same things here, on free, open-source packages only.

If you're about to buy a starter kit, check this one first.

## What paid kits sell, and where it is here

Paid kits, such as ABP's commercial tiers and ASP.NET Zero, are bought for the features below.
Each is in this template, built and tested in every combination of options it applies to.

| What paid kits sell | In this template | Option |
|---|---|---|
| Multi-tenancy | Organisations with members, roles and invitations; each organisation's data kept apart in the data layer, so a forgotten filter can't leak it ([accounts](./guide/accounts.md#organisations)) | `saas` |
| Subscriptions and payments | Stripe Checkout, the customer portal and webhooks, with a local copy of billing state ([billing](./guide/billing.md)) | `saas` |
| Editions, plans and feature limits | A versioned plan catalogue, a reverse trial, feature flags and limits checked in one place, with existing customers keeping their price | `saas` |
| An admin area | A back office: revenue, organisations, users, feature flags, an audit log and failed messages to replay | `identity`, `saas` |
| User and role management | Users, roles, locks, invitations and ending sessions, from the back office | `identity`, `saas` |
| Sign-in | Email and password, passkeys, Google and GitHub, two-factor authentication with recovery codes ([accounts](./guide/accounts.md)) | `identity`, `saas` |
| Account security | Email confirmation, lockout, sessions to review and end, emails about new devices and changes, breached-password checks | `identity`, `saas` |
| Audit logs | Every admin action, with who and when | `identity`, `saas` |
| Notifications | In the app, live, and by email, with each person's choices and one-click unsubscribe | `identity`, `saas` |
| Profile settings | Picture, email, password, sign-in methods, preferences, and deleting the account | `identity`, `saas` |
| Privacy (GDPR) | Download your data, account deletion, cookie consent and versioned terms | `identity`, `saas` |
| API access | API keys per organisation, and an MCP endpoint for AI assistants ([integrations](./guide/integrations.md)) | `saas` |
| Webhooks | Signed outgoing webhooks with retries and a delivery log, and receiving them | `saas` |
| Background jobs | Durable messages with retries and scheduling, through a transactional outbox | every app |
| File storage | Local disk, any S3-compatible store or Azure Blob Storage, with signed URLs | every app |
| Security and accessibility | Reviewed against OWASP ASVS level 2 ([the mapping](./guide/asvs.md)); WCAG 2.2 AA on every page, checked in the tests | every app |
| Deployment | A container image, and Docker Compose with Caddy for HTTPS on a small server ([guide](./guide/deploy-to-a-server.md)) | every app |
| Tests | API tests against a real PostgreSQL, client unit tests, and end-to-end tests in a browser | every app |

[Generate an app](./guide/generate.md) explains the options, and [Features](./features.md) lists
everything in detail.

**Not yet:** translations (the interface and emails in each person's language), which paid kits
such as ASP.NET Zero include, are planned for the next version. Running more than one instance of
the app needs a few additions ([deployment](./guide/deployment.md#running-more-than-one-instance)).
The [roadmap](https://github.com/LibreSharp/saas-starter/blob/main/ROADMAP.md) has the rest.

## Free, with no licence surprises

Every package the template uses is free and open source (MIT, Apache-2.0 or the PostgreSQL
licence), for any size of business. That matters because several packages .NET templates often
depend on have gone commercial, and charge once a company grows: MediatR, AutoMapper and
MassTransit, Duende IdentityServer, QuestPDF and ImageSharp among them. This template does their
jobs without them:

* [Wolverine](https://wolverinefx.net/) handles HTTP endpoints, messaging, retries, scheduling
  and the transactional outbox, the jobs often given to MediatR and MassTransit.
* ASP.NET Core Identity issues the app's own tokens, so there's no identity server to license.
* Pictures are resized in the browser, so the server needs no image library.

No licence keys, no "community edition" limits, and nothing to pay as your product succeeds.

## Cheap to run, anywhere

The app is one container and PostgreSQL, with no message broker: Wolverine keeps its queues in the
database. It runs on a small virtual server for a few dollars a month, with Caddy getting the HTTPS
certificate, and moves to a cloud provider when you need it, as the files can go to S3 or Azure
and the configuration is the same. It isn't tied to one cloud: when we compared free templates,
none combined Stripe billing with a deployment target other than Azure.

## Yours to change

The code is generated into your repository: it's your app, not a framework to work around. Each
part is documented in the app's own `docs/` folder, with a tutorial that builds a feature from
start to finish, and when the template improves, a script makes a patch to
[upgrade your app](./upgrading/) without losing your changes.

## Compared with free templates

The [LibreSharp template comparison](https://libresharp.github.io/templates/) puts this template
next to the other free .NET templates (fullstackhero, PlatformPlatform, ABP's free edition, the
Clean Architecture templates and others), feature by feature, with the paid packages each one
depends on.
