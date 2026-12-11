# Integrations

Ways for other programs to work with an organisation's data: **API keys**, an **MCP endpoint**
for AI assistants, **outgoing webhooks**, **encrypted secrets**, and **receiving webhooks**. The
code is in `src/ApiHost/Integrations/`, the endpoints in `Features/Integrations/`, and the page
(`/organisation/integrations`, for owners and admins) in `src/Client/src/features/integrations/`.

## Turning integrations off

Two switches, both checked on every request, so turning one off works at once:

- **Integrations are a plan feature,** `PlanFeatures.Integrations`, in both starter plans. Leave it
  out of a plan to sell it, or turn it off for everyone, one plan or one organisation on the back
  office's **Feature flags** page. Off, the organisation's API keys and connected apps get 402
  Payment Required (403 at `/mcp`), webhooks aren't sent, and keys, webhooks and secrets can't be
  added or changed (402, with the feature, so the client can offer an upgrade).
- **An owner can turn off AI assistants** for their organisation (Organisation settings → AI
  assistants; `Organisation.BlockAiAssistants`, `PUT /api/organisation/ai-assistants`). Off,
  `/mcp` refuses every request, by API key or connected app, and nobody can connect a new app.
  API keys keep working on the rest of the API, and webhooks keep being sent.

Both are in `Integrations/Mcp/AiAssistantAccess.cs`, which `/mcp`'s authorization policy and the
consent page use.

## API keys

An owner or admin creates a key on the Integrations page. The key (`sk_...`) is shown once; only
its SHA-256 hash is stored. A program sends it as a bearer token:

```bash
curl -H "Authorization: Bearer sk_..." https://your-domain/api/todos
```

- **A key acts as the member who created it, in its organisation.** Tenancy, plan limits and
  realtime updates work as they do for that member's own requests. The key stops working when
  it's revoked or expires, when that member leaves the organisation, or when the organisation is
  suspended or deleted.
- **Scopes:** `read` keys can only make GET requests (and use the MCP tools that only read);
  `write` keys can do everything a key may do.
- **Keys only reach the paths they're for**, `ApiKeys:AllowedPaths` (`/api/todos` and `/mcp`).
  Account, organisation, billing and admin endpoints, and the realtime hub, need a user's login.
  Add your own API's paths there.
- **A password reset ends them:** it revokes every key the person created, in every organisation,
  as it's how an account is taken back. Changing the password in Settings doesn't.
- **Rate limits:** each key gets `ApiKeys:RequestsPerMinute` (120) requests a minute, then 429.
- **Rotating** makes a new key with the same name and scope; the old one keeps working for
  `ApiKeys:RotationGracePeriod` (a day), so programs can switch over.

How it works: the default authentication scheme looks at the bearer token. One that starts with
`sk_` goes to `ApiKeyAuthenticationHandler`, anything else to the JWT handler, so endpoints need
no changes: `[Authorize]` accepts either, and `user.GetUserId()` and the organisation claim are
the same. `ApiKeyRestrictions` (middleware) keeps keys to their paths and scopes.

## AI assistants (MCP)

`/mcp` is a [Model Context Protocol](https://modelcontextprotocol.io/) server (the official C#
SDK, Apache-2.0), so assistants such as Claude can use the organisation's Todos: `list_todos`,
`add_todo` and `complete_todo` (in `Integrations/Mcp/TodoTools.cs`). `list_todos` searches by
title and by whether a Todo is complete, and answers with the newest 50 (100 at most) and the
total. It accepts an API key, or a
token from the app's own sign-in (below); a user's login isn't accepted. With an API key:

```json
{
  "mcpServers": {
    "todos": {
      "type": "http",
      "url": "https://your-domain/mcp",
      "headers": { "Authorization": "Bearer sk_..." }
    }
  }
}
```

