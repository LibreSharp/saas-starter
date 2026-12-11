# Give a feature MCP tools

Let AI assistants use a feature of your own, the way they use the Todos. This adds tools, a
resource and a prompt to the **Contacts** feature of the [tutorial](../tutorial.md); how `/mcp`
works, and how people connect to it, is in [Integrations](../integrations.md#ai-assistants-mcp).

A tool is only another way in. It must do what the HTTP endpoint does and refuse what the endpoint
refuses, so call the endpoint's own code where you can.

## 1. The tools

A class marked `[McpServerToolType]` in the feature's folder is found like an endpoint: nothing to
register. Tools run outside Wolverine's pipeline, so `McpSessions` gives them what an endpoint
gets: a session for the caller's organisation only, and `SaveAsync` to store the changes and the
messages together. `sessions.Caller` is the person, if the rules depend on who asks.

<!--#if (IsMarten) -->
<!-- file: src/ApiHost/Features/Contacts/ContactTools.cs -->
```csharp
using System.ComponentModel;
using System.Text.Json;
using ApiHost.Integrations.Mcp;
using Marten;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ApiHost.Features.Contacts;

// What a tool answers with: only what an assistant needs.
public record ContactSummary(Guid Id, string Name, string? Email)
{
    public static ContactSummary Of(Contact contact) => new(contact.Id, contact.Name, contact.Email);
}

public record ContactList(IReadOnlyList<ContactSummary> Items, int Total);

[McpServerToolType]
[McpServerResourceType]
public class ContactTools(McpSessions sessions)
{
    private const int Limit = 50;

    [McpServerTool(Name = "search_contacts", ReadOnly = true, UseStructuredContent = true)]
    [Description("Finds the organisation's contacts, by name. Lists at most 50; 'total' counts all that match.")]
    public async Task<ContactList> Search(
        [Description("Only contacts whose name contains this.")] string? search = null,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.Query();
        IQueryable<Contact> query = session.Query<Contact>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var total = await query.CountAsync(cancellationToken);
        var contacts = await query.OrderBy(c => c.Name).Take(Limit).ToListAsync(cancellationToken);
        return new ContactList([.. contacts.Select(ContactSummary.Of)], total);
    }

    [McpServerTool(Name = "add_contact", UseStructuredContent = true)]
    [Description("Adds a contact to the organisation's address book, and returns it.")]
    public async Task<ContactSummary> Add(
        [Description("The person's name (up to 100 characters).")] string name,
        [Description("Their email address, if known.")] string? email = null,
        CancellationToken cancellationToken = default)
    {
        var request = new AddContact(name, email);
        McpRules.Validate(new AddContactValidator(), request);

        // The endpoint decides what to store and send; the tool does what Wolverine would.
        var (_, insert, added) = ContactEndpoints.Add(request);
        await using var session = sessions.Open();
        session.Insert(insert.Entity);
        await sessions.SaveAsync(session, [added], cancellationToken);
        return ContactSummary.Of(insert.Entity);
    }

    [McpServerTool(Name = "rename_contact", Idempotent = true, UseStructuredContent = true)]
    [Description("Changes a contact's name.")]
    public async Task<ContactSummary> Rename(
        [Description("The contact's id, from search_contacts.")] Guid id,
        [Description("The new name.")] string name,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.Open();
        var contact = await session.LoadAsync<Contact>(id, cancellationToken) ?? throw NoContact(id);
        McpRules.Validate(new AddContactValidator(), new AddContact(name, contact.Email));

        contact.Name = name;
        session.Store(contact);
        var organisationId = sessions.Caller.OrganisationId.ToString();
        await sessions.SaveAsync(session, [ContactNotifications.Changed(contact.Id, organisationId)], cancellationToken);
        return ContactSummary.Of(contact);
    }

    // A contact by its address, for a person to attach to a conversation.
    [McpServerResource(UriTemplate = "contact://{id}", Name = "contact", MimeType = "application/json")]
    [Description("One of the organisation's contacts.")]
    public async Task<string> Read(Guid id, CancellationToken cancellationToken)
    {
        await using var session = sessions.Query();
        var contact = await session.LoadAsync<Contact>(id, cancellationToken) ?? throw NoContact(id);
        return JsonSerializer.Serialize(ContactSummary.Of(contact), JsonSerializerOptions.Web);
    }

    // Says what to do about it: the assistant reads this and tries again.
    private static McpException NoContact(Guid id) => new($"No contact has the id {id}. Use search_contacts to find ids.");
}
```
<!--#else -->
<!-- file: src/ApiHost/Features/Contacts/ContactTools.cs -->
```csharp
using System.ComponentModel;
using System.Text.Json;
using ApiHost.Integrations.Mcp;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ApiHost.Features.Contacts;

// What a tool answers with: only what an assistant needs.
public record ContactSummary(Guid Id, string Name, string? Email)
{
    public static ContactSummary Of(Contact contact) => new(contact.Id, contact.Name, contact.Email);
}

public record ContactList(IReadOnlyList<ContactSummary> Items, int Total);

[McpServerToolType]
[McpServerResourceType]
public class ContactTools(McpSessions sessions)
{
    private const int Limit = 50;

    [McpServerTool(Name = "search_contacts", ReadOnly = true, UseStructuredContent = true)]
    [Description("Finds the organisation's contacts, by name. Lists at most 50; 'total' counts all that match.")]
    public async Task<ContactList> Search(
        [Description("Only contacts whose name contains this.")] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var outbox = await sessions.OpenAsync(cancellationToken);
        var query = outbox.DbContext.Contacts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c => EF.Functions.ILike(c.Name, $"%{search}%"));
        }

        var total = await query.CountAsync(cancellationToken);
        var contacts = await query.OrderBy(c => c.Name).Take(Limit).ToListAsync(cancellationToken);
        return new ContactList([.. contacts.Select(ContactSummary.Of)], total);
    }

    [McpServerTool(Name = "add_contact", UseStructuredContent = true)]
    [Description("Adds a contact to the organisation's address book, and returns it.")]
    public async Task<ContactSummary> Add(
        [Description("The person's name (up to 100 characters).")] string name,
        [Description("Their email address, if known.")] string? email = null,
        CancellationToken cancellationToken = default)
    {
        var request = new AddContact(name, email);
        McpRules.Validate(new AddContactValidator(), request);

        // The endpoint decides what to store and send; the tool does what Wolverine would.
        var (_, insert, added) = ContactEndpoints.Add(request);
        var outbox = await sessions.OpenAsync(cancellationToken);
        outbox.DbContext.Contacts.Add(insert.Entity);
        await sessions.SaveAsync(outbox, [added], cancellationToken);
        return ContactSummary.Of(insert.Entity);
    }

    [McpServerTool(Name = "rename_contact", Idempotent = true, UseStructuredContent = true)]
    [Description("Changes a contact's name.")]
    public async Task<ContactSummary> Rename(
        [Description("The contact's id, from search_contacts.")] Guid id,
        [Description("The new name.")] string name,
        CancellationToken cancellationToken = default)
    {
        var outbox = await sessions.OpenAsync(cancellationToken);
        var contact = await outbox.DbContext.Contacts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw NoContact(id);
        McpRules.Validate(new AddContactValidator(), new AddContact(name, contact.Email));

        contact.Name = name;
        var organisationId = sessions.Caller.OrganisationId.ToString();
        await sessions.SaveAsync(outbox, [ContactNotifications.Changed(contact.Id, organisationId)], cancellationToken);
        return ContactSummary.Of(contact);
    }

    // A contact by its address, for a person to attach to a conversation.
    [McpServerResource(UriTemplate = "contact://{id}", Name = "contact", MimeType = "application/json")]
    [Description("One of the organisation's contacts.")]
    public async Task<string> Read(Guid id, CancellationToken cancellationToken)
    {
        var outbox = await sessions.OpenAsync(cancellationToken);
        var contact = await outbox.DbContext.Contacts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw NoContact(id);
        return JsonSerializer.Serialize(ContactSummary.Of(contact), JsonSerializerOptions.Web);
    }

    // Says what to do about it: the assistant reads this and tries again.
    private static McpException NoContact(Guid id) => new($"No contact has the id {id}. Use search_contacts to find ids.");
}
```
<!--#endif -->

What makes a tool good for a model:

- **Read and write tools apart.** `ReadOnly = true` is the promise that a tool changes nothing.
  Every other tool is refused to keys and connections that can only read, before it runs.
- **Names and descriptions** are all the assistant has to choose by. Describe each argument, and
  where its values come from.
- **Small results.** Return a summary record, not the whole entity, and cap lists, saying how many
  there are so the assistant knows to narrow its search.
- **Errors it can act on.** Throw an `McpException` that says what's wrong and what to do. Other
  exceptions reach the assistant only as "an error occurred".

## 2. The endpoint's rules

Endpoint attributes and `Before` methods don't run for a tool. Ask again, with `McpRules`:

| The endpoint has | In the tool |
|---|---|
| A validator | `McpRules.Validate(new MyValidator(), request)` |
| A plan limit (`RequireRoomAsync`) | `McpRules.RequireRoomAsync(entitlements, organisationId, PlanLimits.…, 1, …)` |
| A plan feature (`RequireFeatureAsync`) | `McpRules.RequireFeatureAsync(entitlements, organisationId, PlanFeatures.…, …)` |
| A check of the member's role | `McpRules.RequireRoleAsync(organisations, sessions.Caller, OrganisationRoles.CanManageMembers, …)` |
| A per-period limit (`TryUseAsync`) | The same call |
| `[Authorize(Roles = …)]` or a policy | The same attribute, on the tool |

Take `Entitlements` or `IOrganisationStore` in the class's constructor, as `TodoTools` does.
Tenancy needs nothing: `McpSessions` only ever opens the caller's organisation. The rate limits for
a person and a key cover `/mcp`; a limit on one endpoint (`[EnableRateLimiting]`) doesn't, so if a
tool does something costly, count it with a per-period limit.

## 3. A prompt

A prompt is a ready-made request that a person picks in their assistant.

<!-- file: src/ApiHost/Features/Contacts/ContactPrompts.cs -->
```csharp
using System.ComponentModel;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;

namespace ApiHost.Features.Contacts;

[McpServerPromptType]
public static class ContactPrompts
{
    [McpServerPrompt(Name = "check_contacts"), Description("Looks for contacts that need tidying up.")]
    public static ChatMessage Check()
        => new(ChatRole.User, "Use search_contacts, then tell me which contacts have no email address or look like duplicates. Don't change any unless I ask.");
}
```

## 4. The contract

`McpContractTests` now fails, listing what's new. That's its job: names and arguments are a
promise to every assistant connected to your app. Add the lines:

<!--#if (IncludeTests) -->
<!-- edit: tests/ApiHost.Tests/McpContractTests.cs -->
```csharp
        scopes mcp:read mcp:write
        tool add_contact write (name: string, email?: string|null) -> {id: string, name: string, email: string|null}
        tool add_todo write (title: string) -> {id: string, title: string, isComplete: boolean}
```

<!-- edit: tests/ApiHost.Tests/McpContractTests.cs -->
```csharp
        tool list_todos read (search?: string|null, isComplete?: boolean|null, limit?: integer) -> {items: [{id: string, title: string, isComplete: boolean}], total: integer}
        tool rename_contact write (id: string, name: string) -> {id: string, name: string, email: string|null}
        tool search_contacts read (search?: string|null) -> {items: [{id: string, name: string, email: string|null}], total: integer}
        resource contact contact://{id} application/json
        resource todo todo://{id} application/json
        prompt check_contacts ()
        prompt plan_my_day (focus?)
```

## 5. Test them

`fixture.NewAssistantAsync()` is a new user's assistant, in an organisation of its own.

<!-- file: tests/ApiHost.Tests/ContactToolsTests.cs -->
```csharp
using System.Text.Json;
using ApiHost.Features.Contacts;
using ApiHost.Integrations.ApiKeys;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ApiHost.Tests;

[Collection("api")]
public class ContactToolsTests(AppFixture fixture)
{
    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, params (string Name, object Value)[] arguments)
        => await client.CallToolAsync(tool, arguments.ToDictionary(a => a.Name, a => (object?)a.Value, StringComparer.Ordinal), cancellationToken: TestContext.Current.CancellationToken);

    private static T ResultOf<T>(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        return result.StructuredContent!.Value.Deserialize<T>(JsonSerializerOptions.Web)!;
    }

    [Fact]
    public async Task an_assistant_adds_finds_and_renames_contacts_in_its_own_organisation()
    {
        await using var assistant = await fixture.NewAssistantAsync();
        var added = ResultOf<ContactSummary>(await CallAsync(assistant, "add_contact", ("name", "Ada Lovelace")));
        ResultOf<ContactSummary>(await CallAsync(assistant, "rename_contact", ("id", added.Id), ("name", "Ada King")));

        var found = ResultOf<ContactList>(await CallAsync(assistant, "search_contacts", ("search", "king")));
        Assert.Equal("Ada King", Assert.Single(found.Items).Name);
        var read = await assistant.ReadResourceAsync($"contact://{added.Id}", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains("Ada King", Assert.IsType<TextResourceContents>(Assert.Single(read.Contents)).Text, StringComparison.Ordinal);

        await using var stranger = await fixture.NewAssistantAsync();
        Assert.Equal(0, ResultOf<ContactList>(await CallAsync(stranger, "search_contacts")).Total);
        await Assert.ThrowsAnyAsync<McpException>(async () => await stranger.ReadResourceAsync($"contact://{added.Id}", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task an_assistant_that_can_only_read_changes_nothing()
    {
        await using var assistant = await fixture.NewAssistantAsync(ApiKeyScopes.Read);

        Assert.Equal(true, (await CallAsync(assistant, "add_contact", ("name", "Nobody"))).IsError);
        Assert.Equal(0, ResultOf<ContactList>(await CallAsync(assistant, "search_contacts")).Total);
    }
}
```
<!--#endif -->

## Last

The organisation's log of AI activity records these without any change. If a tool takes something
that shouldn't be kept there (a password, a whole document), leave it out of the arguments or cut it
in `McpToolCallLogging`.
