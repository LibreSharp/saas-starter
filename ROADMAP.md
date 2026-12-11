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
- **CI:** all 12 option combinations on every push: build, tests, and a Production publish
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
without being rewritten. No new features; fixes, and the one design change below.

- [ ] **A request's changes commit together.** The stores save for themselves today, so an
      operation that touches several commits in pieces, and many handlers need
      `AlwaysUseServiceLocationFor`. It changes the store interfaces apps copy, so it comes
      before 1.0.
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
apps". They don't change what apps already have, so they can come in 1.x as real apps need them.

## Backlog

### Upgrading an app

Found while upgrading Hairy Notes, the template's test app.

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

Each item goes in when the first real app needs it, and is taken from that app. This list is the likely order, most-needed first.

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
      before-and-after summary, beside the log of MCP tool calls (v0.13.0). Apps that agents work
      in must show what the AI did and why.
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
- [ ] **A fuller sales page:** `HomePage` is a promise, three benefits and one button. Give it the
      shape a product page needs, with the words left for the app to write: a promise and who it's
      for, the idea in a few lines, how it works in three steps, the features, an About section, a
      closing call to action, and the pricing page linked. Also stop saying "Start your free
      trial" whenever `/pricing` exists: say it only when `trialDays` is above zero (an app with a
      free plan says "Get started"; Hairy Notes, always free for people, needed its own wording).

Not for the template, though several of the apps share them:

- **Listings with custom fields, reviews, maps and location search, saved-search alerts, and a
  custom domain per site:** these belong in a separate kit built on the template, the
  Platform Kit, which plugs into the template's extension points (`docs.app/extending.md`).
- **Social features and marketplace payments:** profiles, follows, feeds, forums, groups, events
  with ticketing, and orders between members. The community and marketplace apps share these, so
  they are modules of the same Platform Kit.
- **CRM pipelines, booking and calendar sync, newsletters, web crawling and PDF documents:** these
  are specific to one or two apps. For PDFs, note that QuestPDF is free only below a revenue
  limit; PDFsharp is MIT.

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
      deployable, and no Node server. An app or library adds these pages (`docs.app/extending.md`); they aren't a template option. This replaces the earlier idea of a separate
      Blazor template.
- [x] **Native mobile apps** (decided November 2026): not in this template. A mobile app gets a
      repository and package of its own, so the template's CI matrix and upkeep don't grow with
      it. It reuses the React app inside a native shell (Capacitor, or .NET MAUI's
      `HybridWebView`) rather than a second UI, such as MAUI Blazor Hybrid, that would repeat
      every screen in Razor. It signs in against the same API, as
      `docs/how-to/sign-in-from-a-mobile-app.md` describes. The installable web app with web push
      (under "Wanted by apps") comes first, and may be all most apps need.
- [x] **Marten and EF Core** (decided December 2026): both stay, though each is about 2,000 lines
      to keep in step. The choice is much of what the template offers.

## Released

Newest first. Each version's [release notes](docs/releases/) and upgrade guide say what changed
and why; versions before v0.4.0 are only described here.

| Version | Released | What it added |
|---|---|---|
| [v0.13.1](docs/releases/v0.13.1.md) | 11 December 2026 | Fixes from a code review and the rest of the security review's findings (sessions, API keys, external sign-in, uploads, webhooks, billing); `Accounts:RequireTwoFactor`, a rate limit per user; PostgreSQL 19 |
| [v0.13.0](docs/releases/v0.13.0.md) | 10 December 2026 | A log of MCP tool calls; Wolverine's shorter handler style |
| [v0.12.0](docs/releases/v0.12.0.md) | 10 December 2026 | AI assistants sign in to `/mcp` (OAuth 2.1); switches to turn integrations off |
| [v0.11.0](docs/releases/v0.11.0.md) | tagged 8 December 2026, never on nuget.org | Translations (English, Thai, Chinese), content pages and a blog, a language and time zone per user; first published in v0.12.0 |
| [v0.10.1](docs/releases/v0.10.1.md) | 1 December 2026 | A new default design; CI in generated apps; `--DisplayName` |
| [v0.10.0](docs/releases/v0.10.0.md) | 30 November 2026 | Security review (OWASP ASVS level 2), WCAG 2.2 AA, extension points, xUnit v3 |
| [v0.9.0](docs/releases/v0.9.0.md) | 30 November 2026 | Documentation site, tutorial, reference, `upgrade-patch.sh` |
| [v0.8.0](docs/releases/v0.8.0.md) | 29 November 2026 | Two-factor authentication, security emails, sessions |
| [v0.7.0](docs/releases/v0.7.0.md) | 29 November 2026 | Cookie consent and analytics, versioned terms, theme and preferences |
| [v0.6.0](docs/releases/v0.6.0.md) | 29 November 2026 | File storage, pictures, attachments, `--Aspire` |
| [v0.5.0](docs/releases/v0.5.0.md) | 28 November 2026 | API keys, webhooks, notifications, MCP, secrets, data export |
| [v0.4.1](docs/releases/v0.4.1.md) | 27 November 2026 | Stripe billing, plans and limits, the back office, shadcn/ui |
| [v0.4.0](docs/releases/v0.4.0.md) | 27 November 2026 | Organisations (`--Auth none\|identity\|saas`), pre-rendered public pages |
| v0.3.1 | 27 November 2026 | `ProblemDetails` errors, lazy routes, search engine metadata and real 404s, Cloudflare guide |
| v0.3.0 | 27 November 2026 | Email, roles and an admin page, Google and GitHub sign-in, passkeys, lockout, tests and docs |
| v0.2.0 | 26 November 2026 | Account settings, container publishing and hosting, health checks, OpenTelemetry, rate limits |
| v0.1.0 | 26 November 2026 | First release on nuget.org, published from CI (as `LibreSharp.Templates.WolverineFxReact`) |

## Upgrades to track

- WolverineFx 7 and Marten 10 once stable (both are release candidates as of November 2026).
  Wolverine 7 removes the combined handler chains and rejects query values that don't parse; the
  app already uses separate chains and rejects them (v0.10.0), so those parts are done.
- Node.js 28 in CI when it becomes the LTS (October 2027).
- Mermaid 12 for the docs site's diagrams (11 as of November 2026).
- TypeScript 7: the client builds with it, but `npm run gen:api` doesn't, because
  openapi-typescript (7.13.0) needs the TypeScript JavaScript API that TypeScript 7 removed
  (tested November 2026). Dependabot skips TypeScript majors until that changes.
