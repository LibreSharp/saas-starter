# Add a feature: the checklist

The steps for adding a feature, in order. The [tutorial](../tutorial.md) goes through each one
with a worked example, Contacts; the Todo feature shows more patterns
([Architecture](../architecture.md)).

## The API

A feature is a folder, `src/ApiHost/Features/<Feature>/`. Nothing needs registering: Wolverine
finds endpoints by their attributes and handlers by their class names.

<!--#if (Saas) -->
- **The data:** a class that implements `ITenanted`, so it belongs to the request's organisation
  and queries only see that organisation's data.
<!--#elseif (Identity) -->
- **The data:** a class with an `OwnerId`, which every query and change checks.
<!--#else -->
- **The data:** a class with a `Guid Id`.
<!--#endif -->
<!--#if (IsMarten && Saas) -->
- **Storage:** Marten creates the table itself; add `opts.Schema.For<T>().MultiTenanted();` in
  `Data/Marten/MartenPersistence.cs`.
<!--#elseif (IsMarten && Identity) -->
- **Storage:** Marten creates the table itself; index the owner in
  `Data/Marten/MartenPersistence.cs`.
<!--#elseif (IsMarten) -->
- **Storage:** Marten creates the table itself.
<!--#else -->
- **Storage:** a `DbSet` in `Data/EfCore/AppDbContext.cs`, then [a migration](add-a-migration.md).
<!--#endif -->
- **Requests:** a record for each request body, and a FluentValidation validator for it, which
  runs before the endpoint.
<!--#if (Identity) -->
- **Endpoints:** static methods with `[Authorize]` and `[WolverineGet]`, `[WolverinePost]` and the
  rest. Answer 404, not 403, for something that isn't the caller's, so its existence isn't
  revealed.
<!--#else -->
- **Endpoints:** static methods with `[WolverineGet]`, `[WolverinePost]` and the rest.
<!--#endif -->
- **Background work:** return a message from the endpoint, and handle it in a class whose name
  ends in `Handler`. It's saved with the data (the outbox) and runs even after a restart.
<!--#if (Identity) -->
- **Live updates:** a message with `[MessageIdentity("...")]`, routed in `Program.cs` with
  `opts.PublishMessage<T>().ToSignalR();`, and sent to a group (`Realtime/RealtimeGroups.cs`) with
  `ToWebSocketGroup`, so only the right people get it.
<!--#else -->
- **Live updates:** a message with `[MessageIdentity("...")]`, routed in `Program.cs` with
  `opts.PublishMessage<T>().ToSignalR();`.
<!--#endif -->
<!--#if (Saas) -->
- **The data's lifetime:** handle `OrganisationDeleted` to delete the organisation's data, and
  add it to the organisation's data export (`Features/Todos/TodosOrganisationData.cs`).
<!--#elseif (Identity) -->
- **The data's lifetime:** handle `AccountDeleted` to delete the user's data, and add it to the
  user's data export (`Features/Todos/TodosPersonalData.cs`).
<!--#endif -->

## The client

- With the API running, `npm run gen:api` in `src/Client` updates the API's types.
- A folder, `src/Client/src/features/<feature>/`, with TanStack Query hooks and the page. Listen
  for live updates with `useRealtime` (`lib/realtime.ts`).
- A route module in `src/Client/src/routes/`, which gives the page's title in `handle` (with
  `index: true` only if search engines should list it, which also pre-renders it).
<!--#if (Identity) -->
- Its URL in `src/Client/src/routes.ts`, inside the `require-auth` layout if it needs a login,
  and in `src/Client/src/pages.ts` (a unit test checks they match).
- A link in `features/account/AccountNavigation.tsx`.
<!--#else -->
- Its URL in `src/Client/src/routes.ts` and `src/Client/src/pages.ts` (a unit test checks they
  match).
- A link in `App.tsx`.
<!--#endif -->

## Tests

<!--#if (IncludeTests && Identity) -->
- API tests in `tests/ApiHost.Tests`: the happy path, validation, and that nobody else can see or
  change the data.
<!--#elseif (IncludeTests) -->
- API tests in `tests/ApiHost.Tests`: the happy path and validation.
<!--#endif -->
- A client test next to the page, with the API faked by MSW.

See [Testing](../testing.md).
