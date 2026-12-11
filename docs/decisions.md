# Decisions

Why the template does things the way it does. Each entry says what was decided and why, so a
change can start from the reasons rather than rediscovering them.

## Stack

- **Free, open-source dependencies only.** The template exists to show a .NET stack with no
  commercial licences (see LibreSharp). JasperFx's paid tools and commercial UI kits stay out.
- **Few options.** Each yes/no option doubles the combinations CI must build and test; features
  that fit every project go in without one. v0.4.0 replaces `--Identity` with `--Auth
  none|identity|saas` rather than adding another yes/no option.
- **One deployable.** The API serves the built React app in production, so there's one
  container, one origin (no CORS) and one thing to deploy. The Vite dev server proxies `/api` in
  development for the same reason.
- **Pre-generated Wolverine code in production** (`TypeLoadMode.Static`): a faster start, no
  runtime compilation, and missing code fails at startup rather than on a request.

## Accounts

- **Bearer access tokens for every client; the refresh token's home depends on the client.** The
  browser keeps the access token in memory and the refresh token in an HttpOnly, `SameSite=Strict`
  cookie, asked for with a custom header that also stops CSRF; mobile and desktop apps get it in
  the response body for their secure storage. One API for both, and nothing page scripts can steal
  for later. Not cookie-only sessions (a backend for frontend), which would need a second scheme
  for apps; not `sessionStorage`, tried in 0.6.0's development, where a duplicated tab tripped
  reuse detection. Refresh tokens rotate, are stored hashed, and reuse after a 30-second grace
  period revokes them all.
- **HS256 signing.** One shared secret is enough while only this API validates its tokens; RS256
  with a JWKS endpoint waits for a second service that needs to.
- **ASP.NET Core Identity for the rules.** Lockout, tokens, password rules and passkeys use
  Identity (`UserManager`, `SignInManager.CheckPasswordSignInAsync`, `IPasskeyHandler`) rather
  than reimplementing them. A locked-out login is told so without checking the password, as
  Identity does: checking it would give an attacker free guesses during the lockout.
- **Marten: subclass Marten.AspNetIdentity's user store.** Its store lacks lockout, security
  stamps, roles, external logins and passkeys. `ApplicationUserStore` adds them on the user
  document, keeping the package rather than replacing it.
- **Email through the outbox, tokens made at send time.** Endpoints return messages, so emails
  survive restarts and are retried; the handler creates the one-time token when sending, so no
  token is ever stored in the message tables.
- **Creating a user and queueing its confirmation email aren't one transaction.** Identity saves
  the user through its own store, then Wolverine stores the email message. A crash in between
  leaves an account without a confirmation email; the user recovers with "Send the confirmation
  email again" on the login page. Making it atomic would mean running Identity's store inside
  Wolverine's transaction, which neither store supports cleanly; not worth it for a recoverable
  edge case.
- **Email confirmation required to log in,** with Mailpit in development so it costs nothing to
  try. Password reset also confirms the email (it proves ownership).
- **Roles are constants, seeded at startup.** A role does nothing until code checks it, so roles
  are added in code; the database still holds them, so editable roles would only need endpoints
  and a form later. First admins come from `Accounts:AdminEmails`, granted only once that email
  is confirmed.
- **External sign-in trusts verified emails only,** checks GitHub's email list itself (its handler
  doesn't check verification), and removes an unconfirmed account's password before linking
  (pre-hijacking). The callback sets the refresh cookie itself, so no token is ever in a URL.
- **Passkeys without SignInManager's cookie.** Identity's `IPasskeyHandler` returns the ceremony
  state as a string; the API encrypts it (Data Protection, time-limited, bound to the user when
  registering) for the client to send back.

## AI assistants

- **The app's own small OAuth authorization server, modelled on OpenIddict** (December 2026). The
  app already has Identity, rotating refresh tokens, sessions and API keys, so little is missing.
  The C# MCP SDK covers only the resource server's half, and OpenIddict has neither dynamic client
  registration nor Client ID Metadata Documents, which assistants' connectors use, and no Marten
  store. The same names (applications, authorizations, tokens, scopes) and endpoints
  (`/connect/...`) mean moving to OpenIddict later, for other grants, changes the implementation
  and not what clients see.
- **It stays in the app,** not a project or package of its own: it's built on the app's accounts,
  organisations and plan checks, and generated apps own their code. Reconsider both decisions when
  apps need more than assistants signing in (OpenID Connect for other sites, machine-to-machine
  tokens), or OpenIddict can take over (checked December 2026, version 7.10).
- **Opaque tokens, stored as hashes,** like API keys, so a revoke takes effect at once and the
  same organisation, plan, scope and rate-limit checks apply.

## Hosting and search engines

- **One instance by default.** SignalR and the sign-in rate limits are per instance; scaling out
  needs a backplane and a shared store, which waits for demand. A CDN in front carries most of
  the load for static files.
- **Real 404s and `noindex` by default.** The API knows the client's pages (`pages.ts`, built
  into `client-routes.json`), so unknown paths answer 404 instead of a soft 404. Only pages that
  opt in may be indexed. `robots.txt` blocks only `/api/`, so crawlers can see `noindex`.
- **Pre-rendering before server-side rendering.** Static HTML for public pages, cached by a CDN,
  is as fast as a page gets and keeps one .NET deployable; per-request rendering (Node, or a
  Blazor template) waits for public pages that change per request.

## Tests

- **Real PostgreSQL in tests** (Testcontainers), and the API driven over HTTP (Alba), so one test
  project covers both persistence options.
- **Endpoint security checked from metadata** (`EndpointSecurityTests`), so a new endpoint that
  forgets `[Authorize]`, a role or rate limiting fails a test.
- **Client tests fake the network (MSW),** not modules, so requests go through the real API
  client; unhandled requests fail.
- **End-to-end tests against the published app** with real email (Mailpit), in the installed
  Chrome, with a software or virtual authenticator for passkeys.
- **Organisations: the token names the tenant, checked on every request.** The access token's
  `org` claim is the tenant id, so Wolverine opens Marten sessions and EF Core DbContexts for it
  without a lookup, and every tab works in the same organisation. Membership is still checked
  when each token is validated (one indexed query), so a removed member or a deleted organisation
  loses access at once rather than when the token expires. Conjoined tenancy (a tenant id
  column), not a database per organisation, keeps one database and one deployable.

## Persistence and documentation

- **Marten and EF Core both** (December 2026), though each is about 2,000 lines to keep in step:
  the choice is much of what the template offers.
- **The generated app's docs aren't trimmed.** They cover only the chosen options, coding
  assistants read them in the repository, and the site is built from them; a leaner copy would
  be a second one to keep in step.