The tools follow the same rules as the HTTP endpoints: validation, plan limits (the plan's error
comes back to the assistant as the tool's error), realtime updates and webhooks. The server is
stateless, so it works behind a load balancer.

**Adding a tool:** add a method with `[McpServerTool]` and a `[Description]` (the assistant reads
it to decide when to call the tool) to a class with `[McpServerToolType]`; it's found like an
endpoint. Mark a tool that only reads `ReadOnly = true`: any other tool is refused to keys and
connections that can only read. Open a session or DbContext for `McpCaller`'s organisation, as
`TodoTools` does: the MCP SDK runs tools outside Wolverine's endpoint pipeline.

**Resources and prompts** sit beside the tools. A Todo is a resource, `todo://{id}`, which a
person can attach to a conversation; `plan_my_day` is a prompt, a ready-made request they pick in
their assistant (`TodoPrompts.cs`). Add your own with `[McpServerResource]` and `[McpServerPrompt]`
on classes marked `[McpServerResourceType]` and `[McpServerPromptType]`. Reading needs no write
scope, so neither may change anything.

**The contract.** Assistants and the people who connected them rely on the path, the scopes and
the names, arguments and results of what's here. `McpContractTests` writes them all out and fails
when they differ, so a rename can't slip through. Adding something means adding its line there.

**What AI assistants did:** every tool call, resource read and prompt is recorded (`Integrations/Mcp/McpToolCall.cs`, a
filter on the MCP server): the person, the key or connected app it came through, the tool, its
arguments, whether it worked and how long it took. Owners and admins see it on the Integrations
page (`GET /api/organisation/ai-activity`), and it stays readable when integrations are turned
off. Calls are kept `Mcp:ToolCallDays` (90) and removed as new ones are recorded. A new tool is
logged without any change; if one takes arguments that shouldn't be stored (a password, a whole
document), leave them out of its arguments or cut them in `McpToolCallLogging`.

### Signing in an assistant, without an API key

