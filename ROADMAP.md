# Roadmap

Where the LibreSharp SaaS Starter is heading. Suggestions are welcome as GitHub
issues.

## Principles

- **Free, open-source dependencies only.** The template exists to show a stack with no
  commercial licences, in the spirit of [LibreSharp](https://www.libresharp.org).
- **Few template options.** Each yes/no option doubles the combinations CI must build and test,
  so new options wait for real demand. Features that fit every project go in without an option.
- **Every combination is tested.** CI generates, builds and tests all option combinations
  against a real Postgres on every push.
- **Generated apps are the user's own.** No template branding in names, and nothing that only
  makes sense inside this repo.

## Goal

The goal of the next phases is a template that covers everything paid .NET starter kits sell,
on free, open-source packages, and that deploys to cheap hosting. No free template does this
today: PlatformPlatform has Stripe billing but deploys only to Azure, and fullstackhero has
billing records but no payment provider (see the
[template comparison](https://www.libresharp.org/templates/)).

## Shipped

- **Backend:** .NET 11, Wolverine HTTP endpoints in vertical slices, PostgreSQL via
  Marten (`--Persistence marten`, the default) or EF Core (`--Persistence efcore`).
- **Messaging:** cascaded messages, a transactional outbox and durable local queues
  (`TodoCompleted` handled in the background).
- **Event sourcing** (Marten): Todo event streams, Wolverine's aggregate handler workflow, inline
  snapshot projection.
- **Validation:** FluentValidation middleware returning `ProblemDetails`, shown in the UI.
- **Realtime:** SignalR through Wolverine's transport; every open tab updates, scoped to the
  signed-in user with accounts, or to their organisation with `saas`.
- **Accounts** (`--Auth identity`): JWT access tokens with rotating refresh tokens and reuse
  detection, email confirmation, settings, lockout, roles and an admin page, Google/GitHub
  sign-in and passkeys, per-user Todos, and a Development-only demo login.
- **Organisations** (`--Auth saas`): multi-tenancy with Wolverine, roles, invitations and a
  switcher.
- **Frontend:** React, Vite, TypeScript and Tailwind CSS, React Router and TanStack Query, with an
  API client generated from the OpenAPI document, and pre-rendered public pages. Single
  deployable: Kestrel serves the built client in production.
- **Tests** (`--IncludeTests true`): xUnit v3, Alba and Testcontainers against a real Postgres,
  covering the endpoints, auth, organisations, messaging, the event stream and SignalR; and
  Playwright end-to-end tests against the published app, with axe accessibility checks.
- **Security and accessibility:** reviewed against OWASP ASVS level 2 (`docs.app/asvs.md`), with
  security events in the logs; WCAG 2.2 AA on every page.
- **Documentation in every generated app:** a README covering running, layout, patterns,
  adding a feature, common tasks and deployment, tailored to the chosen options.
- **Requests to try in your IDE:** a `.http` file with the app's requests (login first with
  accounts), each reusing earlier responses such as the new Todo's id.
- **CI:** all 12 option combinations (8 before v0.4.0) on every push: build, tests, and a Production publish
  that is started and called; and known vulnerabilities in NuGet and npm packages, weekly too.

## Next

The road to 1.0. The big, breaking changes ship in 0.x releases first, each with its upgrade
guide, so any problems they cause can still be fixed with another 0.x release. 1.0 then changes
almost nothing: it's the promise, made once those releases have shown that the upgrade path works.

### The MCP server, second part (a later 0.x release, before v1.0.0)

What v0.12.0 and v0.13.0 left open. The endpoint's shape is a promise to every client that
connects, so these are settled before 1.0.

- [ ] **Tools, resources and prompts for an app's own features:** a documented pattern
      (`docs.app/integrations.md` has the first steps) for exposing a feature the way the
      Todos are: read tools and write tools apart, results small enough for a model to use,
      errors it can act on, and the same limits, plan checks and organisation scoping as the
      HTTP endpoints, since a tool is only another way in. Resources (a note by address)
      and prompts (ready-made requests) beside the tools.
- [ ] **Hairy Notes' tools** as the test: the app's own MCP tools, written on the template
      as an app would, so that whatever the template is missing shows up before 1.0. Fill
      in here which ones: for example search notes, read a note, add a note, tag it, and
      the daily summary.
- [ ] **What counts as the contract:** the path, the tool and argument names, the scopes and
      the shape of results, added to "what counts as breaking" in `versioning.md`, and a
      test that fails when a tool's name or arguments change.
- [ ] **Client ID Metadata Documents,** which the MCP specification now recommends over dynamic
      client registration. They need a fetch that can't be pointed at the app's own network.
- [ ] **A try with a real assistant** (Claude's custom connector, ChatGPT) against a deployed
      app, which can't be done from the tests.

### v0.14.0: the Critter Stack's next majors

- [ ] **WolverineFx 7 and Marten 10** (see "Upgrades to track") once they're released. No firm
      date; release candidates as of 8 December (Wolverine 7.0.0-rc.9,
      Marten 10.0.0-rc.6). Handlers
      already have separate chains, and query values that don't parse already answer 400 (both
      Wolverine 7's defaults).

### v1.0.0: stable

A promise rather than a feature: an app built on the template can keep taking new versions
without being rewritten. Nothing new goes in; fixes only.

- [ ] **A real app in production on the template,** upgraded from v0.9.0 through v0.11.0 (or
      later) with `upgrade-patch.sh` and the guides. The principle that items come from real use
      applies to 1.0 too: it's the evidence that the upgrade path works outside this repository.
      Started: `upgrade-patch.sh` has upgraded Hairy Notes (the test app) and it worked; what's
      left is the app in production, and an upgrade across v0.11.0.
- [x] **What "stable" means, written down** (`website/pages/upgrading/versioning.md`): semantic versioning for the
      template; what counts as a breaking change (setting names, endpoints and their bodies,
      message names, the folders and types the docs tell apps to use, database migrations); and
      that a breaking change comes in a major version, or a minor one with an upgrade guide and
      the old way kept working for one version where that's possible.
- [ ] **Housekeeping:** the `LibreSharp.` package ID prefix reserved on nuget.org, and
      `dotnet new search saas-starter` finding the template.
      Search: done, checked 10 December 2026 with a clean `DOTNET_CLI_HOME` (on a machine that
      already has the package installed it reports no match). Prefix: not reserved yet; apply by
      email to account@nuget.org, and tick this when nuget.org shows the package as verified.

Not for 1.0: a native mobile app (see "Decisions"), and the building blocks under "Wanted by
apps" other than translations, public content pages and the MCP server. They don't change what
apps already have, so they can come in 1.x as real apps need them.

## Released

Newest first. Every item in a released version is done; what is still to do is under "Backlog".

### v0.13.1: fixes from a code review (released 11 December 2026)

- [x] **Security:** a refresh token replaced moments earlier could restart a session after it had
      been ended; API keys worked while an admin had their creator locked; Google and GitHub
      sign-in passed its token in the URL; the ticket for linking one worked in any browser; and a
      webhook receiver's whole answer was read into memory.
- [x] **Billing:** a subscription Stripe marks `unpaid` kept the paid plan.
- [x] **PostgreSQL 19** in the compose files, tests and CI, with how to move an older database
      across (`deploy/README.md`).

### v0.13.0: Wolverine's preferred handler style (released 10 December 2026)

Works on the current WolverineFx 6, so it doesn't wait for the next majors. Also in it: the MCP
tool-call log (under v0.12.0).

- [x] **Wolverine's preferred handler style,** where it makes the code simpler (the page's
      preference, not a rule): `[Entity]` to load a single entity in the todo endpoints,
      `Validate()` methods for rules that need services, and storage actions
      (`Storage.Update()`, `Delete<T>`) returned instead of touching the session. The tutorial
      and `docs.app/extending.md` change with them. (Built 10 December 2026. `Update<T>` wasn't
      needed: a loaded record's changes are saved anyway, and Marten's Todos stay event sourced.)

### v0.12.0: the MCP server, first part: sign-in (released 10 December 2026)

Released with the sign-in, its security review's fixes and the switches to turn integrations off.
The tool-call log below is in v0.13.0; what was still open is under "Next", as the MCP server's
second part.

Where it stands: `/mcp` already exists (see "Integrations" under Released), with the Todos as
tools and API-key sign-in. This release adds what's missing, below.

How the OAuth part is chosen (nothing is decided yet):

- The template already has ASP.NET Core Identity, JWT access tokens signed by the app, rotating
  refresh tokens, sessions in Settings and API keys. Only free, open-source dependencies are
  allowed, which rules out Duende IdentityServer.
- Two options: build a small authorization server in the app (authorize, token and client
  registration endpoints, PKCE and the metadata documents MCP clients look for), reusing the
  app's own sign-in, tokens and sessions page; or use OpenIddict, the usual free library.
- Checked on 9 December 2026: the C# MCP SDK (2.4.1) covers only the resource-server half
  (protected-resource metadata, RFC 9728, and the 401 challenge); its sample uses a test
  authorization server and provides none. OpenIddict supports PKCE but has no dynamic client
  registration (its issue #2404 is open, with no release planned, and its maintainer calls
  DCR a security risk and recommends Client ID Metadata Documents), and it isn't known to cover
  those either. The MCP specification now makes DCR optional and deprecated, and Client ID
  Metadata Documents (CIMD) the recommended way; the authorization server MUST publish RFC 8414
  or OpenID Connect discovery metadata, and clients send the RFC 8707 `resource` parameter.
  So OpenIddict saves little here.
- **Decided (9 December 2026): the app's own small authorization server, modelled on OpenIddict,**
  so that moving to OpenIddict later, if third-party apps, command-line tools or several apps
  sharing one sign-in need its other grants, is a change of implementation, not of what clients
  see. Modelled on it means the same pieces under the same names: applications (clients),
  authorizations (what a person approved), tokens (each one stored, so it can be listed and
  revoked), scopes; the same endpoints (`/connect/authorize`, `/connect/token`,
  `/connect/revoke`, `/.well-known/oauth-authorization-server`); authorization code with PKCE
  (S256 only), refresh-token rotation, the `resource` parameter (RFC 8707) and the `iss`
  parameter (RFC 9207). Endpoints and token handling are not specific to MCP; MCP is the first
  client. Dynamic registration is built first, because it is what an AI assistant's connector
  uses today and it's safe to host (a stored client, redirect addresses checked, rate limited,
  capped); Client ID Metadata Documents come after, which need a fetch that can't be pointed at
  the app's own network. Tokens are opaque and stored as hashes (like API keys, and like
  OpenIddict's reference tokens), not JWTs, so a revoke takes effect at once and the API key checks
  (organisation, plan limits, scopes, rate limit) apply unchanged.
- Built (9 December 2026): the metadata documents, the 401 challenge, client registration, the
  authorize, token and revoke endpoints with PKCE and refresh-token rotation (a refresh token used
  twice revokes the connection), `/mcp` accepting the tokens with read and write scopes, the consent
  page (`/connect/authorize`) and Connected apps in Settings → Security, with tests on Marten and
  EF Core.

The endpoint's shape is a promise to every client that connects, so it's finished and settled
before 1.0. It's a release of its own because OAuth 2.1 is large, and so that Hairy Notes can
upgrade to v0.11.0 first and then write its tools on it.

- [x] **MCP server, sign-in** (`saas`), for Hairy Notes and the apps like it. `/mcp` exists
      (see "Integrations" under Released): the Todos as tools, over the official C# SDK, with an
      API key scoped to one organisation. An app whose users work through Claude or ChatGPT
      needs more than that, and the endpoint's shape is a promise to every client that connects,
      so it's settled before 1.0 (see `website/pages/upgrading/versioning.md`).
      - [x] **OAuth 2.1 with dynamic client registration,** so a connector is added by signing in
            and approving it, without pasting an API key. The token belongs to a person and one
            of their organisations, with scopes (read, write), and is listed in Settings next to
            their sessions, where it can be revoked. The API key keeps working for scripts.
            Moved here from "Needed by three to five of the apps".
      - [x] **The security review's fixes** (9 December 2026): connections end with a person's
            sessions (password change or reset, an admin's lock or End sessions, a stolen refresh
            token) through `IEndsWithSessions`; an admin-locked person can't approve or refresh;
            hourly pruning of expired tokens and of clients and approvals nobody completed; the
            client cap counts only clients nobody connected and clears the oldest at the cap; at
            most 50 connections a person; a token sent twice at once revokes; the consent page
            says the app's name isn't verified.
      - [x] **Switches to turn integrations off:** `PlanFeatures.Integrations` (API keys,
            webhooks, secrets and AI assistants), set per plan or organisation on the back
            office's Feature flags page, and an owner's "Allow AI assistants" in the organisation's
            settings, which closes `/mcp` and new connections at once.
      - [x] **A log of every tool call** (built 10 December 2026, for v0.13.0): who (the
            person, and the key or connected app), which tool, its arguments, whether it worked and
            how long it took, recorded by a filter on the MCP server and shown to owners and admins
            on the Integrations page; kept `Mcp:ToolCallDays` (90). The organisation audit log
            (under "Needed by three to five of the apps") stays where it is; this is its MCP half,
            so owners can see what an AI did.
### v0.11.0: ready for everyone (tagged 8 December 2026, never published)

Its release workflow failed, so it isn't on nuget.org: everything below was first published in
v0.12.0.

What apps outside English-speaking countries need from the start, what the first apps need
before the template promises not to change. WolverineFx 7 and Marten 10 moved to v0.14.0.

- [x] **Translations,** in the client (react-i18next) and the server (emails and notifications in
      the recipient's language and time zone), under "Wanted by apps". Moving every string of
      the UI into resource files after 1.0 would make one huge patch for every app; done before,
      apps start that way.
      - [x] The client: every text of the sign-in, account, organisation, billing, todo,
            notification and consent pages, and the app frames, in `locales/en.json`; a language
            switch (footer and Settings); dates and numbers in the chosen language; a test that
            every key the code uses exists; `docs.app/how-to/add-a-language.md`. The back office,
            Integrations and the starter terms and privacy pages stay English.
      - [x] The server: each user's language and time zone in Settings (saved in the
            preferences, the browser's time zone until they choose), the API's messages and
            emails, security notices and notifications in the right language (the request's for
            replies, the recipient's saved one for what the server writes in their name), the
            language sent with requests (`Accept-Language`), and `Locales/<language>.json`.
      - [x] Thai and Simplified Chinese come with the template (client and server), checked for
            matching keys and placeholders. Native speakers should still review them.
      - [x] Layout checked in Thai and Chinese on the public pages and the app frame (header,
            footer, language switch): nothing overflows.
- [x] **Public content pages (how-tos and a blog):** pages anyone can read without signing in,
      written as Markdown files rather than React components, with a title, date, description and
      author in front matter. Prerendered like the other public pages (`pages.ts`), listed on an
      index page with a link in the footer, with per-page meta tags and Open Graph tags, an RSS
      feed and entries in the sitemap. Hairy Notes needs a how-to section (sharing with a family,
      a team, work and school) and a blog post on tracking your goals for 2027, and keeping them
      on the app's own domain helps its search ranking. Before 1.0 so that the folder for the
      Markdown, the front matter and the page addresses are settled before apps depend on them.
- [x] **Wolverine best practices, the gaps** (checked against
      [wolverinefx.net/introduction/best-practices](https://wolverinefx.net/introduction/best-practices.html)):
      - [x] Publish from the handler or endpoint, not from services: `OrganisationAccess` takes
            `IMessageBus`, and `ApplicationUserManager` resolves it from `IServiceProvider`, which
            can see the wrong message context and skip the outbox. `OrganisationAccess` now takes
            the endpoint's bus as an argument; `ApplicationUserManager` stays (Identity's methods
            return an `IdentityResult`, so nothing can be handed back), with the reason in a comment.
      - [x] Handlers that can repeat safely: delivery is at-least-once, so a redelivery must not
            send a second email, notification or webhook. Check the Stripe webhook dedupes on the
            event ID, and use the inbox or logical deduplication where a handler can't be made
            idempotent. A test handles the same message twice.
      - [x] Owning the dead-letter queue: what to monitor and alert on, and how to replay, in
            `docs.app/observability.md` (`DeliverWithin` was not added: the docs tell owners to
            discard a late reminder instead of replaying it).
      - [x] Dependency outages: a circuit breaker or `Requeue().AndPauseProcessing` for the email,
            Stripe and storage handlers, so an outage doesn't burn through their retries.

### v0.10.1: a new default design, and fixes from the first app (released 1 December 2026)

An app built on v0.10.0 (Hairy Notes, the template's test app) showed that the default UI felt
packed, and found three things every app had to fix for itself.

- [x] **A new default design:** a sidebar (a top bar and menu on phones) instead of the header;
      Settings and the organisation in tabs, each its own URL; pages with one heading, width and
      spacing (`Page`), sections that lead with what's there and open forms from a button
      (`Reveal`); visible labels on every form; 40px controls on phones; a home page written for
      customers; and pricing that recommends a plan.
- [x] **Fix: `.gitignore` misses the published app's generated code.** `Internal/Generated/` has a
      slash in the middle, so git matches it only at the repository root, while `dotnet publish`
      writes to `src/<App>/Internal/Generated/`. Every generated app sees hundreds of untracked
      files after its first publish. Use `**/Internal/Generated/`. The template's own CI generates
      apps outside the repository, so it never shows.
- [x] **A CI workflow in generated apps:** `.github/workflows/ci.yml` that builds with warnings as
      errors, runs the client's build, tests and lint, the integration tests, and publishes and
      runs the app in Production for the end-to-end tests against Postgres and Mailpit, as the
      template's own CI does. Generated apps get only `dependabot.yml`, so every app writes this
      itself (Hairy Notes adapted the template's `ci.yml`).
- [x] **A display name separate from the project name:** `-n HairyNotes` makes the app's visible
      name "HairyNotes" too (page titles, header, Open Graph tags, the two-factor issuer, the
      email sender), since sourceName must be a valid C# identifier. Now `--DisplayName "Hairy
      Notes"` (`-D`) sets them all, and `.saas-starter.json` records it for upgrades.

### v0.10.0: foundations, security and accessibility (released 30 November 2026)

The changes that would break every app if they came after 1.0, and what apps that must pass a
security or accessibility review need from the start. WolverineFx 7 and Marten 10 were planned
here, but are still release candidates (30 November 2026), so they move to v0.14.0.

- [x] **Each handler of a message in its own chain** (`MultipleHandlerBehavior.Separated`), on
      Wolverine 6 already, so a feature's clean-up of a deleted account or organisation commits
      and retries on its own, and Wolverine 7 changes nothing here. It showed that a Marten
      handler's session can save only once (it records the message as handled):
      `LeaveOrganisationsOfDeletedAccountHandler`, which saves after each change through
      `IOrganisationStore`, now uses a scope of its own.
- [x] **xUnit v3 and Alba 9:** the test project's shape is part of what apps copy. xUnit v3 runs
      on Microsoft.Testing.Platform, which `global.json` (with the tests) opts `dotnet test` in
      to; the VSTest packages (the test SDK, the Visual Studio runner, coverlet) are gone; tests
      pass `TestContext.Current.CancellationToken` where they wait. The test project being a
      program showed that Wolverine found the app's code through the entry assembly: the app now
      names it (`opts.ApplicationAssembly`).
- [x] **The extension points** (under "Backlog"): swappable tenant resolution
      (`ITenantResolver`), room for other public pages (`ISitemapSource`, and app-mapped pages
      ahead of the React app's fallback), and one entitlement interface (`PlanFeatures.Add`,
      `PlanLimits.Add`). Libraries built on the template depend on these, so they belong in the
      stable surface rather than changing it later.
- [x] **A check that the upgrade works,** run by hand before a release:
      `scripts/check-upgrade.sh <persistence> <auth>` generates an app from the last release,
      adds that version's tutorial as the app's own feature, makes data, upgrades it with
      `upgrade-patch.sh` to the checkout (which now takes a template folder as a version), and
      checks it builds, keeps its data and passes its tests. Not in CI while no apps are built on
      the template yet; it can join CI before 1.0.
- [x] **A security review** (from v0.11.0): `docs.app/asvs.md` maps the app to OWASP ASVS 5.0.0
      level 2, every level 1 and 2 requirement met, partly met, left to the app, or not
      applicable, with why. What it found, fixed:
      - Passwords: 8 characters of any kind (Identity's default asked for 6 with upper case,
        digits and symbols), and not one of the 10,000 most common or made from the email or the
        app's name (`CommonPasswordValidator`, `Accounts:PasswordBlockedWords`).
      - Sessions: an absolute lifetime (`Jwt:SessionLifetimeDays`, 30), where refresh tokens used to
        slide for ever.
      - Two-factor codes work once, and recovery codes are longer (125 bits) and stored only as
        hashes.
      - Cookies: `__Secure-` names; HSTS for a year with subdomains; `base-uri 'none'`;
        `Cache-Control: no-store` on API responses; only HS256 accepted for access tokens; pages
        answer GET and HEAD only (TRACE answered 200); unparseable query values answer 400.
      - Security events in the logs: sign-ins, refusals (401/403 on sign-in, every 403, 429) and
        reused refresh tokens (`Security/SecurityEvents.cs`).
      - CI checks NuGet and npm packages for known vulnerabilities, on every push and weekly
        (`vulnerabilities.yml`), and `SECURITY.md` says how to report one.
- [x] **Accessibility** (from v0.11.0): WCAG 2.2 AA on every page, light and dark, checked by
      axe in the end-to-end tests (`accessibility.spec.ts`), with the keyboard use of the header
      and its menus. It found the avatars' initials and links in text that relied on colour
      alone; a skip link now leads past the header.
- [x] **Package updates:** WolverineFx 6.66, Marten 9.64, and Node.js 26 (the current LTS) in CI.
- [x] **Documentation reviewed:** every file path, setting, endpoint and code name in the app's
      docs checked against apps generated in all six combinations, and each page against the code;
      what was wrong for some options, or out of date, fixed. The site opens the guide with
      **Generate an app** (every option, with a card per `--Auth` choice), "A generated app" no
      longer repeats the README's app-only sections, **Add a feature** is a how-to rather than a
      checklist, and the conversion of the template's conditions no longer repeats paragraphs in
      every box.
- [x] **Upgrade guides start here:** the v0.8.0 and v0.9.0 guides are gone, as no apps were built
      on those versions; their release notes remain.

### v0.9.0: documentation (released 30 November 2026)

The generated app's docs, online and in more depth, and a way to upgrade an app. An app can't take
a newer template with `git pull`, so upgrading needs to be documented as carefully as the
features.

- [x] **A documentation site** ([www.libresharp.org/saas-starter](https://www.libresharp.org/saas-starter/),
      VitePress on GitHub Pages, `website/`), built from the generated app's docs so there's one
      source. One page covers every option: the template's conditions become labels on list
      items and table rows, tabs on code blocks that differ, and titled boxes for the rest. A
      copy per released version (`/v0.8.0/`) and `latest/`, published when a version is tagged
      (`docs.yml`). CI tests the conversion and builds the site.
- [x] **Upgrading an app:** `upgrade-patch.sh` generates the app at both versions with its name
      and options and writes the difference as a patch, applied with `git apply -3` so the app's
      own changes stay; a guide per version on settings, migrations and code changes, starting
      with v0.8.0. Writing the guide is now part of releasing.
- [x] **The template version an app came from,** with its name and options, recorded in the
      app's `.saas-starter.json` (the version is stamped when the package is packed), so
      `upgrade-patch.sh 0.10.0` at the app's root is all an upgrade needs.
- [x] **A tutorial** (`docs.app/tutorial.md`): a Contacts feature end to end: data with Marten
      or EF Core, endpoints and validation, a background handler, live updates over SignalR,
      deleting the data with its owner, the React page, and API and client tests. CI applies its
      code to a generated app in all six combinations and builds and tests it
      (`scripts/check-tutorial.sh`), so it can't drift from the template. "Add a feature" is now
      the short checklist. The SignalR group names moved from the Todos to
      `Realtime/RealtimeGroups.cs`, so a feature doesn't depend on another to send live updates.
- [x] **Fixed: `npm run gen:api` broke the client's build** in apps without organisations: the
      client called endpoints those apps don't have (the token refresh without accounts, the
      organisation export without organisations), which only compiled against the template's
      full API types. Found by the tutorial's check, which regenerates them.
- [x] **Reference** (`docs.app/reference/`): every configuration setting with its default, every
      HTTP endpoint and who can call it, and every message handler and browser message, generated
      from the source and its comments by `scripts/generate-reference.sh`, with template
      conditions so each app lists only its own. CI fails when they're out of date.
- [x] **Concepts,** in the guides where they're used: how messages are delivered (Architecture),
      the token lifecycle (Accounts), tenancy through messages (Architecture), and plans and
      entitlements (Plans, trials and limits).
- [x] **Troubleshooting** (`docs.app/troubleshooting.md`): starting it (no database, ports in
      use, a missing EF Core migration, an old Node.js), development (the API not running for the
      dev server or `gen:api`, unconfirmed emails without Mailpit, restarting after new
      endpoints) and production (unpublished code, missing settings, emails, a reverse proxy),
      each with the message it prints, reproduced.
- [x] **`llms.txt` for the docs site** (`vitepress-plugin-llms`): `llms.txt`, `llms-full.txt`,
      and a Markdown copy of every page, so AI coding assistants can read the documentation.
- [x] **Screenshots** of a generated app, light and dark, in the README, on the site's Features
      page and on nuget.org (`website/pages/public/screenshots/`). Taking them showed the header's
      organisation switcher collapsing to its arrow, with no name: fixed.
- [x] **"Edit this page on GitHub" links** on the site, to each page's source (the app's docs
      are in `docs.app/`), and a weekly check of the docs' web links with lychee (`links.yml`).

Not doing: making the app's own docs leaner. They cover only the options the app was created
with, coding assistants read them in the repository, and the site is built from them; trimming
them would mean keeping two copies in step.

### v0.8.0: two-factor authentication and account security (released 29 November 2026)

For people who sign in with a password or Google/GitHub; passkeys are already two factors.

- [x] **An authenticator app** (TOTP, ASP.NET Core Identity's own support): set up in Settings
      with a QR code (drawn in the browser by `uqr`, MIT, no dependencies) or the key as text,
      confirmed with one code.
- [x] **Ten recovery codes**, each usable once, shown once with Copy and Download; new ones on
      request; a warning when three or fewer are left.
- [x] **A code step at sign-in** after the password or Google/GitHub: an encrypted ticket valid
      for five minutes and tied to the security stamp, then `POST /api/auth/two-factor` with a
      code or a recovery code. Wrong codes count towards the lockout.
- [x] **Turning it off or new recovery codes need a current code.**
- [x] **The back office:** a 2FA badge on each user, and **Turn off two-factor** for someone who
      lost their phone and their codes, in the audit log.
- [x] **`Accounts:RequireTwoFactorForAdmins`:** admins without it (or passkeys only) get no Admin
      role in their tokens, and `/admin` sends them to Settings.
- [x] **Marten's user store** keeps the key and the recovery codes on the user document; EF Core
      uses Identity's `AspNetUserTokens`, so no migration.
- [x] **Security emails** when the password is changed or reset, the email changes (to the old
      address), two-factor is turned on or off (also by an admin), recovery codes are replaced, or a
      passkey or Google/GitHub sign-in is added or removed, a recovery code is used (with how many
      are left), or the account is locked after wrong guesses; always sent, with what to do if it
      wasn't them.
- [x] **Sessions in Settings:** each signed-in device (browser and system, started, last active,
      "This device"), signing one out, or every other; a session ID kept across token rotation
      and carried in the access token (`sid`). Migration `AddSessions`.
- [x] **Organisations can require two-factor** (`saas`): an owner's setting (they must have it
      first); members without it lose access at once (a `tfa` claim, so no extra query), the
      switcher marks the organisation, and the members list shows who has it. Migration
      `AddOrganisationTwoFactor`.
- [x] **An email for sign-ins from new devices:** a device is known by an encrypted cookie set at
      sign-in and registration (not by its User-Agent, which many computers share).
- [x] **Confirming it's you:** changing the email or deleting the account needs the password and,
      with two-factor on, a code; wrong ones count towards the lockout. Accounts without a password
      type their email to delete.
- [x] **Breached passwords refused** (`Accounts:RejectBreachedPasswords`, off by default): Have I
      Been Pwned's range API, sending only five characters of the SHA-1 hash, with padding; accepted
      if the service doesn't answer.
- [x] **Tests:** API tests that work codes out as an app does (setup, sign-in, recovery codes,
      lockout, tickets, turning it off, the admin action and requirement, the data export);
      client tests for the code step, Settings and the back office.
- [x] **Logos in the back office's organisation lists**, and on its organisation page.
- [x] **Marketing email opt-in:** an unticked "Send me product news" checkbox at
      sign-up, separate from accepting the terms; an on/off switch in Settings → Preferences;
      the choice and when it was made kept in `UserPreferences`, so it's in the data export.
      limits to.
- [x] **Documented seams:** `docs/extending.md` in the generated app, on where an app or
      library adds endpoints, messages, data, settings, Settings sections, admin pages and pages,

### v0.7.0: consent, terms and preferences (released 29 November 2026)

Most apps add Google Analytics, Datadog or Rollbar. The app stores nothing that needs consent,
so it shows no banner until one of those is added.

- [x] **Google Tag Manager as the one switch** (`Analytics:GoogleTagManagerId`): no vendor SDK in
      the template. Tools are tags, and Tag Manager loads only after consent.
- [x] **A banner** with Accept all, Reject all (equally prominent) and Choose (Necessary,
      Analytics, Marketing), shown only when a container is set, so a new app still shows none;
      **Cookie settings** in the footer to change the choice later.
- [x] **The choice in a first-party cookie** with the policy's version
      (`Analytics:ConsentVersion`), so changing the policy asks again; passed to Tag Manager with
      Consent Mode v2.
- [x] **Saved in the user's preferences** (with accounts), so other devices don't ask again and
      there's a record of what each person agreed to; in the data export.
- [x] **`UserPreferences`:** one record per user, stored as JSON (Marten document, or a `jsonb`
      column with EF Core), so adding a preference needs no migration; read with
      `GET /api/account/preferences`, exported and deleted with the account.
- [x] **CSP from configuration:** `Analytics:ConnectOrigins` and `Analytics:ScriptOrigins`,
      checked at startup, kept apart so broad data origins never allow scripts.
- [x] **`docs/analytics.md`:** Google Analytics 4 with Consent Mode, Datadog RUM and Rollbar, their
      CSP origins and categories, what the CSP blocks in Tag Manager, and why server-side
      telemetry needs no consent.
- [x] **Tests:** API tests for the settings, the CSP and saving the choice; unit tests for the
      banner, Tag Manager and syncing with the account.
- [x] **Versioned terms and privacy policy** (moved here from "Wanted by apps"): footer links,
      an "I agree" checkbox at sign-up checked by the API, the accepted version on record in the
      user's preferences, and a prompt after sign-in for anyone who hasn't accepted the current
      version (Google/GitHub sign-ups, invited people, older versions).
- [x] **A theme switch** (System, Light, Dark; from "Frontend quality"), remembered by the browser
      and saved in the user's preferences, with no flash on pre-rendered pages.
- [x] **A Preferences section in Settings:** the theme, the cookie choice with Cookie settings,
      and the date the terms were accepted.

### v0.6.0: file storage, pictures and Aspire (released 29 November 2026)


- [x] **File storage** behind one `IFileStorage` interface (signed upload and download URLs,
      save, open, info, delete), in every app and chosen in configuration (`Storage:Provider`)
      rather than by a template option, so CI stays at 12 combinations. Three implementations:
      - **Local disk** (the default): no extra service, suits a single VPS. The app signs its own
        URLs with Data Protection and serves them at `/api/files`; downloads are sandboxed
        (`default-src 'none'; sandbox`) and only raster pictures show inline, so an uploaded page
        or SVG can't run as the app. `deploy/` keeps files on a volume.
      - **S3-compatible** (`AWSSDK.S3`, Apache-2.0, with a custom endpoint): AWS S3, Cloudflare
        R2, Backblaze B2, Wasabi, Hetzner, DigitalOcean Spaces and others; Google Cloud Storage
        through its S3-compatible XML API with HMAC keys; and self-hosted SeaweedFS, Garage, Ceph
        RGW or RustFS. The SDK's default checksums are off (`WHEN_REQUIRED`).
      - **Azure Blob Storage** (`Azure.Storage.Blobs`, MIT), with SAS URLs.

      One contract test suite runs against all three: local through the app, S3 against SeaweedFS
      (Apache-2.0) and Azure against Azurite (MIT) in Testcontainers; `docker compose --profile
      storage` starts both for development. Not MinIO: its community edition stopped publishing
      images in October 2025 and went into maintenance mode that December. The store's origin is
      added to the Content-Security-Policy.
- [x] **Profile and organisation images,** the first feature built on `IFileStorage`: a picture in
      Settings (accounts) and an organisation logo for owners and admins (`saas`), shown in the
      header's user menu, the organisation switcher, member lists and the admin users page.
      Without an upload, a user's picture comes from [Gravatar](https://gravatar.com) by the
      SHA-256 hash of their email (`d=404`), then initials; organisations fall back to initials.
      `Pictures:Gravatar=true` turns Gravatar on (off by default since the v0.6.0 review: it
      shares data with a third party), and the Content-Security-Policy allows its image host
      only when it's on; the docs say what it shares. Decided while building it:
      - **The browser crops and resizes** (centre square, 256 × 256, WebP or PNG with a canvas),
        not the server. The free .NET image libraries either need native binaries in the container
        (SkiaSharp, Magick.NET, NetVips) or aren't free for larger companies (ImageSharp's split
        licence). The server checks the bytes are a PNG, JPEG or WebP of at most 512 KB and 1024
        pixels a side by reading the header (`ImageFiles`), with no image library.
      - **Pictures upload through the app,** not a signed URL: they're small, the check happens in
        the same request, and S3 or Azure buckets need no CORS rule for them.
      - **Served by the app** at `/media/{key}`, from any provider, with a new random key per
        upload and a one-year immutable cache lifetime. Outside `/api/` (moved there in the
        v0.6.0 review), so a CDN caches it and the refresh cookie isn't sent with it.
      - **Clean-up** (after the v0.6.0 review): a replaced picture is deleted once nothing uses it,
        and each new one is checked again 10 minutes later, so racing uploads leave nothing
        behind; a failed save deletes its file at once. A deleted account's or organisation's
        files go through `DeleteStoredFiles`, a message of its own, so a storage outage can't
        stop the rest of the deletion. Uploads are rate limited per user.
- [x] **`--Aspire true`**, off by default: adds an Aspire AppHost (Aspire 17, MIT;
      `src/ApiHost.AppHost`), so `dotnet run --project src/ApiHost.AppHost` starts PostgreSQL
      (data in a volume, fixed development password), Mailpit with accounts, the API and the Vite
      dev server on their usual ports, with the Aspire dashboard showing logs, traces and metrics.
      No ServiceDefaults project: the app already has its own OpenTelemetry and health checks, and
      exports to the `OTEL_EXPORTER_OTLP_ENDPOINT` Aspire sets. Docker Compose stays the default
      for development and production. CI builds the AppHost for all six Persistence and Auth
      choices, without rerunning the test suites; the package check covers it too.
- [x] **File attachments on Todos** (every app), so the signed-URL API has a real user (from the
      v0.6.0 review): start an upload (room and size checked), `PUT` to the signed URL, finish
      with an encrypted upload token (stored size checked again); abandoned uploads deleted by a
      scheduled check; downloads by a 5-minute link. EF Core keeps them in a `TodoAttachments`
      table, Marten in the Todo's events. Signed downloads became attachments on every provider
      (`Content-Disposition` signed into S3 and Azure URLs), as review found S3 and Azure
      downloads opened HTML and SVG files as pages. Storage per organisation counting towards
      plan limits is still to come.
- [x] **Keep the session across reloads and tabs:** the browser's refresh token is in an
      HttpOnly, `SameSite=Strict` cookie (asked for with the `X-Refresh-Token-Cookie` header,
      which also guards against CSRF); other apps still get it in the body. A 30-second grace
      period on reuse, Web Locks and a `BroadcastChannel` between tabs, and each tab asks to stay
      in its own organisation when refreshing. (A first version kept the refresh token in
      `sessionStorage`; review found that a duplicated tab tripped reuse detection and signed the
      user out everywhere, and that injected scripts could read it. It was replaced before
      release.)

### v0.5.0: building blocks most SaaS apps need (released 28 November 2026)

No new options: each goes inside `--Auth identity` or `saas`, wherever it makes sense.

- [x] **API keys per organisation** (`saas`): create, name, revoke and rotate (the old key works
      for a day); stored hashed; read or read-and-write scope; rate limited per key; kept to the
      paths they're for (`ApiKeys:AllowedPaths`).
- [x] **Outgoing webhooks** (`saas`): organisations subscribe URLs to events. Each delivery is
      signed the Standard Webhooks way, sent from a durable Wolverine queue with retries, and
      logged with its response, so owners see failures, resend and send test events. Never to
      private networks in production.
- [x] **Notifications** (accounts): a list under a bell in the header, pushed through the SignalR
      transport (now one connection per tab, shared by the whole page), and emailed, with email
      choices in Settings and a one-click unsubscribe link (RFC 8058).
- [x] **An MCP endpoint** (`saas`): the Todos as MCP tools with the official C# MCP SDK
      (Apache-2.0), authenticated with an API key and scoped to its organisation.
- [x] **Encrypted secrets per organisation** (`saas`), for customers' own API keys and OAuth
      tokens, encrypted with ASP.NET Core Data Protection.
- [x] **Personal data export** (accounts): "Download your data" in Settings, and organisation
      data for owners (`saas`), each feature adding its section.
- [x] **Incoming webhooks, as a pattern** (`saas`): a signed endpoint for any Standard Webhooks
      provider that stores each event once and hands it to a durable message; Stripe's billing
      webhooks remain the worked example for providers that sign differently.

### v0.4.1: billing and a full back office (released 27 November 2026)

Billing, inside `--Auth saas` (no new options):

- [x] **Stripe subscriptions:** Checkout and the customer portal, with Stripe webhooks turned
      into durable Wolverine messages (the outbox makes webhook handling reliable).
      [Stripe.net](https://github.com/stripe/stripe-dotnet) is open source (Apache-2.0); Stripe
      itself charges fees. Keep payments behind an interface so others can add Paddle or Lemon
      Squeezy, which handle sales tax and VAT.
- [x] **A plan catalogue:** plans, prices per currency, limits and features defined in one place.
      Each plan has a version, so existing customers keep their price when plans change
      ("grandfathering"). The pricing page is generated from it.
- [x] **Free plans and trials:** a free plan is a plan with a price of zero. Trials include a
      "reverse trial": a new organisation starts on the top plan for 14 days, then drops to the
      free plan unless it upgrades.
- [x] **Entitlements and plan limits,** enforced per organisation through one check: "can this
      organisation use feature X?" and "how much of limit Y is left?". Wolverine middleware uses
      it on commands, and the React client uses it to show or hide features and upgrade prompts.
      Built on [Microsoft.FeatureManagement](https://github.com/microsoft/FeatureManagement-Dotnet)
      (MIT), so feature flags and plan features are the same thing.
- [x] **Usage counters** per organisation per billing period, for limits such as "100 items" or
      "50 AI credits a month", with a warning at 80% and a stop at 100%.
- [x] **Downgrades never delete data:** anything over a limit stays but becomes read-only until
      the organisation is back under the limit, and paid features switch off.
- [x] **A local copy of billing state** (customer, subscription, plan, invoices), kept in step by
      Stripe webhooks, so the app and the back office never call Stripe to answer "which plan is
      this organisation on?".

Admin back office. The admin page manages users only today; the bar for a full back office is
the one in the [template comparison](https://www.libresharp.org/templates/) (PlatformPlatform:
revenue, accounts, users, invoices and feature flags):

- [x] **Dashboard:** sign-ups (as new organisations: every new account gets one), active organisations, monthly recurring revenue, trials ending and
      failed payments.
- [x] **Organisations:** search; members; plan; usage against limits; invoices; extend a trial or
      give a plan for free; suspend and delete; internal notes.
- [x] **Users:** as today, plus each user's organisations, ending their sessions, and resending
      the confirmation email.
- [x] **Subscriptions and invoices:** read-only, with links to the Stripe dashboard. Refunds stay
      in Stripe.
- [x] **Feature flags:** turn features on globally, per plan or per organisation.
- [x] **Audit log:** every admin action (who changed what, and when). Needed before "sign in as a
      user" is ever added.
- [x] **Failed messages:** view and replay Wolverine's dead-letter queue, such as an email that
      failed or a Stripe webhook that errored. JasperFx sells monitoring tooling for this; a small
      free page fits this template's purpose.

Frontend:

- [x] **UI components:** [shadcn/ui](https://ui.shadcn.com/) (MIT), installed in v0.4.1 so the
      billing and back-office screens are built with it.
- [x] **Every page on shadcn/ui**, with **dark mode** that follows the operating system's
      setting (no script, so pre-rendered pages show the right colours at once). A switch to
      choose light or dark came in v0.7.0.

### v0.4.0: organisations (`--Auth none|identity|saas`) (released 27 November 2026)

First the groundwork, while there are few pages and 8 combinations, not 12:

- [x] **Persistence code in separate files per option,** not inline `#if (IsMarten)` blocks
      (`CreateTodo.cs` had four variants), so features stay readable at 12 combinations:
      `<Name>.Marten.cs` and `<Name>.EfCore.cs`, renamed to `<Name>.cs` in generated apps.
- [x] **Account endpoints as features:** `Features/Auth`, `Features/Account` and
      `Features/Admin` (and later `Features/Organisations`), keeping `Identity/` for what they
      share, to match the vertical slices the template teaches and the client's features.
- [x] **Pre-render the public pages** with React Router's framework mode (`ssr: false` and a
      `prerender` list): real HTML at build time for `/` (and later the SaaS landing and pricing
      pages), served as static files by the API and cacheable by a CDN such as Cloudflare; the
      signed-in app stays a single-page app. Still one deployable, with no Node server. See
      "Rendering" under Decisions. The Content-Security-Policy allows the build's inline
      start-up scripts by their hashes, not with `'unsafe-inline'`.

Then the option:

- [x] **Replace `--Identity true|false` with `--Auth none|identity|saas`.** That gives
      2 × 3 × 2 = 12 CI combinations, instead of doubling for each new yes/no option. `saas`
      supports both Marten and EF Core.
- [x] **Organisations (multi-tenancy)** in `saas`: each new account gets its own organisation,
      and a user can create more or be invited into others, with a switcher in the header. The
      access token carries the current organisation (checked against membership when issued;
      switching issues new tokens), and Wolverine reads the tenant ID from that claim and carries
      it through messages. Data is kept apart by Marten's conjoined multi-tenancy or an EF Core
      global query filter, so a forgotten filter can't leak another organisation's data. Todos
      and their realtime updates belong to the organisation.
- [x] **Organisation roles:** Owner, Admin and Member. Owners and admins invite and remove
      members; only owners rename or delete the organisation and change who is an owner; there is
      always at least one owner.
- [x] **Team invitations** by email, to existing users and to new ones (who create an account
      from the invitation).

### v0.3.1: quick wins (released 27 November 2026)

From an architecture and SEO review after v0.3.0 (November 2026).

- [x] **Errors as `ProblemDetails`:** `AddProblemDetails()` and `UseExceptionHandler()`, so an
      unhandled error in production returns a `ProblemDetails` body (with the trace ID, to match
      a user's report to the logs) rather than an empty 500.
- [x] **Lazy-loaded routes:** the client was one bundle of about 445 kB (133 kB gzipped),
      including the admin page, settings and SignalR, even for a visitor on the home page. Each
      page now loads when first visited; the first download is 374 kB (115 kB gzipped), most of
      it React itself.
- [x] **Page metadata:** a meta description, Open Graph and Twitter tags, a canonical link and
      `theme-color` in `index.html`, and per-page titles and descriptions with React 19's
      built-in `<title>`/`<meta>` support (no library).
- [x] **`robots.txt` and `sitemap.xml`:** everything may be crawled except `/api/` (blocking the
      private pages would stop crawlers seeing their `noindex`); the sitemap lists the pages
      marked `index` in `routes.ts`.
- [x] **`noindex` on pages that shouldn't be in search results:** login, register, the email-link
      pages, settings and admin.
- [x] **Real 404s:** unknown URLs return the app's HTML with status 200, which search engines treat
      as duplicate "soft 404" pages. Answer 404 for paths that aren't client routes (and add
      `noindex` to the not-found page).
- [x] **Say plainly that the app runs as one instance,** and what scaling out would need: today
      SignalR only reaches browsers connected to the instance that sent the message, and the
      sign-in rate limits are counted per instance. (Scheduled messages and the outbox already
      coordinate through the database.)
- [x] **Cloudflare in front, documented:** caching rules (cache the built assets and public pages,
      bypass `/api/`), "Full (strict)" TLS to Caddy, and Caddy trusting Cloudflare's addresses
      so the app sees each visitor's real IP. Without that, the sign-in rate limits count per
      Cloudflare server instead of per visitor.
- [x] **Record in `decisions.md`** that creating a user and storing its confirmation email aren't
      one transaction: a crash in between leaves an account without the email, which the user
      recovers with "Send the confirmation email again".

### v0.3.0 wrap-up: documentation and test coverage

- [x] **Security section in the generated README:** every security measure described (sign-in,
      tokens, emails, lockout, rate limits, headers, roles, data protection, deployment) without
      details that would help an attacker, such as exact thresholds that aren't configurable.
- [x] **Template README brought fully up to date** with v0.3 (features, options, configuration,
      known limitations), and the NuGet readme to match.
- [x] **Backend test audit:** a test for every endpoint and every rule (success, validation,
      401/403/404, rate limiting, emails sent, lockout, roles, external sign-in, passkeys),
      in both persistence options; fill the gaps found. `EndpointSecurityTests` also checks
      every endpoint's metadata, so a new one that forgets `[Authorize]`, the Admin role or rate
      limiting fails. Not covered: the SMTP sender against a real server (checked by hand with
      Mailpit) and the provider round trip for Google/GitHub (needs real accounts).
- [x] **Frontend unit tests:** Vitest and React Testing Library for the auth, account, admin and
      Todo components and hooks (forms, error and notice messages, route guards, passkey and
      external sign-in pages), run in CI for every combination.
- [x] **End-to-end tests:** Playwright in CI against the published app and Mailpit: register,
      confirm by email, log in, Todos with realtime updates, settings, admin page, lockout.
      Passkeys with Chrome's virtual authenticator.

- [x] **A `docs/` folder in generated apps:** the README slimmed to an overview, with
      architecture, accounts, security, testing, observability and deployment pages and how-to
      guides, each included only when it matches the app's options.
- [x] **Contributor docs** in this repository's `docs/`: `CONTRIBUTING.md` (layout, conditional
      code, testing a change with `scripts/test-combination.sh`, regenerating the API types,
      EF Core migrations), `releasing.md` and `decisions.md`. CI now also checks that the
      packed template generates the same projects as this folder.

### v0.3.0: better accounts (released 27 November 2026)

- [x] **Email:** confirmation (required to log in), confirmed email changes and password reset,
      sent through the Wolverine outbox so no email is lost on a restart, with the one-time
      token created when the email is sent so it's never stored.
      [MailKit](https://github.com/jstedfast/MailKit) (MIT) to send, and
      [Mailpit](https://github.com/axllent/mailpit) (MIT) in `docker-compose` to catch emails in
      development. Invitations come with the admin page.
- [x] **Roles and a small admin page:** list and search users, lock and unlock accounts, change
      roles (a fixed list in `AppRoles`, seeded to the role table), and invite people by email.
      The first admins come from `Accounts:AdminEmails`; `Accounts:AllowRegistration=false`
      makes accounts invitation-only. Marten's user store gained `IUserRoleStore`, so both
      persistence options use `UserManager`'s role methods.
- [x] **External sign-in** with Google and GitHub (Microsoft's Google handler, MIT, and
      AspNet.Security.OAuth.GitHub, Apache-2.0), each on only when configured. Only verified
      emails sign in or link (GitHub's primary email is checked against its email list); an
      unconfirmed account with that email loses its password first (pre-hijacking). The SPA
      gets a refresh token in the URL fragment and rotates it at once. Marten's user store
      gained `IUserLoginStore`.
- [x] **Passkeys** with ASP.NET Core Identity (added in .NET 10): `IPasskeyHandler` used
      directly, without SignInManager's cookie, by encrypting the ceremony state for the client.
      Add, rename and remove in Settings; log in with discoverable credentials. EF Core moves to
      Identity schema version 3 (an `AddPasskeys` migration); Marten's user store gained
      `IUserPasskeyStore`. Tests use a software authenticator, so Identity's real signature,
      challenge, origin and counter checks run.
- [x] **Account lockout** after repeated failed logins: Identity's own lockout (5 attempts,
      15 minutes) through `SignInManager.CheckPasswordSignInAsync`; refresh tokens stop working
      while locked, and a password reset lifts it.

### v0.2.0: production-ready basics (released 26 November 2026)

- [x] **App shell:** header navigation with a user menu, a public home page and a footer.
- [x] **Account settings** (Identity): change email and display name, change password, delete
      account (with an `AccountDeleted` message features handle to delete their data), and
      forgot/reset password by email.
- [x] **Container publishing and cheap hosting:** `dotnet publish /t:PublishContainer`, a
      production `docker-compose` with Postgres and [Caddy](https://caddyserver.com/)
      (Apache-2.0) for automatic HTTPS, and a deployment guide for a small VPS (`deploy/`). CI
      builds the image for every combination.
- [x] **Health checks:** `/health/live` and `/health/ready` (with a Postgres check,
      `AspNetCore.HealthChecks.NpgSql`, Apache-2.0); CI checks `/health/ready` on every published
      combination.
- [x] **OpenTelemetry** (Apache-2.0) traces, metrics and logs from ASP.NET Core, HTTP clients,
      Npgsql, Wolverine and Marten, exported over OTLP only when `OTEL_EXPORTER_OTLP_ENDPOINT` is
      set; an optional Aspire dashboard in `docker-compose` (`--profile observability`).
- [x] **Persist ASP.NET Core Data Protection keys to Postgres,** so tokens survive container
      restarts and work with more than one instance (EF Core: Microsoft's package; Marten: a
      small `IXmlRepository` storing documents).
- [x] **Hardening:** rate limiting on the auth endpoints (built-in rate limiter, 10 a minute per
      client IP) and security headers (Content-Security-Policy, nosniff, frame and referrer
      policies, HSTS in production).
- [x] **API reference page** in Development with [Scalar](https://scalar.com/) (MIT) at
      `/scalar`, serving its scripts from the app rather than a CDN.
- [x] **Scheduled message example:** "Remind me…" on a Todo schedules a durable Wolverine message
      that pushes a reminder to the browser when due, unless the Todo was completed.
- [x] **Generated-app housekeeping:** an `AGENTS.md`/`CLAUDE.md` describing the app's patterns
      for AI coding assistants, Dependabot config (grouped updates), central package management
      (`Directory.Packages.props`), and the free Meziantou.Analyzer (0 warnings).

### After v0.1.0: frontend

- [x] **TanStack Query** for data fetching and caching; SignalR messages invalidate the cache,
      and logout clears it.
- [x] **React Router** (v8) for real URLs on the login, register and Todo pages.

### v0.1.0 on nuget.org (released 26 November 2026)

- [x] **Pre-generated Wolverine code for production:** `dotnet publish` runs `codegen write`
      and Production loads the result (`TypeLoadMode.Static`), so no code is compiled at
      runtime and missing code fails at startup. CI publishes every combination and runs it in
      Production. (Development still compiles at runtime, so the Roslyn package and the EF Core
      option's `Microsoft.CodeAnalysis` pin stay.)
- [x] **NuGet readme** (`nuget/README.md`, packed as `PackageReadmeFile`) written for people
      browsing nuget.org.
- [x] **Publish from CI** when a `v*` tag is pushed (`release.yml`): runs the full CI matrix,
      then publishes with nuget.org Trusted Publishing (no stored API key) and creates a GitHub
      release.
- [x] **One-time nuget.org setup:** a Trusted Publishing policy for `release.yml`, and the
      `NUGET_USER` repository variable. See "Releasing" in the README.
- [x] **Tag `v0.1.0`:** published as
      [LibreSharp.Templates.WolverineFxReact](https://www.nuget.org/packages/LibreSharp.Templates.WolverineFxReact).
- [x] **Confirm every dependency's licence:** all MIT, Apache-2.0 or PostgreSQL (checked
      November 2026). `Marten.AspNetIdentity` states MIT only in its GitHub repo, not in its
      package metadata, so licence scanners report it as unlicensed; worth raising with its author.
- [x] **List the template** on the [LibreSharp site](https://www.libresharp.org/templates/#libresharp-saas-starter)
      (26 November 2026).
- [x] ~~**List the template** in the `dotnet/templating` wiki's list of available templates.~~
      Dropped (28 November 2026): only Microsoft's maintainers can edit that wiki, and
      `dotnet/templating` has moved into `dotnet/sdk`, which closes requests to be listed as not
      actionable. `dotnet new search` is the way people find templates now.

## Backlog

Nothing here is scheduled. Items go in one at a time, in the order that real apps built on the
template need them, and are taken from that real use rather than designed in advance.

### Housekeeping

- [ ] **Reserve the `LibreSharp.` ID prefix** on nuget.org, so its
      packages show as verified (not yet, as of 30 November 2026).
- [ ] **Check `dotnet new search saas-starter` finds the template.** nuget.org lists 0.4.1 as a
      template package, but on 28 November 2026 the search's index didn't have it yet.
      Still not found on 30 November 2026.

### Later building blocks

- [ ] **Audit log for organisations:** what members did (keys created, webhooks changed, members
      removed), for owners, alongside the back office's audit log.
- [ ] **Webhooks that switch themselves off** after failing for days, with an email to owners.
- [ ] **API keys for `--Auth identity`**, belonging to a user rather than an organisation.
- [ ] **Storage per organisation counted towards plan limits** (`saas`), now that attachments
      check each file's size after a signed upload.
- [ ] **Interactive cropping** of pictures (choosing which part to keep), if users ask: today the
      centre square is used.
- [ ] **Recent security activity** in Settings: the security emails' events (sign-ins from new
      devices, password and two-factor changes, lockouts) as a list the user can check.

### Wanted by apps planned on the template (reviewed November 2026)

A review of about a dozen SaaS apps planned on this template, for what several of them need that
the template doesn't have yet. The apps: a directory builder, a job board, property listing sites,
a club and community platform, a car enthusiast network, a lean CRM, an AI inbox and an AI lead
responder for small businesses, team tools (one-to-ones, retrospectives, OKRs), an exam practice
engine and a family planner. Several launch in Thailand first.

The rule under "Later building blocks" still holds: each item goes in when the first real app
needs it, and is taken from that app. This list is the likely order, most-needed first.

Needed by six or more of the apps:

- [ ] **AI, metered per organisation:** a chat client behind Microsoft.Extensions.AI's
      `IChatClient` (MIT), so the provider (OpenAI, Anthropic, Azure OpenAI, a local Ollama) is
      configuration; AI credits counted by the existing usage counters and plan limits; an
      organisation's own provider key kept in its encrypted secrets; and one small worked example.
      Most of the apps draft, extract, summarise, translate or match with an LLM.
- [ ] **A review queue:** one place where items wait for a person: drafts an AI wrote, new
      listings or posts awaiting moderation, requests to join, and content someone reported (a
      "Report" action any feature can add). Approve or reject with a reason; each decision is a
      durable message the feature handles; a count shows in the header. It serves human approval
      of AI actions, moderation and approval workflows alike.
- [ ] **Payments organisations take from their own customers:** one-off payments (Stripe Checkout
      in payment mode, with receipts) and Stripe Connect, so an organisation is paid directly and
      the platform keeps a fee, which can fall as the organisation's plan rises. Tickets,
      memberships, paid listings, job posts and orders all need it; billing today only charges
      organisations for their plan.
- [ ] **Translations on the server too** (with react-i18next under "Frontend quality"): each
      user's language and time zone in Settings; emails and notifications sent in the recipient's
      language; dates and scheduled messages in their time zone. The Thai apps need Thai and
      English from the first day. Hairy Notes needs each player's time zone for its daily caps
      ("today" is the player's day); until then it stores the browser's on its player profile.
- [ ] **Search:** PostgreSQL full-text search with a worked example (Marten's full-text index;
      Npgsql's `tsvector` support with EF Core), and a command menu (Ctrl+K) in the app shell for
      finding records and pages. Later, pgvector (PostgreSQL licence) for semantic search, for
      matching and AI retrieval.
- [ ] **CSV import and export:** upload a file, map its columns with a preview, import in a durable
      background job with progress over SignalR, then a report of rows added, updated and skipped,
      with duplicates matched on a chosen field and an undo. Export from any table. CRMs,
      directories, job boards, property feeds and member lists all start from a spreadsheet.
- [ ] **Web push and an installable app:** a web app manifest and service worker, so phones can
      install the app without an app store, and web push as a notification channel next to in-app
      and email, chosen per notification type in Settings. The mobile-first apps (members,
      candidates, families) need this before a native app.

Needed by three to five of the apps:

- [ ] **Who did it, on every write:** the organisation audit log (under "Later building blocks")
      records each change's actor (a person, an API key, or an AI agent through MCP) with a
      before-and-after summary, plus a log of every MCP tool call (that part is in v0.12.0, under "A
      complete MCP server"). Apps that agents work in must show what the AI did and why.
- [ ] **OAuth 2.1 for the MCP endpoint:** moved to v0.12.0 ("A complete MCP server").
- [ ] **A second payment provider,** proving the payments interface: Opn Payments (formerly Omise)
      with PromptPay QR for Thailand, or Paddle as a merchant of record that handles sales tax and
      VAT. Check first which Stripe features, especially Connect, a Thai business can use.
- [ ] **More notification channels behind one interface:** SMS and LINE messages, and daily or
      weekly digests instead of one email per notification (new leads, job matches, saved-search
      alerts).
- [ ] **More external sign-in providers,** set up like Google and GitHub: Microsoft, Apple,
      Facebook and LINE (most Thai users have LINE). Microsoft's handlers (MIT) and
      AspNet.Security.OAuth.Providers (Apache-2.0) cover them all.
- [ ] **Permissions and custom roles per organisation:** named permissions checked by endpoints and
      the UI, with Owner, Admin and Member as the defaults, and owners able to add roles of their
      own (treasurer, event manager, recruiter, agent).
- [ ] **Teams inside an organisation:** groups of members (a branch, an office, a team) that data
      and permissions can be limited to. Club federations, multi-branch businesses, brokerages and
      team tools need it.
- [ ] **Recurring jobs:** a documented pattern for work that runs every hour or day (expiring
      listings, renewal reminders, digests, feed pulls, link checks), run once however many
      instances there are, with each job's last and next run in the back office. Today the
      template has one-off scheduled messages.
- [ ] **Sign in as a user** from the back office, for support: time-limited, shown on screen, and
      recorded in the audit log, which now exists.
- [ ] **A getting-started checklist** for new organisations: steps that features register (add a
      logo, invite a member, connect payments), shown until they're done.
- [ ] **Several pictures per record:** an ordered gallery with thumbnails, resized in the browser
      as profile pictures are. Listings, properties, club galleries and car builds need it.
- [ ] **A public API reference in production** (opt-in, with Scalar), for apps whose customers use
      API keys.

Found while building Hairy Notes, the template's test app (each needed for real, not planned):

- [ ] **An `OrganisationCreated` message,** published with the creation through the outbox as
      `OrganisationDeleted` is, saying whether it's the account's own organisation (made at first
      sign-in by `OrganisationAccess.ChooseAsync`) or one they created. Features can't set up their
      own data for a new organisation today. Hairy Notes needed it to mark the account's own
      organisation as its Personal workspace; it added the message to `OrganisationStore` by hand.
      Document the pattern with it: an app's own details of an organisation go in a document keyed
      by the organisation's id, not as properties on `Organisation`, so upgrades don't touch them.
- [ ] **One home page for signed-in users:** `/todos` is written into the route guard, the
      invitation, join and external sign-in pages, leaving or deleting an organisation, the home
      page's button and their tests. An app whose main page isn't the Todos changes nine places,
      and the end-to-end tests that expect to land on the Todos. A constant (`lib/home.ts`) would
      make it one. Hairy Notes starts on its boards; it missed the join page and the
      organisation page at first, which only the full end-to-end suite caught.
- [ ] **Ordering with fractional indexes:** a `Ranks` helper in C# and TypeScript that give the
      same keys (the CC0 `fractional-indexing` algorithm), and a worked example of drag and drop
      reordering (one write per move, ranks compared ordinally, never by culture or database
      collation). Kanban boards, ordered galleries ("Several pictures per record"), checklists and
      priorities all need it. Hairy Notes ported the algorithm to C# for its lists, cards and
      checklist items (`Features/Boards/Ranks.cs`, with the reference tests).
- [ ] **Answering with an event-sourced record's new state:** the Todos example only answers 204.
      An endpoint that returns the aggregate after appending events (so TanStack Query can update
      its cache without a refetch) mustn't apply the events to the aggregate `FetchForWriting`
      loaded: the inline snapshot applies them again on save, and lists inside it get duplicates.
      Show the safe way (Wolverine's `UpdatedAggregate`, or a copy) in the example and
      `docs/architecture.md`. Hairy Notes hit the duplicates with card checklists.
- [ ] **Attachments for any record:** the signed-URL upload flow is reusable in parts
      (`TodoAttachmentFiles`, `AttachmentOptions`), but the upload tokens, the pending upload,
      the clean-up message and its handler, the limit's name (`MaxPerTodo`) and its message ("A
      todo can have at most...") are all the Todo's. A second record with files copies about 150
      lines. An `Attachments` building block keyed by an owner (a record type and id, with a hook
      to load and change its list) would make it one registration. Hairy Notes copied it for cards.
- [ ] **Required properties in the OpenAPI document:** every property of a class (`Todo`) is
      optional in the generated TypeScript, so the client writes `todo.id!` everywhere. Mark
      non-nullable properties as required (a schema transformer, or `required` members) so the
      types say what the API always sends. Hairy Notes wraps each type in `Required<...>`.
      Numbers have the same problem: every `int` and `double` comes out as `string | number`
      (the API reads numbers from strings, so the document allows both), and the client can't do
      sums with them. Hairy Notes wrote its game types by hand.
- [ ] **Retrying optimistic concurrency clashes:** a worked example of a background handler that
      changes a versioned document (or appends to a stream) and is retried when another message
      changed it first, with the retry policy in one place. The catch is that Marten reports
      several clashes in one save as an `AggregateException`, so
      `OnException<ConcurrencyException>()` alone misses them and the message goes to the
      dead-letter queue. Hairy Notes hit this scoring two additions at once (one player's profile
      and daily tally); it matches the inner exceptions in `ScoringHandler.Configure`.
- [ ] **Themes beyond light and dark:** the theme is `system | light | dark` in four places
      (`lib/theme.ts` with its inline script, `ThemeSelect`, and the API's `Themes.All`). A theme
      registry (a name, its token file of shadcn/ui variables, whether it's dark, which is the
      default) would let an app add its own without editing them, with a contrast test over the
      token files. Hairy Notes added its Toxic theme as the default by editing all four
      (`themes/toxic.css`, with `themes/themes.test.ts` checking WCAG AA).
- [ ] **Flaky cross-tab sign-out test:** `sessionRestore.test.ts` ("signs out every tab when one
      signs out") waits one tick for a `BroadcastChannel` message, which isn't always enough on
      a busy machine. Wait for the result (`vi.waitFor`) instead. It failed twice in Hairy Notes'
      client suite; fixed there.
- [ ] **Per-person data across organisations, documented:** event streams are all tenanted (the
      events use conjoined tenancy), so data that belongs to a person in every organisation can't
      be an event stream; it has to be global documents, which `docs/architecture.md` doesn't say.
      Explain the choice there, with how to keep a ledger of documents instead. Hairy Notes found
      it planning per-player XP and combos, and keeps them in global documents.
- [ ] **Several apps on one server:** `deploy/` gives each app its own PostgreSQL and its own
      Caddy, and each Caddy wants ports 80 and 443, so a second app can't share the VPS. Add a
      documented option: one shared Caddy (or Traefik) routing by hostname to each app's
      container over a shared Docker network, apps joining it with a small compose override,
      and either one PostgreSQL with a database and login per app or one per app. Keep the apps
      isolated: a Docker network per app (the shared Caddy joins each, so apps can't reach one
      another), a PostgreSQL per app, memory and CPU limits, `cap_drop: ALL`, `no-new-privileges`
      and a read-only root filesystem, and no Docker socket mounted. Cover backing up every
      database and the per-app `.env`, and a memory budget per app. Hairy Notes' owner plans
      many apps on the template, wants good isolation between them, and wants them on cheap
      hosting.
- [ ] **A deploy workflow in generated apps:** the generated CI tests the app but never ships
      it, and `deploy/README.md` only describes building and copying the image by hand. Add an
      optional GitHub Actions workflow (on a version tag, or a manual run) that runs
      `PublishContainer`, pushes the image to ghcr.io, then connects over SSH with a
      restricted key and runs `docker compose pull app && docker compose up -d app`. Include a
      rollback by tag and a note on what a restart does to open SignalR connections. Hairy Notes'
      owner wants each of many apps to deploy by itself from its own CI.
- [x] **Starting-point terms and privacy pages:** `/terms` and `/privacy` (`features/legal/`),
      plain-language drafts that match what the template collects (accounts, files, audit trail,
      cookies, optional payments and analytics), with who-runs-it details in one file
      (`operator.ts`) and a note in each page that it is not legal advice. Each app fills in
      `operator.ts`, sets `Legal:TermsUrl` and `Legal:PrivacyUrl` to `/terms` and `/privacy`, and
      has a lawyer read them. Until then the settings stay empty and the pages aren't linked.
      Hairy Notes needed them (its sign-up tickbox was ready, but there was nothing to link to).
- [ ] **A fuller sales page:** `HomePage` is a promise, three benefits and one button. Give it the
      shape a product page needs, with the words left for the app to write: a promise and who it's
      for, the idea in a few lines, how it works in three steps, the features, an About section, a
      closing call to action, and the pricing page linked. Also stop saying "Start your free
      trial" whenever `/pricing` exists: say it only when `trialDays` is above zero (an app with a
      free plan says "Get started"; Hairy Notes, always free for people, needed its own wording).
- [ ] **Publish v0.11.0, or stop sending people to it:** it isn't on nuget.org (its release workflow
      failed), so `upgrade-patch.sh 0.11.0`, the first command of the v0.11.0 guide, fails. Hairy
      Notes upgraded from 0.10.1 straight to 0.12.0 instead. Say so in the upgrading pages, and
      have the upgrade check look for the previous version on nuget.org.
- [ ] **`upgrade-patch.sh` should give `git apply -3` the originals:** on an app's second upgrade, a
      file merged by hand in the first has no original blob in its history, and one such file stops
      the whole patch (Hairy Notes: `PageMeta.tsx` and `root.tsx`). One line fixes it, tested in
      Hairy Notes: after committing the old version, run `git fetch -q --no-tags "$work/repo" HEAD`
      in the app. Make `check-upgrade.sh` upgrade twice to cover it. A direct jump from 0.10.1 to
      0.13.0 in a fresh clone fails the same way (four files) and works with the line added, giving
      the same code as going through 0.12.0.
- [ ] **The upgrading guide's fallback can't run:** `git apply -3 --reject` stops with "options
      '--reject' and '--3way' cannot be used together" (git 2.56). Hairy Notes needed it above.
- [ ] **Content page tests that don't need the example pages:** the v0.11.0 guide says to replace or
      delete them, but `ContentPages.test.tsx` and `tests/e2e/specs/seo.spec.ts` expect
      `blog/hello` and `how-to/getting-started`, so both then fail. Hairy Notes gave the unit test
      two pages of its own with `vi.mock('../../lib/content')`.
- [ ] **Starter legal pages in the upgrade guide:** an app that had written its own `/terms` and
      `/privacy` (Hairy Notes) gets add/add conflicts, and `routes.ts` and `pages.ts` merge without
      a conflict into duplicate routes, which only fails at build. Tell upgraders to look for it.
- [ ] **PostgreSQL 19 in the next upgrade guide:** a database volume made by 18 stops 19's
      container at startup (development, Aspire and `deploy/`). Point upgraders to
      `deploy/README.md`, "A new PostgreSQL major version", before they apply the update.

Not for the template, though several of the apps share them:

- **Listings with custom fields, reviews, maps and location search, saved-search alerts, and a
  custom domain per site:** these belong in a separate kit built on the template, the
  Platform Kit (see "Extension points" below).
- **Social features and marketplace payments:** profiles, follows, feeds, forums, groups, events
  with ticketing, and orders between members. The community and marketplace apps share these, so
  they are modules of the same Platform Kit.
- **CRM pipelines, booking and calendar sync, newsletters, web crawling and PDF documents:** these
  are specific to one or two apps. For PDFs, note that QuestPDF is free only below a revenue
  limit; PDFsharp is MIT.

### Extension points for libraries built on the template

Some apps add a shared library on top of a generated app, such as a kit for multi-tenant public
websites. These changes let a library plug in without forking the template:

- [x] **Swappable tenant resolution** (v0.10.0): `ITenantResolver` (`Organisations/TenantResolution.cs`).
      The app's resolvers are asked in order, the access token's first; an app or library
      registers more as singletons, such as one by host name for an organisation's public site.
      Wolverine still carries one tenant ID through messages.
- [x] **Room for other public pages** (v0.10.0): pages an app or library maps (Razor
      components, `MapGet`) take their paths ahead of the React app's fallback, with their own
      status codes and Content-Security-Policy, and an `ISitemapSource` lists them in
      `sitemap.xml`. `ClientAppHostingTests` checks it.
- [x] **One entitlement interface** (v0.10.0): `Entitlements` checks every feature and limit,
      and a library adds its own with `PlanFeatures.Add` and `PlanLimits.Add` (and an
      `ILimitUsage` for a Count limit); the app decides which plans include them.

### From the security review (v0.10.0)

What `docs.app/asvs.md` marks "Partly" that the template could do, if apps ask:

- [ ] **Require two-factor authentication of everyone** (`Accounts:RequireTwoFactor`), not only
      admins and organisations that ask (ASVS 6.3.3).
- [ ] **Ask for the password again before ending sessions** in Settings (7.5.2).
- [ ] **Check `Origin` on the SignalR handshake** (4.4.2), though the hub only accepts access
      tokens, which another site's page doesn't have.
- [ ] **A default rate limit per user** on every endpoint, not only those that send email or check
      passwords (2.4.1).
- [ ] **Data Protection keys in PostgreSQL without accounts** (`--Auth none`): apps with accounts
      keep them in the database, but apps without keep them in the container, so a restart or a
      second instance invalidates signed file URLs and upload tokens (short-lived, so little is
      lost). Decide whether every app should store them in PostgreSQL. Noted in
      `docs.app/deployment.md` and `asvs.md` (11.1.1).

### Frontend quality (any time)

- [ ] **Translations** with react-i18next (MIT): the interface's text in resource files, a
      language switcher, and dates and numbers formatted for the user's language. Apps for
      markets outside English-speaking countries need this from the start, so it comes before
      "if users ask".

### Later, if users ask

- [ ] **Pre-render public pages per language,** if search engines should see more than English
      (from v0.11.0's translations).
- [ ] **RS256 signing with a JWKS endpoint,** for when a separate service must verify tokens
      without sharing the signing secret. HS256 is enough for this API and its own client.
- [ ] **Running more than one instance:** a SignalR backplane (Redis, MIT-licensed client) and
      rate limits shared between instances.
- [ ] **API types only for the chosen options:** apps without Identity carry the account
      endpoints' types in `schema.d.ts` until they first run `npm run gen:api` (harmless, but
      untidy; the client no longer depends on them, since v0.9.0).

## Keep out

- Paid tooling and commercial UI kits. Everything stays
  free and open source.

## Decisions

- [x] Should the `saas` option support both Marten and EF Core, or start Marten-only (simpler
      tenancy, fewer CI combinations)? Both (v0.4.0).
- [x] Should email be on by default whenever Identity is on (Mailpit in development, SMTP
      settings in production)? Yes (v0.3).
- [x] Which cheap host should the deployment guide target first? A VPS with Docker Compose and
      Caddy (`deploy/`, v0.2). Guides for Fly.io or Railway can follow if users ask.
- [x] **Rendering** (decided November 2026): pre-rendering the public pages (v0.4.0) gives static
      HTML that a CDN serves from cache, which is as fast as a page can be and needs no
      rendering server. It suits pages that are the same for every visitor and change only when
      the app is rebuilt. Public pages that show data changing per request (a public catalogue,
      listings, user-generated content) need rendering per request. For those, the direction is
      server-rendered Razor components (Blazor's static server rendering) **in the same ASP.NET
      Core host**, cached by a CDN, with the React app unchanged for signed-in pages: still one
      deployable, and no Node server. An app or library adds these pages (see "Extension
      points"); they aren't a template option. This replaces the earlier idea of a separate
      Blazor template.
- [x] **Native mobile apps** (decided November 2026): not in this template. A mobile app gets a
      repository and package of its own, so the template's CI matrix and upkeep don't grow with
      it. It reuses the React app inside a native shell (Capacitor, or .NET MAUI's
      `HybridWebView`) rather than a second UI, such as MAUI Blazor Hybrid, that would repeat
      every screen in Razor. It signs in against the same API, as
      `docs/how-to/sign-in-from-a-mobile-app.md` describes. The installable web app with web push
      (under "Wanted by apps") comes first, and may be all most apps need.

## Upgrades to track

- WolverineFx 7 and Marten 10 once stable (both are release candidates as of November 2026).
  Wolverine 7 removes the combined handler chains and rejects query values that don't parse; the
  app already uses separate chains and rejects them (v0.10.0), so those parts are done.
- Node.js 28 in CI when it becomes the LTS (October 2027). (Node.js 26, xUnit v3 and Alba 9: done
  in v0.10.0.)
- Mermaid 12 for the docs site's diagrams (11 as of November 2026).
- TypeScript 7: the client builds with it, but `npm run gen:api` doesn't, because
  openapi-typescript (7.13.0) needs the TypeScript JavaScript API that TypeScript 7 removed
  (tested November 2026). Dependabot skips TypeScript majors until that changes.