An assistant that supports connectors (Claude, ChatGPT) is added by its **address** alone,
`https://your-domain/mcp`: it finds out how to sign in, says who it is, sends the person to
`/connect/authorize` in the app, where they log in and choose **Allow**, and gets a token for them
in the organisation they're working in. The app is its own authorization server
(`Features/Integrations/OAuthEndpoints.cs`), modelled on [OpenIddict](https://documentation.openiddict.com/)
(clients, grants, tokens, scopes; the same endpoint paths) so that moving to it later changes
nothing for assistants.

| Path | What it is |
|---|---|
| `/.well-known/oauth-protected-resource/mcp` | RFC 9728: `/mcp` is the resource, and this server signs in to it. A 401 from `/mcp` points here. |
| `/.well-known/oauth-authorization-server` | RFC 8414: the endpoints below, and what's supported. |
| `/connect/register` | RFC 7591: an assistant registers itself (a name and its redirect addresses). Limited per address; at most `OAuth:MaxUnconnectedClients` that nobody has connected. |
| `/connect/authorize` | A page of the React client: the person sees the app's name (marked as unverified), the access and where they'll be sent back to, and allows or cancels. |
| `/connect/token` | Trades the one-time code for tokens (authorization code with PKCE, `S256` only), and refreshes them. |
| `/connect/revoke` | RFC 7009. |

- **Scopes:** `mcp:read` (the tools that only read) and `mcp:write` (all of them). The person
  approves one set; a token can't do more.
- **Acts as the person,** in one organisation, through the same checks as an API key (plan limits,
  tenancy, rate limit). It stops working when the person leaves the organisation or it's
  suspended or deleted.
- **Tokens are opaque and stored as hashes.** An access token lasts `OAuth:AccessTokenLifetimeMinutes`
  (60), a refresh token `OAuth:RefreshTokenLifetimeDays` (30) unused. Each refresh issues a new
  pair, and a refresh token that is used twice means it was copied: the whole connection is revoked.
- **Settings → Security → Connected apps** lists what the person has connected, and **Disconnect**
  revokes it at once. Deleting an account or an organisation removes its connections.
- **Getting an account back ends its connections:** a password change or reset, an admin's lock
  or **End sessions**, and a stolen sign-in revoke every connection the person made, as they end
  their sessions, since whoever had the account could have connected an assistant. Another feature
  that gives a person a credential of their own does the same by registering an
  `IEndsWithSessions` (`Identity/IRefreshTokenStore.cs`).
- **Pruned every hour** (`OAuth:PruneIntervalMinutes`), as OpenIddict does: expired tokens, and
  approvals and clients nobody completed within `OAuth:UnconnectedLifetimeHours` (24). At the
  `OAuth:MaxUnconnectedClients` cap, clients nobody connected within `OAuth:UnconnectedLifetimeAtCapMinutes` (10)
  go first, so a script that registers thousands can't keep real assistants out.
- **Set `App:ClientUrl`** to the app's public address: the metadata names it, and the sign-in
  page is served from it. Locally, the client's dev server has a different address from the API's,
  so try this with the published app.
- Redirect addresses must be `https`, `http` on `localhost`, or an app's own scheme, and are matched exactly
  (any port on `localhost`).

### How an assistant says who it is

Either way works, with no setting:

- **A Client ID Metadata Document**, which the MCP specification prefers: the `client_id` is an
  `https` address (`https://claude.ai/oauth/mcp-oauth-client-metadata`), and the JSON there gives
  the client's name and redirect addresses. Nothing is registered or stored, and the consent page
  names the site that publishes it. The app fetches it only for a signed-in person on that page,
  never from a private network, without following redirects, at most 5 KB in 5 seconds, and
  reuses it as long as its `Cache-Control` allows (a day at most). So the server needs to reach
  the internet over HTTPS, directly: a proxy would get round the check on addresses.
- **Registering** at `/connect/register`, for assistants that don't publish a document.

Either way the client has no secret and proves itself with PKCE.

## Outgoing webhooks

Owners and admins add a URL and pick events (or all of them). When an event happens, the app
POSTs JSON to the URL:

```json
{ "id": "...", "type": "todo.completed", "timestamp": "...", "data": { "id": "...", "title": "...", "isComplete": true } }
```

- **Signed the [Standard Webhooks](https://www.standardwebhooks.com/) way**, with the
  `webhook-id`, `webhook-timestamp` and `webhook-signature` headers. Receivers check the signature
  with the webhook's secret (shown when it's added, and on request) using a Standard Webhooks
  library for their language, or `WebhookSignatures.Check`. `webhook-id` is the same on every
  retry, so receivers can ignore repeats.
- **Sent from a durable Wolverine queue**, one message per delivery, so one slow receiver doesn't
  hold up the others. A receiver that fails (not a 2xx answer within `Webhooks:Timeout`, 10
  seconds) gets it again after 1, 5 and 30 minutes, 2 hours and 8 hours; then it's parked with
  the back office's failed messages.
- **Every delivery is logged** with the receiver's status and the start of its answer. Owners see
  them on the Integrations page, and can resend any of them or send a test event. Deliveries are
  kept for `Webhooks:KeepDeliveriesFor` (30 days).
- **Never to private networks in production:** the sender refuses localhost, private and
  link-local addresses (such as a cloud's metadata service at 169.254.169.254), checked on the
  address it actually connects to, after DNS. `Webhooks:AllowPrivateNetworks` turns this off, and
  allows plain HTTP, in Development only, to try a receiver on your machine. Redirects are never
  followed.

**Adding an event:** add a constant and its description to `WebhookEvents` (`Integrations/Webhooks/Webhook.cs`),
and publish `WebhookEvents.Raise(organisationId, type, data)` where it happens: return it with
the endpoint's or handler's other messages, so it goes through the outbox with the change that
caused it. `Features/Todos/CreateTodoEndpoint.cs` and `TodoCompleted.cs` do this.

## Secrets

Owners keep keys and tokens for other services here, such as their own OpenAI key or an OAuth
token, for the app to use on the organisation's behalf. Values are encrypted with ASP.NET Core
Data Protection (whose keys the app keeps in PostgreSQL), for that organisation only, and are
never shown again: the page shows names and the last four characters. The app's code reads them:

```csharp
var key = await secrets.GetAsync(organisationId, "openai-api-key", cancellationToken); // OrganisationSecrets
```

The same protection keeps webhook signing secrets. Back up the Data Protection keys (the
`mt_doc_dataprotectionkeydocument` table with Marten, `DataProtectionKeys` with EF Core) with the
database: without them, secrets can't be decrypted.

## Receiving webhooks

`POST /api/webhooks/incoming/{source}` receives webhooks from other services, the way billing
receives Stripe's: it checks the signature, stores the event once (a second delivery of it is
ignored), hands it to a durable message, and answers at once. The work happens in
`IncomingWebhookHandler` (`Integrations/Webhooks/IncomingWebhooks.cs`), which is retried if it
fails, so a slow handler never makes the sender give up.

For a provider that signs the Standard Webhooks way, no code is needed to receive: add its
signing secret as `Webhooks__Incoming__Secrets__<source>` (for example `..._chat`), point the
provider at `https://your-domain/api/webhooks/incoming/chat`, and handle
`IncomingWebhookReceived` for that source. For a provider that signs differently (GitHub, Slack),
copy the endpoint and change the signature check; `Features/Billing/PaymentEndpoints.cs` does
this for Stripe.

## Data and deletion

An organisation's keys, webhooks, deliveries, secrets and AI assistants' tool calls are deleted
with it, and its owners' data download (the organisation page) lists its keys, webhooks and secrets
without the keys, signing secrets or values.
